using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    private static void Validate(NativeScenarioOwnerState saved)
    {
        _ = GameRuleIdentityContent.Encode(saved.InitialRules);
        _ = GameRuleIdentityContent.Encode(saved.LiveRules);
        var owner = saved.Owner;
        var front = owner.Frontend;
        var counters = owner.Counters;
        Require(front.Runtime.Value != 0 && front.Session.Value > 0 && front.Session.Value < counters.Session
            && front.Participant.Value > 0 && front.Participant.Value < counters.Participant
            && front.Controller.Value > 0 && front.Controller.Value < counters.Controller
            && front.Observer.Value is > 0 and < EntityLimits.Civilizations
            && front.Kind == ControllerKind.Frontend && front.Access == AccessClass.Player
            && counters.Command > 0 && counters.Interaction > 0, "invalid frontend identity or counters");
        Require(!string.IsNullOrWhiteSpace(saved.Scenario) && !string.IsNullOrWhiteSpace(saved.Call)
            && saved.ActivatedScripts.All(s => !string.IsNullOrWhiteSpace(s))
            && saved.ActivatedScripts.Distinct(StringComparer.Ordinal).Count() == saved.ActivatedScripts.Count
            && (saved.ScriptsEnabled || saved.ActivatedScripts.Count == 0), "invalid scenario/task identity");
        var round = saved.Input.Round;
        Require(round.CompletedRounds >= 0 && round.NextCivilization is >= 0 and <= EntityLimits.Civilizations
            && round.Civilization is >= 0 and < EntityLimits.Civilizations
            && (round.Fallback || round.Civilization == front.Observer.Value), "invalid human round state");
        HumanMovementPhase.ValidateInput(round.Human);
        var commands = new Dictionary<CommandId, CommandUpdate>();
        foreach (var command in owner.PlayerCommands)
        {
            command.Descriptor.Validate();
            Require(command.Request.Name == command.Descriptor.Name
                && CommandDescriptor.ValidateValues(command.Descriptor.Arguments, command.Request.Arguments) is null
                && command.Update.Status.Terminal() && command.Update.Interaction is null
                && command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
                && command.Actor.Controller is { Value: > 0 } controller && controller.Value < counters.Controller
                && command.Actor.Source is null && command.Actor.Access == AccessClass.Player, "invalid terminal player command");
            Update(command.Update);
            Require(commands.TryAdd(command.Update.Correlation.Command, command.Update), "duplicate player command");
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
            { Require(commands.TryAdd(command.Update.Correlation.Command, command.Update), "overlapping command identity"); }
        }
        else
        { Require(saved.Authorizations.Count == 0, "authority without commands"); }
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
        { Require(notice.Key == front.Observer, "foreign notice history"); _ = PlayerNoticeHistory.Restore(notice.Value); }
        Unique(owner.CityReports.Select(p => p.Key));
        Unique(owner.AdvisorReports.Select(p => p.Key));
        foreach (var report in owner.CityReports)
        { Require(report.Key == report.Value.City.City && report.Value.City.Owner == front.Observer, "invalid city report owner"); Observation(report.Value.Observation); }
        foreach (var report in owner.AdvisorReports)
        { Require(report.Key.Item1 == front.Observer && report.Key.Item2 == report.Value.Report.Kind && report.Value.Report.Heading.Actor == front.Observer, "invalid advisor report owner"); Observation(report.Value.Observation); }
        Require(saved.Events.CivilizationNames.Count == EntityLimits.Civilizations
            && saved.Events.Events.Distinct(StringComparer.Ordinal).Count() == saved.Events.Events.Count, "invalid event binding identities");
        Unique(saved.Files.Events.Select(e => e.Identity));
        Require(saved.Files.Events.All(e => e.Identity > 0 && e.Retained.Count == 40), "invalid imported event state");
        if (saved.Files.Records is { } records)
        {
            Require(records.Civilizations.Count == EntityLimits.Civilizations, "invalid opaque civilizations");
            Unique(records.Units.Select(p => p.Key));
            Unique(records.Cities.Select(p => p.Key));
            Require(records.Units.All(p => p.Key.Occupied) && records.Cities.All(p => p.Key.Occupied), "invalid opaque entity token");
            if (records.Map is { } map)
            { Regions(map.Regions); Regions(map.RetainedRegions); }
        }
        Regions(saved.Files.RetainedRegions);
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
                    && interaction.Observer == front.Observer && interaction.Spec.Recipient == front.Participant, "invalid private delivery");
            }
        }
    }
    private static void Unique<T>(IEnumerable<T> keys)
    { var seen = new HashSet<T>(); foreach (var key in keys) { Require(seen.Add(key), "duplicate metadata key"); } }
    private static void Regions(OwnedList<StoredRegionSummary>? regions)
    { Require(regions is null || regions.Count == MapLimits.Regions, "invalid opaque regions"); }
}
