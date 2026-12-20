using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    // Network callbacks share rule text and scoped notices with commands. They do not
    // borrow a pending player's identity or deliver effects to an unrelated receipt.
    internal OperationContext NetworkContext() => CreateContext(state, null);

    private static OperationContext CreateContext(RuntimeState state, CommandRecord? record)
    {
        var source = new CityNoticeScope();
        return new OperationContext(
            state.World,
            state.Process,
            state.Gameplay!,
            state.Presentation!,
            record?.PlayerActor,
            record?.Update.Correlation ?? default,
            (name, values) =>
            {
                if (record == null)
                { state.Publish(); return; }
                record.Effects.Add(new((ulong)record.Effects.Count + 1, name, values));
                state.Publish();
                Deliver(state, record);
            },
            state.Publish,
            record == null ? null : (city, item) => PublishCityProduction(state, record, city, item),
            (recipient, text) =>
            {
                AdmitCivilization(recipient);
                ArgumentException.ThrowIfNullOrWhiteSpace(text);
                if (!state.Notices.TryGetValue(recipient, out var history))
                { state.Notices.Add(recipient, history = new()); }
                history.Add(state.World.Globals.Turn, text, source.Target, source.Advance, source.Site, source.Details, source.Guide);
                state.Publish();
            })
        { NoticeSource = source, Scenario = record?.Scenario?.Identity, TutorialText = state.LocalGameplay?.TutorialText, CityNoticeText = state.LocalGameplay?.CityNoticeText, TurnNoticeText = state.LocalGameplay?.TurnNoticeText, GovernmentText = state.LocalGameplay?.GovernmentText, RateText = state.LocalGameplay?.RateText, ResearchText = state.LocalGameplay?.ResearchText, ForeignText = state.LocalGameplay?.ForeignText, AudienceText = state.LocalGameplay?.AudienceText, DiplomacyText = state.LocalGameplay?.DiplomacyText, MovementText = state.LocalGameplay?.MovementText, UnitActionText = state.LocalGameplay?.UnitActionText, ProductionText = state.LocalGameplay?.ProductionText, SpaceshipText = state.LocalGameplay?.SpaceshipText, ResearchInformationText = state.LocalGameplay?.ResearchInformationText };
    }

    private static bool Permitted(AccessClass grant, AccessClass needed) =>
        needed == AccessClass.Player || grant == AccessClass.Developer;

    /// <summary>
    /// Checks whether a binding may observe the initiating participant's command and effects.
    /// </summary>
    private static bool Owner(Lease lease, CommandRecord record) =>
        record.PlayerActor is { } actor && lease.Identity.Participant == actor.Participant
        && lease.Identity.Observer == actor.Civilization
        && Permitted(lease.Identity.Access, record.Definition.Descriptor.Access);

    private static bool Recipient(Lease lease, Interaction interaction) =>
        lease.Identity.Participant == interaction.Recipient && lease.Identity.Observer == interaction.Observer;

    /// <summary>
    /// Allows an interaction recipient to answer without granting access to another participant's effects.
    /// </summary>
    private static bool DecisionAccess(Lease lease, CommandRecord record) =>
        record.Update.Interaction is { } interaction
        && Recipient(lease, interaction)
        && (record.PlayerActor is null || interaction.Recipient != record.Actor.Participant
            || Permitted(lease.Identity.Access, record.Definition.Descriptor.Access));

    private static CommandUpdate Snapshot(CommandRecord record) =>
        record.Update with { Committed = new(record.Effects) };

    private static void PublishCityProduction(RuntimeState state, CommandRecord record, CityTarget city, int item)
    {
        if (record.Scenario is not null || !state.LocalPlay || !state.World.Entities.Cities.Live(city.Slot))
        {
            return;
        }
        ref readonly var current = ref state.World.Entities.Cities.At(city.Slot);
        if (current.Token != city.Token || record.PlayerActor is { } actor && current.Owner != actor.Civilization)
        {
            return;
        }
        var notification = new CityProductionEvent(record.Update.Correlation, state.Revision, city, item);
        foreach (var lease in state.Leases.Values)
        {
            if (Owner(lease, record) || record.HotseatRound is not null && lease.Identity.Observer == current.Owner)
            {
                lease.EnqueueProduction(notification);
            }
        }
    }

    /// <summary>
    /// Builds a binding-specific update, hiding private interactions and effects from unrelated observers.
    /// </summary>
    private static CommandUpdate? Visible(Lease lease, CommandRecord record, int firstEffect = 0)
    {
        if (Owner(lease, record))
        {
            return record.Update with
            {
                Committed = new(record.Effects.Skip(firstEffect)),
                Interaction = record.Update.Interaction is { } interaction && Recipient(lease, interaction)
                    ? interaction
                    : null,
            };
        }

        if (DecisionAccess(lease, record))
        {
            return EmptyUpdate(
                record.Update.Correlation,
                CommandStatus.AwaitingInteraction) with
            {
                Interaction = record.Update.Interaction
            };
        }

        return null;
    }

    private static OwnedList<NamedValue> HookFailure(RuleHookException error) => new([
        new("hook", new CommandValue.Text(error.Hook)), new("site", new CommandValue.Text(error.Site)),
        new("message", new CommandValue.Text(error.Message))]);

    private static CommandUpdate EmptyUpdate(
        CommandCorrelation id,
        CommandStatus status = CommandStatus.Rejected,
        string code = "") =>
        new(id, status, code, OwnedList<NamedValue>.Empty, null, OwnedList<Effect>.Empty);

    /// <summary>
    /// Queues visible updates and advances each owner binding's effect cursor after delivery.
    /// </summary>
    private static void Deliver(RuntimeState state, CommandRecord record)
    {
        var command = record.Update.Correlation.Command;
        foreach (var lease in state.Leases.Values)
        {
            var first = lease.DeliveredEffects.GetValueOrDefault(command);
            if (Visible(lease, record, first) is not { } update)
            {
                continue;
            }

            if (Owner(lease, record))
            {
                // A controller receives each committed effect once, even across repeated status updates.
                lease.DeliveredEffects.TryAdd(command, first);
                lease.Updates.Enqueue(update);
                lease.DeliveredEffects[command] = record.Effects.Count;
            }
            else
            {
                lease.Updates.Enqueue(update);
            }
        }
    }

    /// <summary>
    /// Seeds a newly bound controller with visible pending state and the effects already committed.
    /// </summary>
    private static void RestorePendingUpdates(RuntimeState state, Lease lease)
    {
        foreach (var record in state.Commands.Values)
        {
            if (!record.Update.Status.Terminal() && Visible(lease, record) is { } update)
            {
                if (Owner(lease, record))
                {
                    lease.DeliveredEffects[record.Update.Correlation.Command] = record.Effects.Count;
                }

                lease.Updates.Enqueue(update);
            }
        }
    }

    /// <summary>
    /// Withdraws a decision from recipient-only bindings before clearing the command's interaction.
    /// </summary>
    private static void ClearInteraction(RuntimeState state, CommandRecord record)
    {
        if (record.Update.Interaction is null)
        {
            return;
        }

        foreach (var lease in state.Leases.Values)
        {
            if (DecisionAccess(lease, record) && !Owner(lease, record))
            {
                lease.Updates.Enqueue(EmptyUpdate(record.Update.Correlation, record.Update.Status));
            }
        }

        record.Update = record.Update with { Interaction = null };
    }

    private static CommandCorrelation Correlation(RuntimeState state) =>
        new(state.Identity, state.Session, new(RuntimeState.Assign(ref state.NextCommand)));

    /// <summary>
    /// Makes a command terminal, releases its continuation once, queues any required reply and publishes the
    /// update.
    /// </summary>
    /// <remarks>
    /// Previously committed effects survive. A cleanup exception changes successful completion to failure but
    /// does not replace an existing failure or cancellation.
    /// </remarks>
    private static void Finish(
        RuntimeState state,
        CommandRecord record,
        CommandStatus status,
        OwnedList<NamedValue> result,
        string code)
    {
        record.Update = record.Update with { Status = status, Result = result, Code = code };
        ClearInteraction(state, record);
        var continuation = record.Continuation;
        record.Continuation = null;
        try
        {
            continuation?.Dispose();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Release once and preserve an earlier failure/cancellation and required peer reply.
            if (status == CommandStatus.Completed)
            {
                record.Update = record.Update with
                {
                    Status = CommandStatus.Failed,
                    Result = OwnedList<NamedValue>.Empty,
                    Code = "continuation_cleanup_exception"
                };
            }
        }
        if (record.ReplyTo is { } reply)
        {
            state.Replies.Add(
                new(reply.Source, reply.Correlation, record.Update.Status, record.Update.Result, record.Update.Code));
            record.ReplyTo = null;
        }
        Deliver(state, record);
    }

    /// <summary>
    /// Validates descriptor values and authority, rechecks the binding after admission, then queues execution
    /// or peer routing.
    /// </summary>
    private static CommandUpdate Submit(
        RuntimeState state,
        CommandActor actor,
        CommandRequest request,
        CommandCorrelation id,
        Lease? lease,
        (ConnectionId, CommandCorrelation)? replyTo = null)
    {
        if (state.ContentEditing)
        { return EmptyUpdate(id, code: "editor_busy"); }
        if (!state.Definitions.TryGetValue(request.Name, out var definition)
            || !Permitted(actor.Access, definition.Descriptor.Access))
        {
            return EmptyUpdate(id, code: "command_not_available");
        }

        if (CommandDescriptor.ValidateValues(definition.Descriptor.Arguments, request.Arguments) is { } error)
        {
            return EmptyUpdate(id, code: error);
        }

        if (state.Pending && (state.LocalPlay || state.ScenarioAuthorityUsed
            || state.Commands.Values.Any(c => c.HotseatRound is not null && !c.Update.Status.Terminal())))
        {
            return EmptyUpdate(id, code: "decision_or_command_pending");
        }

        Admission admission;
        try
        {
            admission = definition.Admit(actor, request, state.World);
        }
        catch (RuleHookException hookError)
        {
            return EmptyUpdate(id, code: "rule_hook_" + hookError.Code) with { Result = HookFailure(hookError) };
        }
        catch (OutOfMemoryException)
        {
            throw;
        }
        catch
        {
            return EmptyUpdate(id, code: "admission_exception");
        }
        // Admission is a trusted callback, but it may still revoke or replace the caller's binding.
        if (!state.Active || state.Disposed || state.Session != id.Session || (lease is not null && !lease.Active))
        {
            return EmptyUpdate(id, code: "binding_changed_during_admission");
        }

        if (actor.Source is { } source
            && (!state.Participants.TryGetValue(actor.Participant.Value, out var seat) || seat.Connection != source
                || seat.Civilization != actor.Civilization))
        {
            return EmptyUpdate(id, code: "peer_binding_changed");
        }

        if (admission is null)
        {
            return EmptyUpdate(id, code: "admission_exception");
        }

        if (admission.Rejection is { } rejection)
        {
            return EmptyUpdate(id, code: rejection);
        }

        if (admission.Route is not (CommandRoute.Execute or CommandRoute.AwaitPeer))
        {
            return EmptyUpdate(id, code: "invalid_authority_route");
        }

        if (admission.Route == CommandRoute.AwaitPeer
            && (admission.Executor is null || definition.ApplyResult is null || actor.Source is not null))
        {
            return EmptyUpdate(id, code: "unsupported_authority_route");
        }

        var record = new CommandRecord(actor, request, definition, EmptyUpdate(id, CommandStatus.Pending))
        { ReplyTo = replyTo, Executor = admission.Route == CommandRoute.AwaitPeer ? admission.Executor : null };
        state.Commands.Add(id.Command.Value, record);
        if (record.Executor is { } executor)
        {
            state.Requests.Add(new(executor, id, request));
        }
        else
        {
            state.Ready.Enqueue(new(id.Command, new()));
        }

        Deliver(state, record);
        return Snapshot(record);
    }

    private static bool InteractionValid(InteractionSpec spec) =>
        !string.IsNullOrEmpty(spec.Prompt) && spec.Choices.Count != 0 &&
        spec.Choices.Distinct().Count() == spec.Choices.Count
            && spec.Options.All(option => spec.Choices.Contains(option.Value) && !string.IsNullOrEmpty(option.Label))
            && spec.Options.Select(option => option.Value).Distinct().Count() == spec.Options.Count
            && (spec.TextInput is not { } text || !string.IsNullOrEmpty(text.Label) && text.InitialText is not null
                && text.MaximumLength >= 0 && text.InitialText.EnumerateRunes().Count() <= text.MaximumLength
                && spec.Choices.Contains(text.SubmitChoice))
            && (spec.DefaultChoice is null
                || (spec.Deadline is not null && spec.Choices.Contains(spec.DefaultChoice.Value)));

    /// <summary>
    /// Validates a continuation result and either finishes the command or publishes its next suspended state.
    /// </summary>
    private static void ApplyStep(RuntimeState state, CommandRecord record, OperationStep step)
    {
        if (step is null)
        {
            throw new InvalidOperationException("Missing operation step");
        }
        if (step.ReadyToContinue && (step.Status != CommandStatus.Pending || step.Interaction is not null || record.Executor is not null))
        {
            throw new InvalidOperationException("Cooperative readiness requires a local pending step without an interaction");
        }

        if (step.Status is CommandStatus.Completed or CommandStatus.Failed or CommandStatus.Cancelled)
        {
            var result = step.Result ?? OwnedList<NamedValue>.Empty;
            if (step.Status == CommandStatus.Completed
                && CommandDescriptor.ValidateValues(record.Definition.Descriptor.Result, result) is { } error)
            {
                Finish(
                    state,
                    record,
                    CommandStatus.Failed,
                    OwnedList<NamedValue>.Empty,
                    "invalid_operation_result:" + error);
                return;
            }
            Finish(state, record, step.Status, result, step.Code);
            return;
        }
        if (step.Status is not (CommandStatus.Pending or CommandStatus.AwaitingInteraction))
        {
            throw new InvalidOperationException("Invalid continuation lifecycle state");
        }

        record.Update = record.Update with { Status = step.Status, Code = step.Code };
        ClearInteraction(state, record);
        if (step.Status == CommandStatus.AwaitingInteraction)
        {
            if (step.Interaction is not { } spec || !InteractionValid(spec))
            {
                throw new InvalidOperationException("Invalid continuation interaction");
            }

            if (spec.Recipient is null && record.HotseatNoticeRecipient is { } expected
                && (!state.Participants.TryGetValue(expected.Id.Value, out var current) || current != expected))
            { throw new InvalidOperationException("The round notice recipient has changed"); }
            var participant = spec.Recipient ?? record.PlayerActor?.Participant ?? record.HotseatNoticeRecipient?.Id
                ?? throw new InvalidOperationException("Operations without a player actor require an explicit recipient");
            if (record.Scenario is { } scenario && !ScenarioRecipientAllowed(state, scenario, participant))
            { throw new InvalidOperationException("Scenario prompt recipient is outside its grant"); }
            var observer = record.PlayerActor is { } actor && participant == actor.Participant
                ? actor.Civilization : state.Participants[participant.Value].Civilization;
            record.Update = record.Update with
            {
                Interaction = new(new(RuntimeState.Assign(ref state.NextInteraction)), participant, observer, spec)
            };
        }
        if (step.ReadyToContinue && !state.Ready.Any(work => work.Command == record.Update.Correlation.Command))
        {
            state.Ready.Enqueue(new(record.Update.Correlation.Command, new(OperationInputKind.Proceed)));
        }
        Deliver(state, record);
    }

    /// <summary>
    /// Registers a uniquely named, validated command before starting the client session.
    /// </summary>
    public void RegisterCommand(CommandDefinition definition)
    {
        CheckAlive();
        if (state.Active)
        {
            throw new InvalidOperationException("Register commands before starting the client session");
        }

        definition.Descriptor.Validate();
        if (definition.Admit is null || definition.Execute is null)
        {
            throw new ArgumentException("Command requires explicit authority admission and execution");
        }

        if (!state.Definitions.TryAdd(definition.Descriptor.Name, definition))
        {
            throw new ArgumentException("Duplicate command name");
        }
    }

    /// <summary>Owner-only graph replacement after all clients and work have ended.
    /// Ordinary EndClientSession retains definitions for hosts which reuse their graph.</summary>
    internal void ClearCommandDefinitions()
    {
        CheckAlive();
        state.RequireQuiescent();
        if (state.Active)
        { throw new InvalidOperationException("End the client session before replacing command definitions"); }
        state.Definitions.Clear();
    }

    /// <summary>
    /// Consumes at most one ready input and resumes its continuation synchronously.
    /// </summary>
    /// <remarks>
    /// Committed effects publish immediately. Ordinary execution failures become terminal command failures;
    /// out-of-memory failures propagate. Recursive advancement is rejected.
    /// </remarks>
    /// <returns>False when the ready queue is empty; true when an entry was consumed, even if already
    /// terminal.</returns>
    public bool AdvanceOne()
    {
        state.RequireActive();
        if (state.ContentEditing)
        { return false; }
        if (state.Advancing)
        {
            throw new InvalidOperationException("Continuation execution cannot recursively advance the runtime");
        }

        if (dialogClock is not null)
        {
            ExpireInteractions(dialogClock.Milliseconds);
        }

        if (!state.Ready.TryDequeue(out var work))
        {
            return false;
        }

        var replayView = state.SingleReplay?.CaptureView();
        var record = state.Commands[work.Command.Value];
        void RecordAdvance() => state.RecordReplay(new LocalReplayStep.Advance(work.Command,
            record.Update.Status, record.Update.Code, record.Update.Interaction?.Id, record.Effects.Count), view: replayView);
        if (record.Update.Status.Terminal())
        {
            RecordAdvance();
            return true;
        }

        state.Advancing = true;
        try
        {
            OperationStep step;
            try
            {
                record.Continuation ??= record.ResultApplication
                    ? record.Definition.ApplyResult!(record.Request, record.Resolved)
                    : record.Definition.Execute(record.Request);
                if (record.Continuation is null)
                {
                    throw new InvalidOperationException("Missing continuation");
                }

                var context = CreateContext(state, record);
                step = record.Continuation.Resume(context, work.Input);
            }
            catch (RuleHookException hookError)
            {
                Finish(state, record, CommandStatus.Failed, HookFailure(hookError), "rule_hook_" + hookError.Code);
                return true;
            }
            catch (ChoiceException error)
            {
                Finish(state, record, CommandStatus.Failed, OwnedList<NamedValue>.Empty, "random_choice_" + error.Code);
                return true;
            }
            catch (OutOfMemoryException)
            {
                throw;
            }
            catch
            {
                Finish(state, record, CommandStatus.Failed, OwnedList<NamedValue>.Empty, "operation_exception");
                return true;
            }
            try
            {
                ApplyStep(state, record, step);
            }
            catch (Exception error) when (error is InvalidOperationException or KeyNotFoundException
                or ArgumentException)
            {
                Finish(state, record, CommandStatus.Failed, OwnedList<NamedValue>.Empty, "invalid_operation_step");
            }
            return true;
        }
        finally
        {
            state.Advancing = false;
            RecordAdvance();
        }
    }

    /// <summary>
    /// Queues a proceed input for a locally suspended command with no pending interaction or queued input.
    /// </summary>
    public bool ContinueCommand(CommandId command)
    {
        state.RequireActive();
        if (!state.Commands.TryGetValue(command.Value, out var record) || record.Update.Status.Terminal()
            || record.Update.Interaction is not null
            || record.Executor is not null
            || state.Ready.Any(w => w.Command == command))
        {
            return false;
        }

        state.Ready.Enqueue(new(command, new(OperationInputKind.Proceed)));
        return true;
    }

    /// <summary>
    /// Queues owner-requested cancellation for a local command; cancellation takes effect when it resumes.
    /// </summary>
    public InputReceipt CancelCommand(CommandId command)
    {
        state.RequireActive();
        if (!state.Commands.TryGetValue(command.Value, out var record) || record.Update.Status.Terminal())
        {
            return new(false, "command_not_available");
        }

        if (record.Executor is not null)
        {
            return new(false, "peer_cancellation_requires_mode_adapter");
        }

        return QueueInput(state, record, new(OperationInputKind.Cancel));
    }

    /// <summary>
    /// Queues one input and withdraws the old interaction before publishing the pending state.
    /// </summary>
    private static InputReceipt QueueInput(RuntimeState state, CommandRecord record, OperationInput input)
    {
        state.Ready.Enqueue(new(record.Update.Correlation.Command, input));
        record.Update = record.Update with { Status = CommandStatus.Pending };
        ClearInteraction(state, record);
        Deliver(state, record);
        return new(true, "queued");
    }

    /// <summary>
    /// Queues timeout inputs for interactions whose explicit deadlines have passed.
    /// </summary>
    /// <remarks>
    /// The caller supplies the clock value. Each timeout carries the interaction's optional default choice.
    /// </remarks>
    /// <returns>The number of interactions moved back to the pending state.</returns>
    public int ExpireInteractions(ulong now)
    {
        state.RequireActive();
        int count = 0;
        foreach (var record in state.Commands.Values)
        {
            if (record.Update.Interaction is { Spec.Deadline: { } deadline } interaction && now >= deadline)
            {
                QueueTimeout(record, interaction);
                ++count;
            }
        }

        return count;
    }

    private void QueueTimeout(CommandRecord record, Interaction interaction)
    {
        var replayView = state.SingleReplay?.CaptureView();
        QueueInput(state, record, new(OperationInputKind.Timeout, interaction.Spec.DefaultChoice,
            Text: interaction.Spec.TextInput is { } text && text.SubmitChoice == interaction.Spec.DefaultChoice ? text.InitialText : null));
        state.RecordReplay(new LocalReplayStep.Timeout(interaction.Id), view: replayView);
    }

    internal void ReplayTimeout(InteractionId id)
    {
        state.RequireActive();
        var record = state.Commands.Values.SingleOrDefault(r => r.Update.Interaction?.Id == id);
        if (record?.Update.Interaction is not { Spec.Deadline: not null } interaction)
        {
            throw new InvalidDataException("Recorded timeout has no pending deadline.");
        }

        QueueTimeout(record, interaction);
    }

    /// <summary>
    /// Removes terminal bookkeeping only after deduplication, routing and client-update references permit it.
    /// </summary>
    public bool RetireCommand(CommandId command)
    {
        state.RequireActive();
        if (state.Advancing)
        {
            throw new InvalidOperationException("Retire commands only between operation steps");
        }

        if (!state.Commands.TryGetValue(command.Value, out var record) || !record.Update.Status.Terminal())
        {
            return false;
        }

        if (state.Received.Values.Contains(command)
            || state.Requests.Any(r => r.Correlation == record.Update.Correlation)
            || record.ReplyTo is not null
            ||
            state.Leases.Values.Any(l => l.Updates.Any(u => u.Correlation.Command == command)))
        {
            return false;
        }

        var replayView = state.SingleReplay?.CaptureView();
        var retained = state.Ready.Where(w => w.Command != command).ToArray();
        state.Ready.Clear();
        foreach (var work in retained)
        {
            state.Ready.Enqueue(work);
        }

        foreach (var lease in state.Leases.Values)
        {
            lease.DeliveredEffects.Remove(command);
        }

        state.Commands.Remove(command.Value);
        state.RecordReplay(new LocalReplayStep.Retire(command), view: replayView);
        return true;
    }

    /// <summary>
    /// Admits a request from a bound peer, using its connection and correlation to detect retransmission.
    /// </summary>
    /// <remarks>
    /// A matching retransmission reuses the retained result and may resend its terminal reply; it does not
    /// execute the command again.
    /// </remarks>
    public CommandUpdate ReceiveRequest(
        ConnectionId source,
        ParticipantId participant,
        CommandCorrelation origin,
        CommandRequest request)
    {
        state.RequireActive();
        var key = (source, origin);
        CommandUpdate update;
        if (origin.Runtime.Value == 0 || origin.Session.Value == 0 || origin.Command.Value == 0)
        {
            return EmptyUpdate(Correlation(state), code: "invalid_peer_correlation");
        }

        if (!state.Participants.TryGetValue(participant.Value, out var seat) || seat.Connection != source)
        {
            update = EmptyUpdate(Correlation(state), code: "peer_not_bound");
        }
        else if (state.Received.TryGetValue(key, out var old))
        {
            var record = state.Commands[old.Value];
            if (record.PlayerActor is not { } actor || actor.Participant != participant || actor.Civilization != seat.Civilization
                || record.Request != request)
            {
                update = EmptyUpdate(Correlation(state), code: "peer_correlation_reused");
            }
            else
            {
                if (record.Update.Status.Terminal())
                {
                    state.Replies.Add(
                        new(source, origin, record.Update.Status, record.Update.Result, record.Update.Code));
                }

                return Snapshot(record);
            }
        }
        else
        {
            update = Submit(
                state,
                new(participant, seat.Civilization, Source: source),
                request,
                Correlation(state),
                null,
                key);
        }

        if (update.Status == CommandStatus.Rejected)
        {
            state.Replies.Add(new(source, origin, CommandStatus.Rejected, OwnedList<NamedValue>.Empty, update.Code));
        }
        else
        {
            state.Received.TryAdd(key, update.Correlation.Command);
        }

        return update;
    }

    /// <summary>
    /// Accepts a terminal result only from the expected executor and queues local result application on
    /// success.
    /// </summary>
    public InputReceipt ReceiveResult(ConnectionId source, RoutedReply reply)
    {
        state.RequireActive();
        if (!state.Commands.TryGetValue(reply.Correlation.Command.Value, out var record)
            || record.Update.Correlation != reply.Correlation
            || record.Executor != source)
        {
            return new(false, "unexpected_result");
        }

        if (!reply.Status.Terminal())
        {
            return new(false, "result_not_terminal");
        }

        if (reply.Status == CommandStatus.Completed)
        {
            if (CommandDescriptor.ValidateValues(record.Definition.Descriptor.Result, reply.Result) is { } error)
            {
                return new(false, error);
            }

            record.Resolved = reply.Result;
            record.ResultApplication = true;
            record.Executor = null;
            state.Ready.Enqueue(new(reply.Correlation.Command, new()));
        }
        else
        {
            record.Executor = null;
            Finish(
                state,
                record,
                reply.Status == CommandStatus.Cancelled ? CommandStatus.Cancelled : CommandStatus.Failed,
                OwnedList<NamedValue>.Empty,
                reply.Code);
        }
        return new(true, "accepted");
    }

    /// <summary>
    /// Transfers all queued peer requests to the caller as an owned snapshot and clears the outbox.
    /// </summary>
    public OwnedList<RoutedRequest> TakeRequests()
    {
        CheckAlive();
        var result = new OwnedList<RoutedRequest>(state.Requests);
        state.Requests.Clear();
        return result;
    }

    /// <summary>
    /// Transfers all queued peer replies to the caller as an owned snapshot and clears the outbox.
    /// </summary>
    public OwnedList<RoutedReply> TakeReplies()
    {
        CheckAlive();
        var result = new OwnedList<RoutedReply>(state.Replies);
        state.Replies.Clear();
        return result;
    }

    private sealed partial class PlayerClient
    {
        public OwnedList<CommandDescriptor> Commands()
        {
            var (current, grant) = Checked();
            return new(
                current.Definitions.Values.Where(d => Permitted(grant.Identity.Access, d.Descriptor.Access))
                    .Select(
                        d => d.Descriptor));
        }

        private static CommandActor Actor(Lease lease) =>
            new(lease.Identity.Participant, lease.Identity.Observer, lease.Identity.Controller, lease.Identity.Access);

        public CommandUpdate Submit(CommandRequest request)
        {
            var (current, grant) = Checked();
            var replayView = current.SingleReplay?.CaptureView();
            var correlation = Correlation(current);
            grant.SubmissionCursor = correlation.Command.Value;
            var result = SessionRuntime.Submit(current, Actor(grant), request, correlation, grant);
            current.RecordReplay(new LocalReplayStep.Submit(grant.Identity.Kind, request, result.Correlation.Command,
                result.Status, result.Code), grant.Identity.Controller, replayView);
            return result;
        }

        public OwnedList<CommandUpdate> Updates()
        {
            var (current, grant) = Checked();
            var recorder = current.SingleReplay is { Hotseat: true } replay ? replay : null;
            var view = recorder?.CaptureView();
            var updates = new OwnedList<CommandUpdate>(grant.Updates);
            grant.Updates.Clear();
            recorder?.Record(new SinglePlayerReplayInput.HotseatUpdates(grant.Identity.Controller), view);
            return updates;
        }

        public CommandUpdate? Result(CommandId command)
        {
            var (current, grant) = Checked();
            return current.Commands.TryGetValue(command.Value, out var record) ? Visible(grant, record) : null;
        }

        public InputReceipt Reply(InteractionId interaction, int choice)
        {
            var (current, grant) = Checked();
            var replayView = current.SingleReplay?.CaptureView();
            var result = ReplyCore(current, grant, interaction, choice);
            current.RecordReplay(new LocalReplayStep.Reply(grant.Identity.Kind, interaction, choice, result), grant.Identity.Controller, replayView);
            return result;
        }

        public InputReceipt Reply(InteractionId interaction, int choice, string text)
        {
            var (current, grant) = Checked();
            ArgumentNullException.ThrowIfNull(text);
            var replayView = current.SingleReplay?.CaptureView();
            var result = ReplyCore(current, grant, interaction, choice, text);
            current.RecordReplay(new LocalReplayStep.TextReply(grant.Identity.Kind, interaction, choice, text, result), grant.Identity.Controller, replayView);
            return result;
        }

        private static InputReceipt ReplyCore(RuntimeState current, Lease grant, InteractionId interaction, int choice, string? text = null)
        {
            foreach (var record in current.Commands.Values)
            {
                if (record.Update.Interaction is { } pending && pending.Id == interaction
                    && DecisionAccess(grant, record))
                {
                    if ((record.Request.Name == PlayerDialog.CommandName || record.Scenario is not null) && grant.Identity.Kind == ControllerKind.Automation)
                    {
                        return new(false, "dialog_reply_requires_recipient_controller");
                    }

                    if (!pending.Spec.Choices.Contains(choice))
                    {
                        return new(false, "choice_not_allowed");
                    }

                    if (pending.Spec.TextInput is { } field && field.SubmitChoice == choice)
                    {
                        if (text is null)
                        {
                            return new(false, "text_required");
                        }

                        if (text.EnumerateRunes().Count() > field.MaximumLength)
                        {
                            return new(false, "text_too_long");
                        }
                    }
                    else if (text is not null)
                    {
                        return new(false, "text_not_allowed");
                    }

                    return QueueInput(current, record, new(OperationInputKind.Choice, choice, Actor(grant), text));
                }
            }

            return new(false, "interaction_not_available");
        }

        public InputReceipt Cancel(CommandId command)
        {
            var (current, grant) = Checked();
            var replayView = current.SingleReplay?.CaptureView();
            var result = CancelCore(current, grant, command);
            current.RecordReplay(new LocalReplayStep.Cancel(grant.Identity.Kind, command, result), grant.Identity.Controller, replayView);
            return result;
        }

        private static InputReceipt CancelCore(RuntimeState current, Lease grant, CommandId command)
        {
            if (!current.Commands.TryGetValue(command.Value, out var record) || record.Update.Status.Terminal()
                || (!Owner(grant, record) && !DecisionAccess(grant, record)))
            {
                return new(false, "command_not_available");
            }

            if (record.Executor is not null)
            {
                return new(false, "peer_cancellation_requires_mode_adapter");
            }

            if (record.Update.Interaction is { Spec.Cancellable: false })
            {
                return new(false, "not_cancellable");
            }

            if (current.LocalPlay && record.Update.Interaction is null)
            {
                if (record.Continuation is not null)
                {
                    return new(false, "input_already_queued");
                }

                // Local admission owns the only ready entry. Replace the unexecuted Begin input.
                if (current.Ready.TryPeek(out var work) && work.Command == command)
                {
                    current.Ready.Dequeue();
                }
            }

            return QueueInput(current, record, new(OperationInputKind.Cancel, Source: Actor(grant)));
        }
    }
}
