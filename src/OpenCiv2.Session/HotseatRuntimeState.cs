using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;

namespace OpenCiv2.Session;

internal sealed record TerminalHotseatCommand(ParticipantId NoticeRecipient, CommandRequest Request,
    CommandDescriptor Descriptor, CommandUpdate Update);
internal sealed record PendingHotseatRoundCommand(ParticipantId NoticeRecipient, CommandRequest Request,
    CommandDescriptor Descriptor, CommandUpdate Update, OperationInput? Input, HotseatSessionEventState Session);
internal sealed record HotseatRuntimeState(ClientIdentity Frontend, CheckpointCounters Counters,
    OwnedList<Participant> Participants, OwnedList<TerminalPlayerCommand> PlayerCommands,
    OwnedList<TerminalHotseatCommand> HostCommands, OwnedList<CommandUpdate> Updates,
    OwnedList<KeyValuePair<CommandId, int>> DeliveredEffects,
    OwnedList<KeyValuePair<CivilizationSlot, PlayerNoticeState>> Notices,
    OwnedList<KeyValuePair<CityTarget, PreparedCityReport>> CityReports,
    OwnedList<KeyValuePair<(CivilizationSlot, AdvisorKind), PreparedAdvisorReport>> AdvisorReports)
{
    // Version 1 omitted this value. Null preserves that legacy wire profile;
    // newly captured owners retain the exact cursor, including zero.
    internal ulong? FrontendSubmissionCursor { get; init; }
    internal OwnedList<PlayerAutomationState> Automations { get; init; } = OwnedList<PlayerAutomationState>.Empty;
    internal PendingPlayerDialog? Dialog { get; init; }
    internal RateHolds RateHolds { get; init; }
    internal PendingCouncilCommand? Council { get; init; }
    internal PendingForeignCommand? Foreign { get; init; }
    internal PendingRateEditCommand? RateEdit { get; init; }
}

public sealed partial class SessionRuntime
{
    private CommandRecord? PendingHotseatRoundRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Definition.Descriptor == HotseatRoundDescriptor
            && pending[0].PlayerActor is null && state.LocalGameplay is HotseatSession host
            && host.CanCaptureRound(pending[0].Continuation) ? pending[0] : null;
    }

    internal PendingHotseatRoundCommand? CapturePendingHotseatRound()
    {
        if (PendingHotseatRoundRecord() is not { } record)
        { return null; }
        return new(record.HotseatNoticeRecipient!.Id, record.Request, record.Definition.Descriptor, Snapshot(record),
            state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input,
            ((HotseatSession)state.LocalGameplay!).CaptureRound(record.Continuation!));
    }

    internal bool OwnsPendingHotseatRound(CommandId command) => PendingHotseatRoundRecord()?.Update.Correlation.Command == command;

    private bool CanCapturePendingHotseatRound(CommandRecord record, ClientIdentity frontend)
    {
        var ready = state.Ready.Where(w => w.Command == record.Update.Correlation.Command).ToArray();
        if (state.Ready.Any(w => w.Command != record.Update.Correlation.Command)
            || state.Commands.Values.Any(c => c.Scenario is not null && !c.Update.Status.Terminal()))
        { return false; }
        var saved = ((HotseatSession)state.LocalGameplay!).CaptureRound(record.Continuation!);
        var dispatch = saved.Round.Entry?.Trigger?.Trigger.Dispatch;
        int observer = saved.Round.Notices?.Operation.Notice.Owner ?? (dispatch!.Phase == ScenarioDispatchPhase.Text ? dispatch.Text!.Recipient : ScenarioCheckpointInteraction.Observer(dispatch));
        if (observer != frontend.Observer.Value)
        { return false; }
        return record.Update.Status == CommandStatus.AwaitingInteraction
                && record.Update.Interaction?.Recipient == frontend.Participant && ready.Length == 0
            || record.Update.Status == CommandStatus.Pending && record.Update.Interaction is null && ready.Length == 1
                && ready[0].Input.Kind is OperationInputKind.Choice or OperationInputKind.Cancel;
    }

    internal HumanMovementView CaptureHotseatView(Func<HumanMovementView> read)
    {
        state.RequireActive();
        state.Checkpointing = true;
        try
        { return read(); }
        finally { state.Checkpointing = false; }
    }

    internal bool CanCaptureHotseatOwner(IPlayerClient frontend, IReadOnlyDictionary<int, ParticipantId> seats,
        OwnedList<ClientIdentity> automations, bool scenario = false)
    {
        var identity = frontend.Identity;
        var dialog = PendingPlayerDialogRecord();
        var rates = PendingRateEditRecord();
        var council = PendingCouncilRecord();
        var foreign = PendingForeignRecord();
        var round = PendingHotseatRoundRecord();
        return Active && !state.Advancing && !state.Checkpointing && state.Activities == (round is null ? 2 : 1)
            && state.LocalGameplay is HotseatSession && (scenario || !state.ScenarioAuthorityUsed)
            && state.Replay is null && state.SingleReplay is not { Hotseat: false }
            && CanCaptureAutomations(identity, automations)
            && (council is not null ? foreign is null && round is null && dialog is null && rates is null && CanCaptureCouncilCommand(council)
                    && council.Actor.Participant == identity.Participant && council.Actor.Civilization == identity.Observer
                    && (council.Actor.Controller == identity.Controller || automations.Any(a => a.Controller == council.Actor.Controller))
                    && (council.Update.Interaction is null || council.Update.Interaction.Recipient == identity.Participant)
                    && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())

                : foreign is not null ? round is null && dialog is null && rates is null && CanCaptureForeignCommand(foreign)
                    && foreign.Actor.Participant == identity.Participant && foreign.Actor.Civilization == identity.Observer
                    && (foreign.Actor.Controller == identity.Controller || automations.Any(a => a.Controller == foreign.Actor.Controller))
                    && (foreign.Update.Interaction is null || foreign.Update.Interaction.Recipient == identity.Participant)
                    && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
                : rates is not null ? round is null && dialog is null && CanCaptureRateEditCommand(rates)
                    && rates.Actor.Participant == identity.Participant && rates.Actor.Civilization == identity.Observer
                    && (rates.Actor.Controller == identity.Controller || automations.Any(a => a.Controller == rates.Actor.Controller))
                    && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
                : round is not null ? dialog is null && CanCapturePendingHotseatRound(round, identity)
                : dialog is null ? state.Ready.All(w => scenario && state.Commands[w.Command.Value].Scenario is not null)
                : automations.Any(a => a.Controller == dialog.Actor.Controller) && CanCapturePlayerDialog(dialog)
                    && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal()))
            && state.Requests.Count == 0 && state.Replies.Count == 0 && state.Received.Count == 0
            && state.Leases.Count == automations.Count + 1 && state.Leases.TryGetValue(identity.Controller.Value, out var lease)
            && lease.Active && lease.Identity == identity && identity.Kind == ControllerKind.Frontend && identity.Access == AccessClass.Player
            && state.Participants.Count == seats.Count && state.Participants.Values.All(p => p.Connection is null
                && seats.TryGetValue(p.Civilization.Value, out var seat) && seat == p.Id)
            && state.Commands.Values.All(c => c.Scenario is not null ? scenario && SupportedScenarioContinuation(c)
                : (c.Update.Status.Terminal() && c.Continuation is null || ReferenceEquals(c, dialog) || ReferenceEquals(c, round) || ReferenceEquals(c, rates) || ReferenceEquals(c, council) || ReferenceEquals(c, foreign))
                    && c.PlayerActor?.Source is null && (c.PlayerActor is not null || c.HotseatRound is not null)
                    && c.Executor is null && c.ReplyTo is null && !c.ResultApplication && c.Resolved.Count == 0);
    }

    internal HotseatRuntimeState CaptureHotseatOwner(IPlayerClient frontend, IReadOnlyDictionary<int, ParticipantId> seats,
        OwnedList<ClientIdentity> automations, bool scenario = false)
    {
        state.RequireActive();
        if (!CanCaptureHotseatOwner(frontend, seats, automations, scenario))
        { throw new InvalidOperationException("Native hotseat capture requires the authenticated seat and a supported owner boundary"); }
        var lease = state.Leases[frontend.Identity.Controller.Value];
        return new(frontend.Identity, new(state.NextSession, state.NextParticipant, state.NextController,
            state.NextCommand, state.NextInteraction, state.Revision), new(state.Participants.Values),
            new(state.Commands.Values.Where(c => c.PlayerActor is not null && c.Update.Status.Terminal())
                .Select(c => new TerminalPlayerCommand(c.Actor, c.Request, c.Definition.Descriptor, Snapshot(c)))),
            new(state.Commands.Values.Where(c => c.HotseatRound is not null && c.Update.Status.Terminal())
                .Select(c => new TerminalHotseatCommand(c.HotseatNoticeRecipient!.Id, c.Request, c.Definition.Descriptor, Snapshot(c)))),
            new(lease.Updates), new(lease.DeliveredEffects),
            new(state.Notices.Select(p => new KeyValuePair<CivilizationSlot, PlayerNoticeState>(p.Key, p.Value.Capture()))),
            new(state.CityReports), new(state.AdvisorReports))
        {
            FrontendSubmissionCursor = lease.SubmissionCursor,
            RateHolds = state.LocalGameplay!.RateHolds,
            Automations = new(automations.OrderBy(a => a.Controller.Value).Select(a =>
            {
                var automation = state.Leases[a.Controller.Value];
                return new PlayerAutomationState(a, automation.SubmissionCursor, new(automation.Updates),
                    new(automation.DeliveredEffects), automation.CaptureProductionEvents());
            })),
            Dialog = CapturePlayerDialog(),
            Council = CaptureCouncilCommand(),
            Foreign = CaptureForeignCommand(),
            RateEdit = CaptureRateEditCommand()
        };
    }

    internal static SessionRuntime StageHotseatOwner(NativeWorldState world, HotseatRuntimeState saved)
    {
        var runtime = new SessionRuntime(world.Process, saved.Frontend.Runtime);
        runtime.state.World = world.World;
        runtime.state.NextSession = saved.Frontend.Session.Value;
        return runtime;
    }

    internal void RestoreHotseatParticipants(OwnedList<Participant> participants)
    {
        state.RequireActive();
        if (state.Participants.Count != 0 || participants.Count is < 1 or > EntityLimits.Civilizations
            || participants.Any(p => p.Id.Value == 0 || p.Connection is not null || p.Civilization.Value >= EntityLimits.Civilizations)
            || participants.Select(p => p.Id).Distinct().Count() != participants.Count
            || participants.Select(p => p.Civilization).Distinct().Count() != participants.Count)
        { throw new InvalidDataException("Invalid saved hotseat participants"); }
        foreach (var participant in participants)
        { state.Participants.Add(participant.Id.Value, participant); }
    }

    internal void RestoreHotseatOwner(HotseatRuntimeState saved, HotseatRoundHost round, IPlatformClock clock,
        PendingHotseatRoundCommand? pending = null)
    {
        state.RequireActive();
        var frontend = saved.Frontend;
        if (state.Identity != frontend.Runtime || state.Session != frontend.Session || state.Leases.Count != 0
            || !state.Participants.TryGetValue(frontend.Participant.Value, out var seat) || seat.Civilization != frontend.Observer
            || frontend.Kind != ControllerKind.Frontend || frontend.Access != AccessClass.Player
            || state.NextSession > saved.Counters.Session || frontend.Controller.Value >= saved.Counters.Controller
            || state.Participants.Keys.Any(p => p >= saved.Counters.Participant))
        { throw new InvalidDataException("Native hotseat identity does not match the staged session"); }
        state.LocalGameplay!.RateHolds = saved.RateHolds;
        foreach (var command in saved.PlayerCommands)
        {
            if (!state.Definitions.TryGetValue(command.Request.Name, out var definition) || definition.Descriptor != command.Descriptor
                || !command.Update.Status.Terminal() || command.Actor.Source is not null)
            { throw new InvalidDataException("Saved hotseat player command changed"); }
            var record = new CommandRecord(command.Actor, command.Request, definition, command.Update);
            record.Effects.AddRange(command.Update.Committed);
            state.Commands.Add(command.Update.Correlation.Command.Value, record);
        }
        foreach (var command in saved.HostCommands)
        {
            var descriptor = command.Descriptor.Name == HotseatRoundDescriptor.Name ? HotseatRoundDescriptor : HotseatLoadDescriptor;
            if (descriptor != command.Descriptor || !command.Update.Status.Terminal()
                || !state.Participants.TryGetValue(command.NoticeRecipient.Value, out var recipient))
            { throw new InvalidDataException("Saved hotseat host command changed"); }
            var definition = new CommandDefinition(descriptor, (_, _, _) => new("host_only"),
                _ => throw new InvalidOperationException("A restored terminal host command cannot execute"));
            var record = new CommandRecord(null, command.Request, definition, command.Update)
            { HotseatRound = round, HotseatNoticeRecipient = recipient };
            record.Effects.AddRange(command.Update.Committed);
            state.Commands.Add(command.Update.Correlation.Command.Value, record);
        }
        if (pending is not null)
        {
            if (pending.Descriptor != HotseatRoundDescriptor || state.LocalGameplay is not HotseatSession host
                || !state.Participants.TryGetValue(pending.NoticeRecipient.Value, out var recipient))
            { throw new InvalidDataException("Saved pending hotseat host command changed"); }
            ScenarioDisplay.Restore(pending.Session.Round.Entry?.Trigger, pending.Update);
            var definition = new CommandDefinition(HotseatRoundDescriptor, (_, _, _) => new("host_only"),
                _ => throw new InvalidOperationException("A restored round already owns its segment"));
            var record = new CommandRecord(null, pending.Request, definition, pending.Update)
            { HotseatRound = round, HotseatNoticeRecipient = recipient, Continuation = host.RestoreRound(pending.Session) };
            record.Effects.AddRange(pending.Update.Committed);
            state.Commands.Add(pending.Update.Correlation.Command.Value, record);
            if (pending.Input is { } accepted)
            { state.Ready.Enqueue(new(pending.Update.Correlation.Command, accepted)); }
        }
        if (saved.Council is { } council)
        {
            var record = RestoreCouncilCommand(council);
            state.Commands.Add(council.Update.Correlation.Command.Value, record);
            if (council.Input is { } input)
            { state.Ready.Enqueue(new(council.Update.Correlation.Command, input)); }
        }
        if (saved.Foreign is { } foreign)
        {
            var record = RestoreForeignCommand(foreign);
            state.Commands.Add(foreign.Update.Correlation.Command.Value, record);
            if (foreign.Input is { } input)
            { state.Ready.Enqueue(new(foreign.Update.Correlation.Command, input)); }
        }
        if (saved.RateEdit is { } rates)
        {
            var record = RestoreRateEditCommand(rates);
            state.Commands.Add(rates.Update.Correlation.Command.Value, record);
            if (rates.Input is { } input)
            { state.Ready.Enqueue(new(rates.Update.Correlation.Command, input)); }
        }
        if (saved.Dialog is { } dialog)
        {
            state.Commands.Add(dialog.Update.Correlation.Command.Value, RestorePlayerDialog(dialog, clock));
            if (dialog.Input is { } input)
            { state.Ready.Enqueue(new(dialog.Update.Correlation.Command, input)); }
        }
        state.NextSession = saved.Counters.Session;
        state.NextParticipant = saved.Counters.Participant;
        state.NextController = saved.Counters.Controller;
        state.NextCommand = saved.Counters.Command;
        state.NextInteraction = saved.Counters.Interaction;
        state.Revision = saved.Counters.Revision;
        // Withhold both the capability and its active grant until host authentication.
        var lease = new Lease(frontend)
        {
            Active = false,
            SubmissionCursor = saved.FrontendSubmissionCursor ?? saved.PlayerCommands
                .Where(c => c.Actor.Controller == frontend.Controller)
                .Select(c => c.Update.Correlation.Command.Value).DefaultIfEmpty().Max()
        };
        RestorePlayerDelivery(lease, saved.Updates, saved.DeliveredEffects);
        state.Leases.Add(frontend.Controller.Value, lease);
        foreach (var automation in saved.Automations)
        {
            var restored = new Lease(automation.Identity) { Active = false, SubmissionCursor = automation.SubmissionCursor };
            RestorePlayerDelivery(restored, automation.Updates, automation.DeliveredEffects);
            restored.RestoreProductionEvents(automation.Production);
            state.Leases.Add(automation.Identity.Controller.Value, restored);
        }
        foreach (var notice in saved.Notices)
        { state.Notices.Add(notice.Key, PlayerNoticeHistory.Restore(notice.Value)); }
        foreach (var report in saved.CityReports)
        { state.CityReports.Add(report.Key, report.Value); }
        foreach (var report in saved.AdvisorReports)
        { state.AdvisorReports.Add(report.Key, report.Value); }
        dialogClock = clock;
    }

    internal IPlayerClient ActivateRestoredHotseatFrontend(ClientIdentity identity, PendingPlayerDialog? dialog, ScenarioCommandState? scenario = null)
    {
        state.RequireActive();
        if (!state.Leases.TryGetValue(identity.Controller.Value, out var lease)
            || lease.Active || lease.Identity != identity || state.Leases.Values.Any(l => l.Active
                || l.Identity.Controller != identity.Controller && (l.Identity.Kind != ControllerKind.Automation
                    || l.Identity.Access != AccessClass.Player || l.Identity.Participant != identity.Participant)))
        { throw new InvalidOperationException("The saved frontend is no longer awaiting authentication"); }
        if (dialog is not null)
        {
            // Time spent reading the file or authenticating is not player decision time.
            var record = state.Commands[dialog.Update.Correlation.Command.Value];
            record.Update = RestoredPlayerDialogUpdate(dialog, dialogClock!);
        }
        if (scenario is not null)
        {
            foreach (var saved in scenario.Commands)
            {
                if (saved.Update.Interaction is { Spec.Deadline: { } deadline } original
                    && state.Commands.TryGetValue(saved.Update.Correlation.Command.Value, out var record)
                    && record.Update.Interaction is { } interaction && interaction.Id == original.Id)
                {
                    ulong remaining = deadline > scenario.Clock ? deadline - scenario.Clock : 0;
                    record.Update = record.Update with
                    {
                        Interaction = interaction with
                        { Spec = interaction.Spec with { Deadline = checked(dialogClock!.Milliseconds + remaining) } }
                    };
                }
            }
        }
        if (dialog is not null || scenario is not null)
        { foreach (var saved in state.Leases.Values) { RestorePlayerDelivery(saved, new(saved.Updates), new(saved.DeliveredEffects)); } }
        lease.Active = true;
        return new PlayerClient(state, lease);
    }

    internal IPlayerClient ActivateRestoredHotseatPlayer(ClientIdentity identity, IPlayerClient frontend)
    {
        state.RequireActive();
        var current = frontend.Identity;
        if (identity.Runtime != current.Runtime || identity.Session != current.Session
            || identity.Participant != current.Participant || identity.Observer != current.Observer
            || identity.Kind != ControllerKind.Automation || identity.Access != AccessClass.Player
            || !state.Leases.TryGetValue(identity.Controller.Value, out var lease) || lease.Active || lease.Identity != identity)
        { throw new InvalidOperationException("The approved player binding is not awaiting authenticated restoration"); }
        lease.Active = true;
        return new PlayerClient(state, lease);
    }
}
