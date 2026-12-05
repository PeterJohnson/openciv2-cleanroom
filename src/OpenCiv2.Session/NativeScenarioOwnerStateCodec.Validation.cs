using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    internal static void Validate(NativeScenarioOwnerState saved)
    {
        Require(saved.Owner.ArrivalMove is null || saved.Owner.ArrivalMove.Move.Movement.Finish.Capture is not null, "native scenarios admit only capture city-report arrival checkpoints");
        _ = GameRuleIdentityContent.Encode(saved.InitialRules);
        _ = GameRuleIdentityContent.Encode(saved.LiveRules);
        Require(!string.IsNullOrWhiteSpace(saved.Scenario) && !string.IsNullOrWhiteSpace(saved.Call)
            && saved.ActivatedScripts.All(s => !string.IsNullOrWhiteSpace(s))
            && saved.ActivatedScripts.Distinct(StringComparer.Ordinal).Count() == saved.ActivatedScripts.Count
            && (saved.ScriptsEnabled || saved.ActivatedScripts.Count == 0), "invalid scenario/task identity");
        NativeEventSnapshotCodec.ValidateBindings(saved.Events.Events, saved.Events.EditedSounds);
        Require(saved.Events.CivilizationNames.Count == EntityLimits.Civilizations
            && saved.Events.Events.Distinct(StringComparer.Ordinal).Count() == saved.Events.Events.Count, "invalid event binding identities");
        ValidateOwner(new(saved.Owner, saved.Files, saved.Input, saved.RoundCommand, saved.Commands, saved.Authorizations, saved.Call,
            ExactFrontendCursor: saved.Owner.ArrivalMove is not null || saved.RoundCommand?.Round.Entry?.Global is not null || saved.RoundCommand?.Round.Notices is not null || saved.Owner.Destruction is not null || saved.Owner.UnitCreation is not null || saved.Owner.Technology is not null || saved.Owner.ResearchChoice is not null || saved.Owner.ResearchCompletion is not null || HasGovernmentState(saved.Owner) || saved.Owner.RateEdit is not null || saved.Owner.Council is not null || saved.Owner.Foreign is not null));
    }

    private sealed record OwnerValidation(SinglePlayerOwnerState Owner, ClassicFileSnapshot Files,
        SinglePlayerInputState? Input, PendingRoundCommand? RoundCommand, OwnedList<byte> Commands,
        OwnedList<ScenarioAuthorization> Authorizations, string Call, bool ExactFrontendCursor = false);

    private static void ValidateOwner(OwnerValidation saved)
    {
        var owner = saved.Owner;
        var front = owner.Frontend;
        var counters = owner.Counters;
        Require(front.Runtime.Value != 0 && front.Session.Value > 0 && front.Session.Value < counters.Session
            && front.Participant.Value > 0 && front.Participant.Value < counters.Participant
            && front.Controller.Value > 0 && front.Controller.Value < counters.Controller
            && front.Observer.Value < EntityLimits.Civilizations
            && front.Kind == ControllerKind.Frontend && front.Access == AccessClass.Player
            && counters.Command > 0 && counters.Interaction > 0, "invalid frontend identity or counters");
        Require(!string.IsNullOrWhiteSpace(saved.Call), "missing owner call");
        Require((saved.Input is null) != (saved.RoundCommand is null), "missing or competing owner input boundaries");
        if (saved.Input is { } input)
        {
            var round = input.Round;
            Require(round.CompletedRounds >= 0 && round.NextCivilization is >= 0 and <= EntityLimits.Civilizations
                && round.Civilization is >= 0 and < EntityLimits.Civilizations, "invalid human round state");
            HumanMovementPhase.ValidateInput(round.Human);
        }
        var commands = new Dictionary<CommandId, CommandUpdate>();
        foreach (var command in owner.PlayerCommands)
        {
            command.Descriptor.Validate();
            Require(command.Request.Name == command.Descriptor.Name
                && CommandDescriptor.ValidateValues(command.Descriptor.Arguments, command.Request.Arguments) is null
                && command.Update.Status.Terminal() && command.Update.Interaction is null
                && command.Actor.Participant == front.Participant && command.Actor.Civilization.Value < EntityLimits.Civilizations
                && command.Actor.Controller is { Value: > 0 } controller && controller.Value < counters.Controller
                && (command.Actor.Civilization == front.Observer || controller.Value < front.Controller.Value)
                && command.Actor.Source is null && command.Actor.Access == AccessClass.Player, "invalid terminal player command");
            Update(command.Update);
            Require(commands.TryAdd(command.Update.Correlation.Command, command.Update), "duplicate player command");
        }
        if (saved.RoundCommand is { } pending)
        {
            ValidatePendingRound(saved, pending);
            Update(pending.Update);
            Require(commands.TryAdd(pending.Update.Correlation.Command, pending.Update), "duplicate pending round command");
        }
        if (owner.Dialog is { } dialog)
        {
            ValidatePlayerDialog(saved, dialog);
            Update(dialog.Update);
            Require(commands.TryAdd(dialog.Update.Correlation.Command, dialog.Update), "duplicate pending dialog command");
        }
        if (owner.ArrivalMove is { } arrivalMove)
        {
            Require(saved.RoundCommand is null && saved.Input is not null && owner.Dialog is null && owner.Technology is null
                && owner.ResearchChoice is null && owner.ResearchCompletion is null && owner.GovernmentSelection is null
                && owner.RateEdit is null && owner.UnitCreation is null && owner.Destruction is null && owner.Foreign is null && owner.Council is null,
                "competing arrival movement boundary");
            ValidateArrivalMoveOwner(owner, arrivalMove);
            Update(arrivalMove.Update);
            Require(commands.TryAdd(arrivalMove.Update.Correlation.Command, arrivalMove.Update), "duplicate pending arrival move");
        }
        if (owner.Council is { } council)
        {
            Require(saved.RoundCommand is null && saved.Input is not null && owner.Dialog is null && owner.Technology is null
                && owner.ResearchChoice is null && owner.ResearchCompletion is null && owner.GovernmentSelection is null
                && owner.RateEdit is null && owner.UnitCreation is null && owner.Destruction is null && owner.Foreign is null, "competing council report boundary");
            ValidateCouncilOwner(owner, council, saved.Authorizations);
            Update(council.Update);
            Require(commands.TryAdd(council.Update.Correlation.Command, council.Update), "duplicate pending council command");
        }
        if (owner.Foreign is { } foreign)
        {
            Require(saved.RoundCommand is null && saved.Input is not null && owner.Dialog is null && owner.Technology is null
                && owner.ResearchChoice is null && owner.ResearchCompletion is null && owner.GovernmentSelection is null
                && owner.RateEdit is null && owner.UnitCreation is null && owner.Destruction is null, "competing foreign report boundary");
            ValidateForeignOwner(owner, foreign, saved.Authorizations);
            Update(foreign.Update);
            Require(commands.TryAdd(foreign.Update.Correlation.Command, foreign.Update), "duplicate pending foreign command");
        }
        if (owner.RateEdit is { } rates)
        {
            Require(saved.RoundCommand is null && saved.Input is not null && owner.Dialog is null && owner.Technology is null
                && owner.ResearchChoice is null && owner.ResearchCompletion is null && owner.GovernmentSelection is null,
                "competing rate edit boundary");
            ValidateRateEditOwner(owner, owner.RateHolds, rates, saved.Authorizations);
            Update(rates.Update);
            Require(commands.TryAdd(rates.Update.Correlation.Command, rates.Update), "duplicate pending rate command");
        }
        if (owner.Destruction is { } destruction)
        {
            ValidateDestructionOwner(saved, destruction);
            Update(destruction.Update);
            Require(commands.TryAdd(destruction.Update.Correlation.Command, destruction.Update), "duplicate pending destruction command");
        }
        if (owner.UnitCreation is { } unitCreation)
        {
            ValidateUnitCreationOwner(saved, unitCreation);
            Update(unitCreation.Update);
            Require(commands.TryAdd(unitCreation.Update.Correlation.Command, unitCreation.Update), "duplicate pending unit creation command");
        }
        if (owner.Technology is { } technology)
        {
            ValidateTechnologyOwner(saved, technology);
            Update(technology.Update);
            Require(commands.TryAdd(technology.Update.Correlation.Command, technology.Update), "duplicate pending technology command");
        }
        if (owner.GovernmentSelection is { } government)
        {
            ValidateGovernmentSelectionOwner(saved, government);
            Update(government.Update);
            Require(commands.TryAdd(government.Update.Correlation.Command, government.Update), "duplicate pending government command");
        }
        if (owner.ResearchCompletion is { } completion)
        {
            ValidateResearchCompletionOwner(saved, completion);
            Update(completion.Update);
            Require(commands.TryAdd(completion.Update.Correlation.Command, completion.Update), "duplicate pending completion command");
        }
        if (owner.ResearchChoice is { } research)
        {
            ValidateResearchChoiceOwner(saved, research);
            Update(research.Update);
            Require(commands.TryAdd(research.Update.Correlation.Command, research.Update), "duplicate pending research command");
        }
        if (saved.Commands.Count != 0)
        {
            var scenario = ScenarioCommandStateCodec.Decode(saved.Commands.ToArray());
            Require(scenario.Runtime == front.Runtime && scenario.Session == front.Session
                && scenario.NextSession == counters.Session && scenario.NextParticipant == counters.Participant
                && scenario.NextController == counters.Controller && scenario.NextCommand == counters.Command
                && scenario.NextInteraction == counters.Interaction && scenario.Revision == counters.Revision
                && scenario.Participants.Count == 1 && scenario.Participants[0].Id == front.Participant
                && scenario.Participants[0].Civilization == front.Observer && scenario.Authorizations.Equals(saved.Authorizations),
                "scenario/player authority mismatch");
            foreach (var command in scenario.Commands)
            {
                Require(saved.RoundCommand is null && owner.Dialog is null && owner.Technology is null && owner.ResearchChoice is null && owner.ResearchCompletion is null && owner.GovernmentSelection is null && owner.RateEdit is null && owner.Council is null && owner.Foreign is null && owner.UnitCreation is null && owner.Destruction is null && owner.ArrivalMove is null || command.Update.Status.Terminal(), "competing pending commands");
                Require(commands.TryAdd(command.Update.Correlation.Command, command.Update), "overlapping command identity");
            }
            Require(saved.RoundCommand is null && owner.Dialog is null && owner.Technology is null && owner.ResearchChoice is null && owner.ResearchCompletion is null && owner.GovernmentSelection is null && owner.RateEdit is null && owner.Council is null && owner.Foreign is null && owner.UnitCreation is null && owner.Destruction is null && owner.ArrivalMove is null || scenario.Ready.Count == 0, "competing scenario work");
        }
        else
        { Require(saved.Authorizations.Count == 0, "authority without commands"); }
        ValidatePlayers(saved, commands, Update);
        foreach (var update in owner.Updates)
        {
            Update(update);
            Require(commands.ContainsKey(update.Correlation.Command), "delivery references missing command");
        }
        Unique(owner.DeliveredEffects.Select(p => p.Key));
        foreach (var cursor in owner.DeliveredEffects)
        { Require(commands.TryGetValue(cursor.Key, out var command) && cursor.Value >= 0 && cursor.Value <= command.Committed.Count, "invalid effect delivery cursor"); }
        Unique(owner.Notices.Select(p => p.Key));
        foreach (var notice in owner.Notices)
        { Require(notice.Key.Value < EntityLimits.Civilizations, "invalid notice history owner"); _ = PlayerNoticeHistory.Restore(notice.Value); }
        Unique(owner.CityReports.Select(p => p.Key));
        Unique(owner.AdvisorReports.Select(p => p.Key));
        foreach (var report in owner.CityReports)
        { Require(report.Key == report.Value.City.City && report.Value.City.Owner == front.Observer, "invalid city report owner"); Observation(report.Value.Observation); }
        foreach (var report in owner.AdvisorReports)
        { Require(report.Key.Item1 == front.Observer && report.Key.Item2 == report.Value.Report.Kind && report.Value.Report.Heading.Actor == front.Observer, "invalid advisor report owner"); Observation(report.Value.Observation); }
        ValidateFiles(saved.Files);
        void Observation(LiveObservation observation) => Require(observation.Runtime == front.Runtime && observation.Session == front.Session
            && observation.Observer == front.Observer && observation.Revision <= counters.Revision, "invalid report observation");
        void Update(CommandUpdate update)
        {
            Require(update.Correlation.Runtime == front.Runtime && update.Correlation.Session == front.Session
                && update.Correlation.Command.Value > 0 && update.Correlation.Command.Value < counters.Command
                && Enum.IsDefined(update.Status), "invalid command update");
            ulong previous = 0;
            foreach (var effect in update.Committed)
            { Require(effect.Index > previous, "invalid effect order"); previous = effect.Index; }
            if (update.Interaction is { } interaction)
            {
                Require(interaction.Id.Value > 0 && interaction.Id.Value < counters.Interaction && interaction.Recipient == front.Participant
                    && interaction.Observer == front.Observer && (interaction.Spec.Recipient is null || interaction.Spec.Recipient == front.Participant), "invalid private delivery");
            }
        }
    }
    private static void ValidateFiles(ClassicFileSnapshot files)
    {
        Unique(files.Events.Select(e => e.Identity));
        Require(files.Events.All(e => e.Identity > 0 && e.Retained.Count == 40), "invalid imported event state");
        if (files.Records is { } records)
        {
            Require(records.Civilizations.Count == EntityLimits.Civilizations, "invalid opaque civilizations");
            Unique(records.Units.Select(p => p.Key));
            Unique(records.Cities.Select(p => p.Key));
            Require(records.Units.All(p => p.Key.Occupied) && records.Cities.All(p => p.Key.Occupied), "invalid opaque entity token");
            if (records.Map is { } map)
            { Regions(map.Regions); Regions(map.RetainedRegions); }
        }
        Regions(files.RetainedRegions);
    }
    private static void ValidatePendingRound(OwnerValidation saved, PendingRoundCommand pending)
    {
        var front = saved.Owner.Frontend;
        SinglePlayerRoundHost.ValidateEventState(pending.Round);
        pending.Descriptor.Validate();
        Require(pending.Request.Name is SinglePlayerSession.Advance or SinglePlayerSession.EndTurn
            && pending.Descriptor.Name == pending.Request.Name && pending.Descriptor.Access == AccessClass.Player
            && pending.Request.Arguments.Count == 0 && pending.Descriptor.Arguments.Count == 0
            && pending.Descriptor.Result.Equals(SinglePlayerRoundHost.ResultSchema)
            && pending.Actor.Participant == front.Participant && pending.Actor.Civilization == front.Observer
            && pending.Actor.Controller == front.Controller && pending.Actor.Access == AccessClass.Player && pending.Actor.Source is null
            && pending.Update.Code.Length == 0 && pending.Update.Result.Count == 0, "invalid pending round command");
        // ComposeLoaded uses the retained owner call for the round graph.
        if (pending.Round.Notices is { } notice)
        { ValidateNoticeDecision(notice.Operation, pending.Round.Civilization, pending.Round.CompletedRounds, saved.Call, pending.Update, pending.Input, saved.Owner, saved.Authorizations); }
        else
        {
            Require(pending.Round.Entry!.Call == saved.Call + "/play/round/" + pending.Round.CompletedRounds,
                "pending round call does not match its owner");
            if (pending.Round.Entry.Global is { } throne)
            {
                GlobalTurnOperation.ValidateState(throne);
                Require(throne.Global.Upgrade.Civilization == front.Observer.Value && throne.Prompt.Recipient == front.Participant,
                    "retained throne has a foreign observer");
                ValidateRoundReply(throne.Prompt, pending.Update, pending.Input, saved.Owner, saved.Authorizations);
            }
            else
            { ValidateRoundDecision(pending.Round.Entry.Trigger!, pending.Update, pending.Input, saved.Owner, saved.Authorizations); }
        }
    }
    private static void ValidateNoticeDecision(HumanTurnNoticesOperationState notice, int civilization, long rounds, string call,
        CommandUpdate update, OperationInput? accepted, SinglePlayerOwnerState owner, OwnedList<ScenarioAuthorization> authorizations)
    {
        HumanTurnNoticesOperation.ValidateState(notice);
        Require(notice.Notice.Call == call + "/play/round/" + rounds + "/civilization/" + civilization + "/notices"
            && notice.Notice.Owner == civilization && civilization == owner.Frontend.Observer.Value
            && notice.Prompt.Recipient == owner.Frontend.Participant, "turn notice invocation or private owner mismatch");
        ValidateRoundReply(notice.Prompt, update, accepted, owner, authorizations);
    }
    private static void ValidateRoundDecision(ScenarioTriggerOperationState trigger, CommandUpdate update, OperationInput? accepted,
        SinglePlayerOwnerState owner, OwnedList<ScenarioAuthorization> authorizations)
    {
        var front = owner.Frontend;
        var dispatch = trigger.Trigger.Dispatch!;
        InteractionSpec spec;
        if (dispatch.Phase is ScenarioDispatchPhase.Technology or ScenarioDispatchPhase.Creation)
        {
            Require(ScenarioCheckpointInteraction.Observer(dispatch) == front.Observer.Value, "foreign pending mechanic choice");
            spec = Required(trigger.PreparedInteraction);
            Require(spec.Recipient == front.Participant && spec.Deadline is null && spec.DefaultChoice is null
                && spec.Target is null && spec.TextInput is null && spec.CityReport is null && spec.PowerHistory is null,
                "unsupported nested mechanic prompt");
        }
        else
        {
            var text = Required(dispatch.Text);
            Require(text.Recipient == front.Observer.Value, "foreign pending scenario text");
            spec = new InteractionSpec(string.Join("\n", text.Lines), front.Participant, null, new([0]))
            { Options = new([new(0, "Continue")]) };
        }
        ValidateRoundReply(spec, update, accepted, owner, authorizations);
    }
    private static void ValidateRoundReply(InteractionSpec spec, CommandUpdate update, OperationInput? accepted,
        SinglePlayerOwnerState owner, OwnedList<ScenarioAuthorization> authorizations)
    {
        var front = owner.Frontend;
        if (accepted is null)
        {
            var interaction = update.Interaction;
            Require(update.Status == CommandStatus.AwaitingInteraction && interaction is not null
                && interaction.Spec == spec, "pending round prompt does not match retained text");
        }
        else
        {
            var reply = accepted;
            Require(update.Status == CommandStatus.Pending && update.Interaction is null
                && reply.Text is null, "invalid accepted round reply");
            if (reply.Source is { } actor)
            {
                Require(actor.Participant == front.Participant && actor.Civilization == front.Observer
                    && actor.Controller is { Value: > 0 } controller && controller.Value < owner.Counters.Controller
                    && authorizations.All(a => a.Identity.Controller != controller)
                    && Enum.IsDefined(actor.Access) && actor.Source is null,
                    "invalid round reply authority");
            }
            Require(reply.Kind == OperationInputKind.Choice && reply.Choice is { } choice && spec.Choices.Contains(choice) && reply.Source is not null
                || reply.Kind == OperationInputKind.Cancel && reply.Choice is null && spec.Cancellable, "unsupported round reply");
        }
    }
    private static void Unique<T>(IEnumerable<T> keys)
    { var seen = new HashSet<T>(); foreach (var key in keys) { Require(seen.Add(key), "duplicate metadata key"); } }
    private static void Regions(OwnedList<StoredRegionSummary>? regions)
    { Require(regions is null || regions.Count == MapLimits.Regions, "invalid opaque regions"); }
}
