using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;

namespace OpenCiv2.Session;

internal sealed record PendingRoundCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, SinglePlayerRoundEventState Round);
internal sealed record TerminalPlayerCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor, CommandUpdate Update);
internal sealed record PendingGovernmentSelectionCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, GovernmentSelectionOperationState? Government);
internal sealed record PendingResearchCompletionCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, ResearchCompletionOperationState? Research);
internal sealed record PendingResearchChoiceCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, ResearchSelectionOperationState? Research);
internal sealed record PendingDestructionCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, WorldDestructionEditorOperationState? Destruction);
internal sealed record PendingUnitCreationCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, UnitCreationEditorOperationState? UnitCreation);
internal sealed record PendingTechnologyCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, TechnologyEditorOperationState? Technology);
internal sealed record SinglePlayerOwnerState(ClientIdentity Frontend, CheckpointCounters Counters,
    OwnedList<TerminalPlayerCommand> PlayerCommands, OwnedList<CommandUpdate> Updates,
    OwnedList<KeyValuePair<CommandId, int>> DeliveredEffects, OwnedList<KeyValuePair<CivilizationSlot, PlayerNoticeState>> Notices,
    OwnedList<KeyValuePair<CityTarget, PreparedCityReport>> CityReports,
    OwnedList<KeyValuePair<(CivilizationSlot, AdvisorKind), PreparedAdvisorReport>> AdvisorReports)
{
    internal RateHolds RateHolds { get; init; }
    internal PendingGovernmentSelectionCommand? GovernmentSelection { get; init; }
    internal ulong FrontendSubmissionCursor { get; init; }
    internal OwnedList<PlayerAutomationState> Automations { get; init; } = OwnedList<PlayerAutomationState>.Empty;
    internal PendingPlayerDialog? Dialog { get; init; }
    internal PendingArrivalMoveCommand? ArrivalMove { get; init; }
    internal PendingCouncilCommand? Council { get; init; }
    internal PendingForeignCommand? Foreign { get; init; }
    internal PendingRateEditCommand? RateEdit { get; init; }
    internal PendingUnitCreationCommand? UnitCreation { get; init; }
    internal PendingDestructionCommand? Destruction { get; init; }
    internal PendingTechnologyCommand? Technology { get; init; }
    internal PendingResearchCompletionCommand? ResearchCompletion { get; init; }
    internal PendingResearchChoiceCommand? ResearchChoice { get; init; }
}

public sealed partial class SessionRuntime
{
    private CommandRecord? PendingRoundRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Request.Name is SinglePlayerSession.Advance or SinglePlayerSession.EndTurn
            && state.SinglePlayer?.CanCaptureRound(pending[0].Continuation) == true ? pending[0] : null;
    }
    internal bool CanCaptureSinglePlayerOwner(IPlayerClient frontend, OwnedList<ClientIdentity>? automations = null)
    {
        if (state.Commands.Values.Any(c => c.Scenario is not null && !SupportedScenarioContinuation(c)))
        { return false; }
        var identity = frontend.Identity;
        automations ??= OwnedList<ClientIdentity>.Empty;
        var round = PendingRoundRecord();
        var dialog = PendingPlayerDialogRecord();
        var unitCreation = PendingUnitCreationRecord();
        var destruction = PendingDestructionRecord();
        var technology = PendingTechnologyRecord();
        var research = PendingResearchChoiceRecord();
        var completion = PendingResearchCompletionRecord();
        var government = PendingGovernmentSelectionRecord();
        var rates = PendingRateEditRecord();
        var arrivalMove = PendingArrivalMoveRecord();
        var council = PendingCouncilRecord();
        var foreign = PendingForeignRecord();
        if (!CanCaptureAutomations(identity, automations) || automations.Count > 0 && state.SingleReplay is not null)
        { return false; }
        // The settled human boundary owns two pins; a pending entry event owns only the round pin.
        if (state.Advancing || state.Requests.Count != 0 || state.Replies.Count != 0 || state.Received.Count != 0
            || state.Replay is not null || state.SingleReplay is { NativeScenario: false }
            || state.Participants.Values.Any(p => p.Connection is not null) || state.World.Globals.Multiplayer != GameMode.SinglePlayer
            || state.Participants.Count != 1 || state.Leases.Count != automations.Count + 1 || state.SinglePlayer is null
            || state.Activities != (round is null ? 2 : 1) || round is null && !state.SinglePlayer.NeedsInput
            || !state.Leases.TryGetValue(identity.Controller.Value, out var lease) || !lease.Active || lease.Identity != identity
            || identity.Kind != ControllerKind.Frontend || identity.Access != AccessClass.Player
            || state.Participants.Values.Single().Id != identity.Participant
            || state.Commands.Values.Any(c => c.Scenario is null && ((!c.Update.Status.Terminal() || c.Continuation is not null)
                && !ReferenceEquals(c, round) && !ReferenceEquals(c, dialog) && !ReferenceEquals(c, technology) && !ReferenceEquals(c, research) && !ReferenceEquals(c, completion) && !ReferenceEquals(c, government) && !ReferenceEquals(c, arrivalMove) && !ReferenceEquals(c, council) && !ReferenceEquals(c, foreign) && !ReferenceEquals(c, rates) && !ReferenceEquals(c, unitCreation) && !ReferenceEquals(c, destruction) || c.Actor.Source is not null || c.Executor is not null
                || c.ReplyTo is not null || c.ResultApplication || c.Resolved.Count != 0))
            || state.Ready.Any(w => state.Commands[w.Command.Value].Scenario is null && w.Command != round?.Update.Correlation.Command
                && w.Command != dialog?.Update.Correlation.Command && w.Command != technology?.Update.Correlation.Command && w.Command != research?.Update.Correlation.Command && w.Command != completion?.Update.Correlation.Command && w.Command != government?.Update.Correlation.Command && w.Command != arrivalMove?.Update.Correlation.Command && w.Command != council?.Update.Correlation.Command && w.Command != foreign?.Update.Correlation.Command && w.Command != rates?.Update.Correlation.Command && w.Command != unitCreation?.Update.Correlation.Command && w.Command != destruction?.Update.Correlation.Command))
        { return false; }
        if (arrivalMove is not null)
        {
            return round is null && dialog is null && technology is null && research is null && completion is null && government is null
                && council is null && foreign is null && rates is null && unitCreation is null && destruction is null && automations.Count == 0
                && arrivalMove.Actor.Controller == identity.Controller && arrivalMove.Actor.Participant == identity.Participant && arrivalMove.Actor.Civilization == identity.Observer
                && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal()) && CanCaptureArrivalMoveCommand(arrivalMove);
        }
        if (council is not null)
        {
            return foreign is null && round is null && dialog is null && technology is null && research is null && completion is null && government is null && rates is null && unitCreation is null && destruction is null
                && (council.Actor.Controller == identity.Controller || automations.Any(a => a.Controller == council.Actor.Controller))
                && council.Actor.Participant == identity.Participant && council.Actor.Civilization == identity.Observer
                && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
                && CanCaptureCouncilCommand(council);
        }
        if (foreign is not null)
        {
            return round is null && dialog is null && technology is null && research is null && completion is null && government is null && rates is null && unitCreation is null && destruction is null
                && (foreign.Actor.Controller == identity.Controller || automations.Any(a => a.Controller == foreign.Actor.Controller))
                && foreign.Actor.Participant == identity.Participant && foreign.Actor.Civilization == identity.Observer
                && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
                && CanCaptureForeignCommand(foreign);
        }
        if (destruction is not null)
        {
            return round is null && dialog is null && technology is null && research is null && completion is null && government is null && rates is null && unitCreation is null
                && destruction.Actor.Controller == identity.Controller && destruction.Actor.Participant == identity.Participant
                && destruction.Actor.Civilization == identity.Observer
                && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
                && CanCaptureDestructionCommand(destruction);
        }
        if (unitCreation is not null)
        {
            return round is null && dialog is null && technology is null && research is null && completion is null && government is null && rates is null
                && unitCreation.Actor.Controller == identity.Controller && unitCreation.Actor.Participant == identity.Participant
                && unitCreation.Actor.Civilization == identity.Observer
                && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
                && CanCaptureUnitCreationCommand(unitCreation);
        }
        if (rates is not null)
        {
            return round is null && dialog is null && technology is null && research is null && completion is null && government is null
                && (rates.Actor.Controller == identity.Controller || automations.Any(a => a.Controller == rates.Actor.Controller))
                && rates.Actor.Participant == identity.Participant && rates.Actor.Civilization == identity.Observer
                && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
                && CanCaptureRateEditCommand(rates);
        }
        if (government is not null)
        {
            return round is null && dialog is null && technology is null && research is null && completion is null
                && government.Actor.Controller == identity.Controller && government.Actor.Participant == identity.Participant
                && government.Actor.Civilization == identity.Observer
                && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
                && CanCaptureGovernmentSelectionCommand(government);
        }
        if (completion is not null)
        {
            return round is null && dialog is null && technology is null && research is null && completion.Actor.Controller == identity.Controller
                && completion.Actor.Participant == identity.Participant && completion.Actor.Civilization == identity.Observer
                && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
                && CanCaptureResearchCompletionCommand(completion);
        }
        if (research is not null)
        {
            return round is null && dialog is null && technology is null && research.Actor.Controller == identity.Controller
                && research.Actor.Participant == identity.Participant && research.Actor.Civilization == identity.Observer
                && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
                && CanCaptureResearchChoiceCommand(research);
        }
        if (technology is not null)
        {
            return round is null && dialog is null && technology.Actor.Controller == identity.Controller
                && technology.Actor.Participant == identity.Participant && technology.Actor.Civilization == identity.Observer
                && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
                && CanCaptureTechnologyCommand(technology);
        }
        if (dialog is not null)
        {
            return round is null && automations.Any(a => a.Controller == dialog.Actor.Controller)
            && CanCapturePlayerDialog(dialog) && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal());
        }
        if (round is null)
        { return true; }
        var ready = state.Ready.Where(w => w.Command == round.Update.Correlation.Command).ToArray();
        return round.Actor.Controller == identity.Controller && round.Actor.Participant == identity.Participant
            && round.Actor.Civilization == identity.Observer && state.Ready.All(w => w.Command == round.Update.Correlation.Command)
            && state.Commands.Values.All(c => c.Scenario is null || c.Update.Status.Terminal())
            && (round.Update.Status == CommandStatus.AwaitingInteraction && round.Update.Interaction is not null && ready.Length == 0
                || round.Update.Status == CommandStatus.Pending && round.Update.Interaction is null && ready.Length == 1
                    && ready[0].Input.Kind is OperationInputKind.Choice or OperationInputKind.Cancel);
    }
    internal PendingRoundCommand? CapturePendingRound()
    {
        if (PendingRoundRecord() is not { } record)
        { return null; }
        return new(record.Actor, record.Request, record.Definition.Descriptor, Snapshot(record),
            state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input,
            state.SinglePlayer!.CaptureRound(record.Continuation!));
    }
    internal SinglePlayerOwnerState CaptureSinglePlayerOwner(IPlayerClient frontend, OwnedList<ClientIdentity>? automations = null, bool exactFrontendCursor = false)
    {
        state.RequireActive();
        if (!CanCaptureSinglePlayerOwner(frontend, automations))
        { throw new InvalidOperationException("Native owner capture requires one frontend and a supported input or event boundary"); }
        var identity = frontend.Identity;
        var lease = state.Leases[identity.Controller.Value];
        return new(identity, new(state.NextSession, state.NextParticipant, state.NextController, state.NextCommand, state.NextInteraction, state.Revision),
            new(state.Commands.Values.Where(c => c.Scenario is null && c.Update.Status.Terminal()).Select(c => new TerminalPlayerCommand(c.Actor, c.Request, c.Definition.Descriptor, Snapshot(c)))),
            new(lease.Updates), new(lease.DeliveredEffects), new(state.Notices.Select(p => new KeyValuePair<CivilizationSlot, PlayerNoticeState>(p.Key, p.Value.Capture()))),
            new(state.CityReports), new(state.AdvisorReports))
        {
            FrontendSubmissionCursor = exactFrontendCursor || PendingRoundRecord() is { } pendingRound && (state.SinglePlayer!.CaptureRound(pendingRound.Continuation!) is { Notices: not null } or { Entry.Global: not null }) || automations is { Count: > 0 } || (PendingDestructionRecord() is not null || PendingUnitCreationRecord() is not null || PendingTechnologyRecord() is not null || PendingResearchChoiceRecord() is not null || PendingResearchCompletionRecord() is not null || PendingGovernmentSelectionRecord() is not null || PendingArrivalMoveRecord() is not null || PendingCouncilRecord() is not null || PendingForeignRecord() is not null || PendingRateEditRecord() is not null || state.SinglePlayer!.RateHolds != default) ? lease.SubmissionCursor : 0,
            Automations = new((automations ?? OwnedList<ClientIdentity>.Empty).OrderBy(a => a.Controller.Value).Select(a =>
            {
                var automation = state.Leases[a.Controller.Value];
                return new PlayerAutomationState(a, automation.SubmissionCursor, new(automation.Updates),
                    new(automation.DeliveredEffects), automation.CaptureProductionEvents());
            })),
            Dialog = CapturePlayerDialog(),
            ArrivalMove = CaptureArrivalMoveCommand(),
            Council = CaptureCouncilCommand(),
            Foreign = CaptureForeignCommand(),
            RateEdit = CaptureRateEditCommand(),
            UnitCreation = CaptureUnitCreationCommand(),
            Destruction = CaptureDestructionCommand(),
            Technology = CaptureTechnologyCommand(),
            ResearchChoice = CaptureResearchChoiceCommand(),
            ResearchCompletion = CaptureResearchCompletionCommand(),
            GovernmentSelection = CaptureGovernmentSelectionCommand(),
            RateHolds = state.SinglePlayer!.RateHolds
        };
    }

    internal static SessionRuntime StageSinglePlayerOwner(NativeWorldState world, SinglePlayerOwnerState saved)
    {
        // ComposeLoaded creates this exact session, participant and frontend in that order.
        var runtime = new SessionRuntime(world.Process, saved.Frontend.Runtime);
        runtime.state.World = world.World;
        runtime.state.NextSession = saved.Frontend.Session.Value;
        runtime.state.NextParticipant = saved.Frontend.Participant.Value;
        runtime.state.NextController = saved.Frontend.Controller.Value;
        return runtime;
    }

    internal OwnedList<IPlayerClient> RestoreSinglePlayerOwner(SinglePlayerOwnerState saved, IPlayerClient frontend, IPlatformClock clock, PendingRoundCommand? pending = null, bool exactFrontendCursor = false)
    {
        state.RequireActive();
        if (frontend.Identity != saved.Frontend || state.Participants.Count != 1 || state.Leases.Count != 1
            || state.NextSession > saved.Counters.Session || state.NextParticipant > saved.Counters.Participant
            || state.NextController > saved.Counters.Controller || state.NextCommand > saved.Counters.Command
            || state.NextInteraction > saved.Counters.Interaction)
        { throw new InvalidDataException("Native owner identity/counters do not match the staged session"); }
        state.SinglePlayer!.RateHolds = saved.RateHolds;
        var commands = new List<CommandRecord>();
        foreach (var command in saved.PlayerCommands)
        {
            var definition = command.Request.Name == EditorGovernmentSelection ? state.SinglePlayer!.EditorGovernmentSelectionDefinition()
                : command.Request.Name == EditorResearchCompletion ? state.SinglePlayer!.EditorResearchCompletionDefinition()
                : command.Request.Name == EditorResearchChoice ? state.SinglePlayer!.EditorResearchChoiceDefinition()
                : command.Request.Name == EditorUnitCreation ? state.SinglePlayer!.EditorUnitCreationDefinition()
                : command.Request.Name == EditorDestruction ? state.SinglePlayer!.EditorDestructionDefinition(command.Descriptor == EditorMenuDestructionDescriptor)
                : command.Request.Name == EditorTechnology ? state.SinglePlayer!.EditorTechnologyDefinition()
                : state.Definitions.GetValueOrDefault(command.Request.Name);
            if (definition is null || definition.Descriptor != command.Descriptor
                || !command.Update.Status.Terminal() || state.Commands.ContainsKey(command.Update.Correlation.Command.Value))
            { throw new InvalidDataException("Native owner command descriptors changed"); }
            var record = new CommandRecord(command.Actor, command.Request, definition, command.Update);
            record.Effects.AddRange(command.Update.Committed);
            commands.Add(record);
        }
        if (pending is not null)
        {
            if (!state.Definitions.TryGetValue(pending.Request.Name, out var definition) || definition.Descriptor != pending.Descriptor
                || state.Commands.ContainsKey(pending.Update.Correlation.Command.Value))
            { throw new InvalidDataException("Pending round command descriptor changed"); }
            ScenarioDisplay.Restore(pending.Round.Entry?.Trigger, pending.Update);
            var continuation = state.SinglePlayer!.RestoreRound(pending.Round);
            var record = new CommandRecord(pending.Actor, pending.Request, definition, pending.Update) { Continuation = continuation };
            record.Effects.AddRange(pending.Update.Committed);
            commands.Add(record);
        }
        var automationLeases = saved.Automations.Select(a => new Lease(a.Identity) { SubmissionCursor = a.SubmissionCursor }).ToArray();
        if (automationLeases.Any(l => state.Leases.ContainsKey(l.Identity.Controller.Value) || state.ScenarioLeases.ContainsKey(l.Identity.Controller.Value)))
        { throw new InvalidDataException("Saved player controller collides with existing authority"); }
        if (saved.Dialog is { } dialog)
        { commands.Add(RestorePlayerDialog(dialog, clock)); }
        if (saved.ArrivalMove is { } arrivalMove)
        { commands.Add(RestoreArrivalMoveCommand(arrivalMove)); }
        if (saved.Council is { } council)
        { commands.Add(RestoreCouncilCommand(council)); }
        if (saved.Foreign is { } foreign)
        { commands.Add(RestoreForeignCommand(foreign)); }
        if (saved.RateEdit is { } rates)
        { commands.Add(RestoreRateEditCommand(rates)); }
        if (saved.Destruction is { } destruction)
        {
            bool refocus = destruction.Descriptor == EditorMenuDestructionDescriptor;
            var record = new CommandRecord(destruction.Actor, destruction.Request, state.SinglePlayer!.EditorDestructionDefinition(refocus), destruction.Update)
            { Continuation = destruction.Destruction is { } retained ? state.SinglePlayer.RestoreDestruction(destruction.Request, retained, refocus) : null };
            record.Effects.AddRange(destruction.Update.Committed);
            commands.Add(record);
        }
        if (saved.UnitCreation is { } unitCreation)
        {
            var record = new CommandRecord(unitCreation.Actor, unitCreation.Request, state.SinglePlayer!.EditorUnitCreationDefinition(), unitCreation.Update)
            { Continuation = unitCreation.UnitCreation is { } retained ? state.SinglePlayer.RestoreUnitCreation(unitCreation.Request, retained) : null };
            record.Effects.AddRange(unitCreation.Update.Committed);
            commands.Add(record);
        }
        if (saved.Technology is { } technology)
        {
            var record = new CommandRecord(technology.Actor, technology.Request, state.SinglePlayer!.EditorTechnologyDefinition(), technology.Update)
            { Continuation = technology.Technology is { } retained ? state.SinglePlayer.RestoreTechnology(technology.Request, retained) : null };
            record.Effects.AddRange(technology.Update.Committed);
            commands.Add(record);
        }
        if (saved.GovernmentSelection is { } government)
        {
            var record = new CommandRecord(government.Actor, government.Request, state.SinglePlayer!.EditorGovernmentSelectionDefinition(), government.Update)
            { Continuation = government.Government is { } retained ? state.SinglePlayer.RestoreGovernmentSelection(government.Request, retained) : null };
            if (government.Update.Interaction?.Spec is { } spec && government.Government is { Rates: null, Prepared: { } prepared } selection && spec == prepared)
            {
                GovernmentDisplay.Bind(spec, state.Process.Rules.Definitions, state.World.Civilizations[selection.Civilization].Government);
            }
            RateDisplay.Restore(government.Update.Interaction?.Spec, government.Government?.Rates, state.Process.Rules.Definitions);
            record.Effects.AddRange(government.Update.Committed);
            commands.Add(record);
        }
        if (saved.ResearchCompletion is { } completion)
        {
            var record = new CommandRecord(completion.Actor, completion.Request, state.SinglePlayer!.EditorResearchCompletionDefinition(), completion.Update)
            { Continuation = completion.Research is { } retained ? state.SinglePlayer.RestoreResearchCompletion(completion.Request, retained) : null };
            record.Effects.AddRange(completion.Update.Committed);
            commands.Add(record);
        }
        if (saved.ResearchChoice is { } research)
        {
            var record = new CommandRecord(research.Actor, research.Request, state.SinglePlayer!.EditorResearchChoiceDefinition(), research.Update)
            { Continuation = research.Research is { } retained ? state.SinglePlayer.RestoreResearchChoice(research.Request, retained) : null };
            record.Effects.AddRange(research.Update.Committed);
            commands.Add(record);
        }
        var notices = saved.Notices.Select(p => new KeyValuePair<CivilizationSlot, PlayerNoticeHistory>(p.Key, PlayerNoticeHistory.Restore(p.Value))).ToArray();
        foreach (var command in commands)
        { state.Commands.Add(command.Update.Correlation.Command.Value, command); }
        if (pending?.Input is { } input)
        { state.Ready.Enqueue(new(pending.Update.Correlation.Command, input)); }
        if (saved.Dialog?.Input is { } dialogInput)
        { state.Ready.Enqueue(new(saved.Dialog.Update.Correlation.Command, dialogInput)); }
        if (saved.ArrivalMove?.Input is { } arrivalInput)
        { state.Ready.Enqueue(new(saved.ArrivalMove.Update.Correlation.Command, arrivalInput)); }
        if (saved.Council?.Input is { } councilInput)
        { state.Ready.Enqueue(new(saved.Council.Update.Correlation.Command, councilInput)); }
        if (saved.Foreign?.Input is { } foreignInput)
        { state.Ready.Enqueue(new(saved.Foreign.Update.Correlation.Command, foreignInput)); }
        if (saved.RateEdit?.Input is { } rateInput)
        { state.Ready.Enqueue(new(saved.RateEdit.Update.Correlation.Command, rateInput)); }
        if (saved.Destruction?.Input is { } destructionInput)
        { state.Ready.Enqueue(new(saved.Destruction.Update.Correlation.Command, destructionInput)); }
        if (saved.UnitCreation?.Input is { } unitCreationInput)
        { state.Ready.Enqueue(new(saved.UnitCreation.Update.Correlation.Command, unitCreationInput)); }
        if (saved.Technology?.Input is { } technologyInput)
        { state.Ready.Enqueue(new(saved.Technology.Update.Correlation.Command, technologyInput)); }
        if (saved.GovernmentSelection?.Input is { } governmentInput)
        { state.Ready.Enqueue(new(saved.GovernmentSelection.Update.Correlation.Command, governmentInput)); }
        if (saved.ResearchCompletion?.Input is { } completionInput)
        { state.Ready.Enqueue(new(saved.ResearchCompletion.Update.Correlation.Command, completionInput)); }
        if (saved.ResearchChoice?.Input is { } researchInput)
        { state.Ready.Enqueue(new(saved.ResearchChoice.Update.Correlation.Command, researchInput)); }
        foreach (var automation in automationLeases)
        { state.Leases.Add(automation.Identity.Controller.Value, automation); }
        state.NextSession = saved.Counters.Session;
        state.NextParticipant = saved.Counters.Participant;
        state.NextController = saved.Counters.Controller;
        state.NextCommand = saved.Counters.Command;
        state.NextInteraction = saved.Counters.Interaction;
        state.Revision = saved.Counters.Revision;
        var lease = state.Leases[saved.Frontend.Controller.Value];
        // Versions 1–3 predate lease cursors. Recover the retained frontend lower bound
        // so starting a new player task after an older save can emit a valid v4 image.
        // Version 4 keeps its exact persisted cursor, including retired submissions.
        lease.SubmissionCursor = exactFrontendCursor || pending?.Round.Notices is not null || saved.Automations.Count > 0 || (saved.Destruction is not null || saved.UnitCreation is not null || saved.Technology is not null || saved.ResearchChoice is not null || saved.ResearchCompletion is not null || saved.GovernmentSelection is not null || saved.ArrivalMove is not null || saved.Council is not null || saved.Foreign is not null || saved.RateEdit is not null || saved.RateHolds != default) ? saved.FrontendSubmissionCursor
            : saved.PlayerCommands.Where(c => c.Actor.Controller == saved.Frontend.Controller)
                .Select(c => c.Update.Correlation.Command.Value).Append(pending?.Update.Correlation.Command.Value ?? 0).Max();
        RestorePlayerDelivery(lease, saved.Updates, saved.DeliveredEffects);
        foreach (var automation in saved.Automations)
        {
            var restoredLease = state.Leases[automation.Identity.Controller.Value];
            RestorePlayerDelivery(restoredLease, automation.Updates, automation.DeliveredEffects);
            restoredLease.RestoreProductionEvents(automation.Production);
        }
        state.Notices.Clear();
        foreach (var notice in notices)
        { state.Notices.Add(notice.Key, notice.Value); }
        state.CityReports.Clear();
        foreach (var report in saved.CityReports)
        { state.CityReports.Add(report.Key, report.Value); }
        state.AdvisorReports.Clear();
        foreach (var report in saved.AdvisorReports)
        { state.AdvisorReports.Add(report.Key, report.Value); }
        dialogClock = clock;
        return new(automationLeases.Select(l => (IPlayerClient)new PlayerClient(state, l)));
    }
    private void RestorePlayerDelivery(Lease lease, OwnedList<CommandUpdate> updates, OwnedList<KeyValuePair<CommandId, int>> effects)
    {
        lease.Updates.Clear();
        foreach (var update in updates)
        {
            // Only a still-live prompt receives the restored clock-domain deadline. Withdrawn
            // historical prompts retain queue order and are followed by their accepted withdrawal.
            var current = state.Commands.GetValueOrDefault(update.Correlation.Command.Value)?.Update.Interaction;
            lease.Updates.Enqueue(update.Interaction is { } original && current?.Id == original.Id
                ? update with { Interaction = current } : update);
        }
        lease.DeliveredEffects.Clear();
        foreach (var cursor in effects)
        { lease.DeliveredEffects.Add(cursor.Key, cursor.Value); }
    }
}
