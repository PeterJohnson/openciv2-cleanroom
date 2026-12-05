using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

/// <summary>Explicit trusted-host approval for restoring a saved scenario identity and its exact grants.
/// This is not a player capability and does not itself activate a lease.</summary>
public sealed record ScenarioAuthorization(ScenarioIdentity Identity, ScenarioGrant Grant);

/// <summary>Owned scenario authority, command results and queued decisions, without live continuations.
/// This component is not a full save: the world, RNG, round, player task/delivery state and content
/// must be restored separately. Capture and the validating codec construct it; no VM stack or callback is retained.</summary>
public sealed class ScenarioCommandState
{
    internal sealed record Binding(ScenarioAuthorization Authorization, bool Active, ulong SubmissionCursor);
    internal sealed record Command(ControllerId Controller, CommandRequest Request, CommandUpdate Update, bool DialogStarted,
        ScenarioTechnologyCommandState? Technology = null, ScenarioCreationCommandState? Creation = null);
    internal readonly RuntimeId Runtime;
    internal readonly SessionId Session;
    internal readonly ulong NextSession, NextParticipant, NextController, NextCommand, NextInteraction, Revision, Clock;
    internal readonly OwnedList<Participant> Participants;
    internal readonly OwnedList<Binding> Bindings;
    internal readonly OwnedList<Command> Commands;
    internal readonly OwnedList<Work> Ready;
    public OwnedList<ScenarioAuthorization> Authorizations { get; }

    internal ScenarioCommandState(RuntimeId runtime, SessionId session, ulong nextSession, ulong nextParticipant,
        ulong nextController, ulong nextCommand, ulong nextInteraction, ulong revision, ulong clock,
        OwnedList<Participant> participants, OwnedList<Binding> bindings, OwnedList<Command> commands, OwnedList<Work> ready)
    {
        Runtime = runtime;
        Session = session;
        NextSession = nextSession;
        NextParticipant = nextParticipant;
        NextController = nextController;
        NextCommand = nextCommand;
        NextInteraction = nextInteraction;
        Revision = revision;
        Clock = clock;
        Participants = participants;
        Bindings = bindings;
        Commands = commands;
        Ready = ready;
        Authorizations = new(bindings.Select(b => b.Authorization));
    }

    internal ScenarioCommandState(RuntimeState state, ulong clock)
    {
        Runtime = state.Identity;
        Session = state.Session;
        Clock = clock;
        NextSession = state.NextSession;
        NextParticipant = state.NextParticipant;
        NextController = state.NextController;
        NextCommand = state.NextCommand;
        NextInteraction = state.NextInteraction;
        Revision = state.Revision;
        Participants = new(state.Participants.Values);
        // Revocation removes the public binding, but accepted work and retained results still own
        // its inactive lease. Include those owners without reactivating them.
        Bindings = new(state.ScenarioLeases.Values.Concat(state.Commands.Values.Where(c => c.Scenario is not null).Select(c => c.Scenario!))
            .DistinctBy(l => l.Identity.Controller).OrderBy(l => l.Identity.Controller.Value)
            .Select(l => new Binding(new(l.Identity, l.Grant), l.Active, l.SubmissionCursor)));
        Authorizations = new(Bindings.Select(b => b.Authorization));
        Commands = new(state.Commands.Values.Where(c => c.Scenario is not null).Select(c => new Command(
            c.Scenario!.Identity.Controller, c.Request, c.Update with { Committed = new(c.Effects) },
            c.Continuation is SessionRuntime.ScenarioOperation { DialogStarted: true },
            (c.Continuation as SessionRuntime.ScenarioOperation)?.CaptureTechnology(),
            (c.Continuation as SessionRuntime.ScenarioOperation)?.CaptureCreation())));
        Ready = new(state.Ready.Where(w => state.Commands[w.Command.Value].Scenario is not null));
    }
}

public sealed partial class SessionRuntime
{
    private void ScenarioStateBoundary(bool capture = false)
    {
        state.RequireActive();
        // The round host keeps a storage pin for its lifetime. This component neither replaces
        // that storage nor resumes the round; only active execution excludes a command boundary.
        if (state.Advancing || state.Replay is not null || state.SingleReplay is not null && !(capture && state.SingleReplay.NativeScenario)
            || state.Requests.Count != 0 || state.Replies.Count != 0 || state.Received.Count != 0
            || state.Participants.Values.Any(p => p.Connection is not null)
            || state.World.Globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat))
        { throw new InvalidOperationException("Scenario command state requires a local scenario owner between steps without peer work or an incompatible replay"); }
    }

    /// <summary>Capture without pumping the command queue or expiring a deadline. Accepted choice,
    /// timeout and cancellation inputs remain queued exactly once. Terminal player bookkeeping is
    /// outside this component; active player operations must finish before capture.</summary>
    public ScenarioCommandState CaptureScenarioCommands() => CaptureScenarioCommands(false);
    private ScenarioCommandState CaptureScenarioCommands(bool ownerRound)
    {
        ScenarioStateBoundary(capture: true);
        if (!state.ScenarioAuthorityUsed || state.Commands.Values.Any(c => c.Scenario is null && !c.Update.Status.Terminal()
                && (!ownerRound || !ReferenceEquals(c, PendingRoundRecord()) && !ReferenceEquals(c, PendingPlayerDialogRecord())
                    && !ReferenceEquals(c, PendingDestructionRecord()) && !ReferenceEquals(c, PendingUnitCreationRecord()) && !ReferenceEquals(c, PendingTechnologyRecord()) && !ReferenceEquals(c, PendingResearchChoiceRecord()) && !ReferenceEquals(c, PendingResearchCompletionRecord()) && !ReferenceEquals(c, PendingGovernmentSelectionRecord())
                    && !ReferenceEquals(c, PendingArrivalMoveRecord()) && !ReferenceEquals(c, PendingCouncilRecord()) && !ReferenceEquals(c, PendingForeignRecord()) && !ReferenceEquals(c, PendingRateEditRecord()) && !ReferenceEquals(c, PendingHotseatRoundRecord())))
            || state.Ready.Any(w => state.Commands[w.Command.Value].Scenario is null
                && (!ownerRound || w.Command != PendingRoundRecord()?.Update.Correlation.Command && w.Command != PendingPlayerDialogRecord()?.Update.Correlation.Command
                    && w.Command != PendingDestructionRecord()?.Update.Correlation.Command && w.Command != PendingUnitCreationRecord()?.Update.Correlation.Command && w.Command != PendingTechnologyRecord()?.Update.Correlation.Command && w.Command != PendingResearchChoiceRecord()?.Update.Correlation.Command && w.Command != PendingResearchCompletionRecord()?.Update.Correlation.Command && w.Command != PendingGovernmentSelectionRecord()?.Update.Correlation.Command
                    && w.Command != PendingArrivalMoveRecord()?.Update.Correlation.Command && w.Command != PendingCouncilRecord()?.Update.Correlation.Command && w.Command != PendingForeignRecord()?.Update.Correlation.Command && w.Command != PendingRateEditRecord()?.Update.Correlation.Command && w.Command != PendingHotseatRoundRecord()?.Update.Correlation.Command))
            || state.Commands.Values.Any(c => c.Scenario is not null && !SupportedScenarioContinuation(c)))
        { throw new InvalidOperationException("Scenario command state requires only supported scenario continuations"); }
        state.Checkpointing = true;
        try
        { return new(state, dialogClock!.Milliseconds); }
        finally { state.Checkpointing = false; }
    }

    internal ScenarioCommandState CaptureOwnerScenarioCommands() => CaptureScenarioCommands(true);

    private static bool SupportedScenarioContinuation(CommandRecord command) => command.PlayerActor is null && command.Executor is null
        && command.ReplyTo is null && !command.ResultApplication && command.Resolved.Count == 0
        && (command.Continuation is null || command.Continuation is ScenarioOperation { CanCapture: true });

    /// <summary>Install into a separately staged, matching session with no command history or scenario
    /// leases. The host must independently approve every saved identity and grant, including revoked
    /// history. Returns only active clients; revoked leases remain revoked. No operation is executed.
    /// Pending deadlines retain their remaining duration on the supplied clock. The caller installs the
    /// complete candidate only after world, round, task and content restoration have also succeeded.</summary>
    public OwnedList<IScenarioClient> RestoreScenarioCommands(ScenarioCommandState saved,
        OwnedList<ScenarioAuthorization> authorized, IPlatformClock clock)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(authorized);
        ArgumentNullException.ThrowIfNull(clock);
        ScenarioStateBoundary();
        if (state.ScenarioAuthorityUsed || state.ScenarioLeases.Count != 0 || state.Commands.Count != 0 || state.Ready.Count != 0
            || state.Leases.Values.Any(l => l.Updates.Count != 0 || l.DeliveredEffects.Count != 0))
        { throw new InvalidOperationException("Restore scenario commands into an unused candidate session"); }
        if (saved.Runtime != state.Identity || saved.Session != state.Session
            || !saved.Participants.SequenceEqual(state.Participants.Values)
            || !saved.Authorizations.Equals(authorized)
            || saved.Bindings.Any(b => state.Leases.ContainsKey(b.Authorization.Identity.Controller.Value))
            || state.NextSession > saved.NextSession || state.NextParticipant > saved.NextParticipant
            || state.NextController > saved.NextController || state.NextCommand > saved.NextCommand
            || state.NextInteraction > saved.NextInteraction || state.Revision > saved.Revision)
        { throw new ArgumentException("Scenario command state identity, authority, seats or counters do not match the candidate"); }

        foreach (var command in saved.Commands.Where(c => ScenarioVariableCommand(c.Request.Name)))
        {
            string name = ((CommandValue.Text)CommandDescriptor.Value(command.Request.Arguments, "name")).Value;
            int index = state.World.ScenarioVariables.Find(name);
            if (index < 0 || !state.World.ScenarioVariables.Read(index).SameType(VariableValue(CommandDescriptor.Value(command.Request.Arguments, "value"))))
            { throw new InvalidDataException("Saved scenario command no longer matches its variable declaration"); }
        }
        state.Checkpointing = true;
        try
        { return RestoreScenarioCommandsCore(saved, clock); }
        finally { state.Checkpointing = false; }
    }

    private OwnedList<IScenarioClient> RestoreScenarioCommandsCore(ScenarioCommandState saved, IPlatformClock clock)
    {
        // All restoration work is staged before publishing dictionaries/counters or recipient updates.
        var bindings = saved.Bindings.ToDictionary(b => b.Authorization.Identity.Controller.Value,
            b => new ScenarioLease(b.Authorization.Identity, b.Authorization.Grant) { Active = b.Active, SubmissionCursor = b.SubmissionCursor });
        ulong now = clock.Milliseconds;
        var commands = new List<CommandRecord>();
        foreach (var command in saved.Commands)
        {
            var lease = bindings[command.Controller.Value];
            PlayerDialog? dialog = null;
            ParticipantId? recipient = null;
            if (command.Request.Name == ScenarioDialog)
            {
                dialog = PlayerDialog.Parse(((CommandValue.Text)CommandDescriptor.Value(command.Request.Arguments, "spec")).Value);
                recipient = new(ulong.Parse(((CommandValue.Text)CommandDescriptor.Value(command.Request.Arguments, "recipient")).Value,
                    CultureInfo.InvariantCulture));
            }
            var update = command.Update;
            if (update.Interaction is { Spec.Deadline: { } deadline } interaction)
            {
                ulong remaining = deadline > saved.Clock ? deadline - saved.Clock : 0;
                update = update with { Interaction = interaction with { Spec = interaction.Spec with { Deadline = checked(now + remaining) } } };
            }
            var record = new CommandRecord(null, command.Request, ScenarioDefinition(state, lease, command.Request, dialog, recipient, clock), update)
            {
                Scenario = lease,
                Continuation = command.DialogStarted || command.Technology is not null || command.Creation is not null
                    ? new ScenarioOperation(state, lease, command.Request, dialog, recipient, clock,
                        restoreDialog: command.DialogStarted, technology: command.Technology, creation: command.Creation) : null
            };
            record.Effects.AddRange(update.Committed);
            commands.Add(record);
        }
        var clients = new OwnedList<IScenarioClient>(bindings.Values.Where(l => l.Active).Select(l => new ScenarioClient(state, l, clock)));
        foreach (var binding in bindings.Where(b => b.Value.Active))
        { state.ScenarioLeases.Add(binding.Key, binding.Value); }
        foreach (var command in commands)
        { state.Commands.Add(command.Update.Correlation.Command.Value, command); }
        foreach (var input in saved.Ready)
        { state.Ready.Enqueue(input); }
        state.NextSession = saved.NextSession;
        state.NextParticipant = saved.NextParticipant;
        state.NextController = saved.NextController;
        state.NextCommand = saved.NextCommand;
        state.NextInteraction = saved.NextInteraction;
        state.Revision = saved.Revision;
        state.ScenarioAuthorityUsed = true;
        state.CityReports.Clear();
        state.AdvisorReports.Clear();
        dialogClock = clock;
        foreach (var lease in state.Leases.Values.Where(l => l.Active))
        { RestorePendingUpdates(state, lease); }
        return clients;
    }
}
