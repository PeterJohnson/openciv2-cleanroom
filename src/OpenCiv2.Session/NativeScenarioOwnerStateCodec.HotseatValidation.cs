using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    internal static void ValidateHotseat(NativeHotseatOwnerState saved)
    {
        var bundle = saved.Gameplay.Load();
        if (saved.NativeScenario is { } native)
        {
            var pack = saved.ReadScenarioContent()!.Load();
            Require(pack.Gameplay.Bundle == bundle && pack.Scenarios.Any(s => s.Id == native.Id && (s.World is not null || s.RuleSource == ScenarioRuleSource.Package))
                && saved.Owner.FrontendSubmissionCursor.HasValue, "invalid native hotseat scenario selection");
            NativeEventSnapshotCodec.ValidateBindings(native.Events.Events, native.Events.EditedSounds);
            Require(native.Events.CivilizationNames.Count == EntityLimits.Civilizations
                && native.Events.Events.Distinct(StringComparer.Ordinal).Count() == native.Events.Events.Count, "invalid native hotseat event identities");
            var catalog = NativeEventContent.Load(pack, native.Events.Rules, native.Events.CivilizationNames);
            Require(native.Events.Owner == catalog.Source.Owner && native.Events.Source == catalog.Source.Receipt
                && (native.Events.EditedSounds is not null || native.Events.Events.SequenceEqual(catalog.Events.Select(e => e.Id))), "native hotseat event source mismatch");
        }
        Rules(saved.InitialRules);
        Rules(saved.LiveRules);
        var owner = saved.Owner;
        var front = owner.Frontend;
        var counters = owner.Counters;
        Require(front.Runtime.Value != 0 && front.Session.Value > 0 && front.Session.Value < counters.Session
            && front.Participant.Value > 0 && front.Participant.Value < counters.Participant
            && front.Controller.Value > 0 && front.Controller.Value < counters.Controller
            && front.Observer.Value < EntityLimits.Civilizations && front.Kind == ControllerKind.Frontend
            && front.Access == AccessClass.Player && counters.Command > 0 && counters.Interaction > 0,
            "invalid hotseat frontend identity or counters");
        Require(owner.Participants.Count is >= 1 and <= EntityLimits.Civilizations, "invalid hotseat roster size");
        Unique(owner.Participants.Select(p => p.Id));
        Unique(owner.Participants.Select(p => p.Civilization));
        var seats = owner.Participants.ToDictionary(p => p.Id);
        var civilizations = owner.Participants.Select(p => p.Civilization).ToHashSet();
        Require(owner.Participants.All(p => p.Id.Value > 0 && p.Id.Value < counters.Participant
            && p.Civilization.Value < EntityLimits.Civilizations && p.Connection is null)
            && seats.TryGetValue(front.Participant, out var current) && current.Civilization == front.Observer,
            "invalid hotseat participant identity");
        Require((saved.Input is null) != (saved.Round is null) && !string.IsNullOrWhiteSpace(saved.Call),
            "missing or competing hotseat owner boundaries");
        var scenario = ValidateHotseatAuthority(saved);
        if (saved.Input is { } input)
        {
            HotseatRoundHost.ValidateInput(input.Round);
            var normal = saved.NativeScenario?.Authority?.NormalSeat ?? front.Participant;
            Require(seats.ContainsKey(normal), "missing hotseat return seat");
            var round = input.Round;
            Require(!round.Fallback && round.Failure.Length == 0 && round.Civilization == seats[normal].Civilization.Value
                && round.Human.Observer == round.Civilization && input.AdmittedCivilization == round.Civilization
                && round.NextCivilization == round.Civilization + 1, "invalid hotseat input boundary");
        }
        var commands = new Dictionary<CommandId, CommandUpdate>();
        if (scenario is not null)
        {
            foreach (var command in scenario.Commands)
            { Require(commands.TryAdd(command.Update.Correlation.Command, command.Update), "duplicate hotseat scenario command"); }
            Require(owner.Dialog is null && owner.Council is null && owner.Foreign is null && owner.RateEdit is null && saved.Round is null || scenario.Ready.Count == 0 && scenario.Commands.All(c => c.Update.Status.Terminal()),
                "competing hotseat player/scenario continuations");
        }
        var authorizations = scenario?.Authorizations ?? OwnedList<ScenarioAuthorization>.Empty;
        var playerCommands = new Dictionary<CommandId, TerminalPlayerCommand>();
        foreach (var command in owner.PlayerCommands)
        {
            command.Descriptor.Validate();
            Require(command.Request.Name == command.Descriptor.Name
                && CommandDescriptor.ValidateValues(command.Descriptor.Arguments, command.Request.Arguments) is null
                && seats.TryGetValue(command.Actor.Participant, out var seat) && seat.Civilization == command.Actor.Civilization
                && command.Actor.Controller is { Value: > 0 } controller && controller.Value < counters.Controller
                && command.Actor.Source is null && Enum.IsDefined(command.Actor.Access), "invalid hotseat player command");
            Require(command.Actor.Controller != front.Controller
                || command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
                    && command.Actor.Access == front.Access, "hotseat frontend command scope mismatch");
            var automation = owner.Automations.FirstOrDefault(a => a.Identity.Controller == command.Actor.Controller)?.Identity;
            Require(automation is null || command.Actor.Participant == automation.Participant
                && command.Actor.Civilization == automation.Observer && command.Actor.Access == automation.Access,
                "hotseat automation command scope mismatch");
            Terminal(command.Update);
            playerCommands.Add(command.Update.Correlation.Command, command);
        }
        var hosts = new HashSet<CommandId>();
        foreach (var command in owner.HostCommands)
        {
            Require(SessionRuntime.IsHotseatDescriptor(command.Descriptor) && command.Request.Name == command.Descriptor.Name
                && command.Request.Arguments.Count == 0 && seats.ContainsKey(command.NoticeRecipient), "invalid hotseat host command");
            Terminal(command.Update);
            hosts.Add(command.Update.Correlation.Command);
        }
        if (saved.Round is { } pending)
        {
            var command = pending.Command;
            HotseatSession.ValidateEvent(command.Session);
            Require(owner.Dialog is null && owner.Council is null && owner.Foreign is null && owner.RateEdit is null && owner.FrontendSubmissionCursor.HasValue
                && SessionRuntime.IsHotseatRoundDescriptor(command.Descriptor)
                && command.Request.Name == command.Descriptor.Name && command.Request.Arguments.Count == 0
                && seats.ContainsKey(command.NoticeRecipient) && command.Update.Code.Length == 0 && command.Update.Result.Count == 0
                && (command.Session.Round.Notices is not null || command.Session.Round.Entry!.Call == saved.Call + "/play/round/" + command.Session.Round.CompletedRounds),
                "invalid pending hotseat round command");
            Require((pending.NormalSeat is { } normal ? seats.ContainsKey(normal) : pending.TemporaryAccess)
                && (pending.TemporaryAccess || pending.NormalSeat == front.Participant)
                && (!pending.TemporaryAccess || owner.Automations.Count == 0)
                && (command.Session.AdmittedCivilization is not { } admitted
                    || pending.NormalSeat is { } admittedSeat && seats[admittedSeat].Civilization.Value == admitted),
                "invalid hotseat event access");
            if (command.Session.Round.Notices is { } notice)
            {
                Require(!pending.TemporaryAccess && command.Session.AdmittedCivilization == command.Session.Round.Civilization,
                    "turn notices require the normal admitted seat");
                ValidateNoticeDecision(notice.Operation, command.Session.Round.Civilization, command.Session.Round.CompletedRounds,
                    saved.Call, command.Update, command.Input, HotseatPlayerState(owner), authorizations);
            }
            else
            { ValidateRoundDecision(command.Session.Round.Entry!.Trigger!, command.Update, command.Input, HotseatPlayerState(owner), authorizations); }
            if (command.Input?.Source is { } source)
            {
                Require(source.Access == AccessClass.Player
                    && (source.Controller == front.Controller || owner.Automations.Any(a => a.Identity.Controller == source.Controller)),
                    "accepted hotseat round reply has no retained player binding");
            }
            Update(command.Update);
            Require(commands.TryAdd(command.Update.Correlation.Command, command.Update), "duplicate pending hotseat round");
        }
        if (owner.Council is { } council)
        {
            Require(saved.Input is not null && saved.Round is null && owner.Dialog is null && owner.RateEdit is null && owner.Foreign is null,
                "competing hotseat council report boundary");
            Require(saved.NativeScenario?.Authority?.TemporaryAccess != true, "council report requires the normal seat");
            ValidateCouncilOwner(HotseatPlayerState(owner), council, authorizations);
            var command = council;
            Update(command.Update);
            Require(commands.TryAdd(command.Update.Correlation.Command, command.Update), "duplicate hotseat council command");
            playerCommands.Add(command.Update.Correlation.Command, new(command.Actor, command.Request, command.Descriptor, command.Update));
        }
        if (owner.Foreign is { } foreign)
        {
            Require(saved.Input is not null && saved.Round is null && owner.Dialog is null && owner.RateEdit is null,
                "competing hotseat foreign report boundary");
            Require(saved.NativeScenario?.Authority?.TemporaryAccess != true, "foreign report requires the normal seat");
            ValidateForeignOwner(HotseatPlayerState(owner), foreign, authorizations);
            var command = foreign;
            Update(command.Update);
            Require(commands.TryAdd(command.Update.Correlation.Command, command.Update), "duplicate hotseat foreign command");
            playerCommands.Add(command.Update.Correlation.Command, new(command.Actor, command.Request, command.Descriptor, command.Update));
        }
        if (owner.RateEdit is { } rate)
        {
            Require(saved.Input is not null && saved.Round is null && owner.Dialog is null
                && (saved.NativeScenario?.Authority is not { } authority || !authority.TemporaryAccess && authority.NormalSeat == front.Participant),
                "invalid rate edit owner boundary");
            ValidateRateEditOwner(HotseatPlayerState(owner), owner.RateHolds, rate, authorizations);
            Update(rate.Update);
            Require(commands.TryAdd(rate.Update.Correlation.Command, rate.Update), "duplicate hotseat rate command");
            playerCommands.Add(rate.Update.Correlation.Command, new(rate.Actor, rate.Request, rate.Descriptor, rate.Update));
        }
        if (owner.Dialog is { } dialog)
        {
            ValidatePlayerDialog(HotseatPlayerState(owner), true, authorizations, dialog);
            Update(dialog.Update);
            Require(commands.TryAdd(dialog.Update.Correlation.Command, dialog.Update), "duplicate hotseat player dialog");
            playerCommands.Add(dialog.Update.Correlation.Command, new(dialog.Actor, dialog.Request, dialog.Descriptor, dialog.Update));
        }
        if (scenario is not null)
        {
            foreach (var binding in scenario.Bindings)
            {
                Require(!commands.ContainsKey(new(binding.SubmissionCursor)) || scenario.Commands.Any(c =>
                    c.Update.Correlation.Command.Value == binding.SubmissionCursor && c.Controller == binding.Authorization.Identity.Controller),
                    "hotseat scenario cursor references another command owner");
            }
            foreach (var work in scenario.Ready)
            {
                if (work.Input.Source is { } source)
                {
                    Require(saved.NativeScenario!.Authority!.Activated.All(p => p.Value.Controller != source.Controller)
                        && (source.Controller != front.Controller || source.Participant == front.Participant
                            && source.Civilization == front.Observer && source.Access == front.Access)
                        && owner.Automations.All(a => a.Identity.Controller != source.Controller || a.Identity.Participant == source.Participant
                            && a.Identity.Observer == source.Civilization && a.Identity.Access == source.Access),
                        "hotseat scenario reply scope mismatch");
                }
            }
        }
        Require(owner.FrontendSubmissionCursor.HasValue || owner.Automations.Count == 0 && owner.Dialog is null && owner.Council is null && owner.Foreign is null && owner.RateEdit is null && owner.RateHolds == default,
            "hotseat tasks and rate holds require exact cursors");
        if (owner.FrontendSubmissionCursor.HasValue)
        {
            ValidatePlayers(new(HotseatPlayerState(owner), saved.Files, null, null,
                saved.NativeScenario?.Authority?.Commands ?? OwnedList<byte>.Empty,
                authorizations, saved.Call, ExactFrontendCursor: true), commands, Delivery);
        }
        Unique(saved.RetiredRounds);
        Require(saved.RetiredRounds.All(hosts.Contains) && saved.Notices.All(Enum.IsDefined), "invalid hotseat owner bookkeeping");
        foreach (var update in owner.Updates)
        { Delivery(update); }
        Effects(owner.DeliveredEffects);
        foreach (var automation in owner.Automations)
        { Effects(automation.DeliveredEffects); }
        Unique(owner.Notices.Select(p => p.Key));
        foreach (var notice in owner.Notices)
        { Require(civilizations.Contains(notice.Key), "notice outside hotseat roster"); _ = PlayerNoticeHistory.Restore(notice.Value); }
        Unique(owner.CityReports.Select(p => p.Key));
        Unique(owner.AdvisorReports.Select(p => p.Key));
        foreach (var report in owner.CityReports)
        {
            Require(report.Key == report.Value.City.City && report.Value.City.Owner == report.Value.Observation.Observer,
                "invalid hotseat city report owner");
            Observation(report.Value.Observation);
        }
        foreach (var report in owner.AdvisorReports)
        {
            Require(report.Key.Item1 == report.Value.Observation.Observer && report.Key.Item2 == report.Value.Report.Kind
                && report.Value.Report.Heading.Actor == report.Key.Item1, "invalid hotseat advisor report owner");
            Observation(report.Value.Observation);
        }
        ValidateFiles(saved.Files);

        void Effects(OwnedList<KeyValuePair<CommandId, int>> effects)
        {
            Unique(effects.Select(p => p.Key));
            foreach (var cursor in effects)
            {
                Require(playerCommands.TryGetValue(cursor.Key, out var command) && command.Actor.Participant == front.Participant
                    && command.Descriptor.Access == AccessClass.Player && cursor.Value >= 0 && cursor.Value <= command.Update.Committed.Count,
                    "invalid hotseat effect cursor");
            }
        }
        void Delivery(CommandUpdate update)
        {
            Update(update);
            Require(commands.TryGetValue(update.Correlation.Command, out var terminal), "delivery references missing command");
            bool own = playerCommands.TryGetValue(update.Correlation.Command, out var command)
                && command.Actor.Participant == front.Participant && command.Descriptor.Access == AccessClass.Player;
            if (!own)
            { Require(update.Committed.Count == 0 && update.Result.Count == 0 && update.Code.Length == 0, "foreign command delivery"); }
            else
            { Require(update.Committed.All(e => terminal!.Committed.Contains(e)), "uncommitted delivered effect"); }
        }
        void Rules(GameRuleIdentity identity)
        {
            _ = GameRuleIdentityContent.Encode(identity);
            Require(identity.BundleId == bundle.Id && identity.Revision == bundle.Revision && identity.CustomMode == bundle.CustomMode
                && identity.GameplaySha256 == bundle.SemanticSha256 && identity.BehaviorSha256 == bundle.BehaviorSha256
                && (bundle.Hooks.Count != 0) == (identity.HookBindingsSha256 is not null)
                && (bundle.Calculations.Count != 0) == (identity.CalculationBindingsSha256 is not null), "hotseat gameplay identity mismatch");
        }
        void Observation(LiveObservation observation) => Require(observation.Runtime == front.Runtime && observation.Session == front.Session
            && civilizations.Contains(observation.Observer) && observation.Revision <= counters.Revision, "invalid hotseat report observation");
        void Terminal(CommandUpdate update)
        {
            Update(update);
            Require(update.Status.Terminal() && update.Interaction is null, "unfinished hotseat command");
            Require(commands.TryAdd(update.Correlation.Command, update), "duplicate hotseat command");
        }
        void Update(CommandUpdate update)
        {
            Require(update.Correlation.Runtime == front.Runtime && update.Correlation.Session == front.Session
                && update.Correlation.Command.Value > 0 && update.Correlation.Command.Value < counters.Command
                && Enum.IsDefined(update.Status), "invalid hotseat command update");
            ulong previous = 0;
            foreach (var effect in update.Committed)
            { Require(effect.Index > previous, "invalid hotseat effect order"); previous = effect.Index; }
            if (update.Interaction is { } interaction)
            {
                Require(interaction.Id.Value > 0 && interaction.Id.Value < counters.Interaction
                    && interaction.Recipient == front.Participant && interaction.Observer == front.Observer
                    && (interaction.Spec.Recipient is null || interaction.Spec.Recipient == front.Participant), "invalid hotseat private delivery");
            }
        }
    }
}
