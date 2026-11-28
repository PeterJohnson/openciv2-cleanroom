using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class HotseatScenarioFixture : IDisposable
    {
        public HotseatLoadFixture Load { get; } = new();
        public HotseatOptionsFixture Timer { get; } = new();
        public EntryPreferences Preferences { get; } = new();
        public ScenarioHotseatServices Services;
        public ClassicFileState? Files;
        public int Removed, Accesses, Decisions, Titles, Clears;
        public bool Suppressed;
        public List<int> Selected = [];
        public SessionRuntime Runtime => Load.Runtime;
        public HotseatScenarioFixture(bool custom = false, bool protect = true)
        {
            Removed = Load.Scenario(protect);
            var common = Load.Services.Common;
            if (custom) { common = common with { Bundle = CustomFortressBundle() }; }
            var load = common.Input; var present = common.Present;
            common = common with
            {
                Preferences = Preferences,
                Input = (runtime, files) =>
                { Files = files; return load(runtime, files) with { PresentTitle = () => ++Titles }; },
                Present = (runtime, current, recipient, gameplay) => present(runtime, current, recipient, gameplay) with
                {
                    Gameplay = new(current, () => runtime.World.Multiplayer.LocalHuman, _ => 197, _ => { }, () => Suppressed = true)
                }
            };
            Services = new(new(common, Load.Services.Handoff), () => "C:\\saves\\scenario.HOT",
                access => { ++Accesses; return new(true, "Secret"); },
                interaction => { ++Decisions; return new(interaction.Spec.DefaultChoice ?? interaction.Spec.Choices[0]); },
                new(new(year => year.ToString(CultureInfo.InvariantCulture), (_, _) => false, _ => 0),
                    _ => 2, (_, _) => new(0, new(DoubleMovement: true)), Timer, () => false),
                new((player, choices, _) =>
                { int chosen = choices[player].Civilization; Selected.Add(chosen); return chosen; },
                    (player, _) => new(true, "Scenario human " + player), (_, _) => 0),
                (_, _) => 0, () => { ++Clears; Suppressed = false; }, () => Suppressed);
        }
        public (CoreLoadStatus? Status, HotseatGame? Game) Start(CancellationToken cancellation = default)
        {
            var result = HotseatGame.StartScenario(new(990), new(123, 456),
                PreferenceFiles.Capture(Load.Input.Source.Entry.Runtime.Process), Services, cancellation, "scenario-hotseat");
            Load.Game = result.Game;
            return result;
        }
        public void Dispose() { Load.Dispose(); Timer.Dispose(); }
    }

    // S01 §§3,5,7; N04 scenario caller; actual F06 effects and N01 session startup.
    private static void HotseatScenarioSelection()
        => HotseatScenarioSelection(false);
    private static void HotseatScenarioSelection(bool custom)
    {
        using var f = new HotseatScenarioFixture(custom);
        var original = SinglePlayerSnapshot.Capture(f.Load.Original.Game!.Player!);
        var saved = ClassicFiles.DecodeStoredSave(f.Load.Input.Bytes);
        int gold = saved.Civilizations[2].Gold;
        f.Load.Input.Bytes = ClassicFiles.EncodeStoredSave(saved with { Multiplayer = saved.Multiplayer! with { DoubleMovement = 1 } });
        var entry = f.Load.Input.Events![0];
        f.Load.Input.Events = new([entry with { Values = entry.Values with { Actions = entry.Values.Actions with { SuppressWonderMovies = true } } }]);
        IPlayerClient? old = null; SessionId? oldSession = null;
        f.Services = f.Services with
        {
            LoadAccess = access =>
            {
                ++f.Accesses; Equal(2, access.Civilization.Value); Equal(true, access.PasswordRequired);
                Equal(f.Accesses > 1, access.IncorrectPassword); Equal(0, f.Titles);
                return new(true, f.Accesses == 1 ? "secret" : "Secret");
            },
            LoadDecision = interaction =>
            {
                ++f.Decisions; Equal("Private loaded message", interaction.Spec.Prompt); Equal((byte)2, interaction.Observer.Value);
                Equal(gold + 7, f.Runtime.World.Civilizations[2].Gold);
                Equal(true, f.Runtime.World.Entities.Units.Storage[f.Removed].Token.Occupied);
                Equal(false, f.Runtime.Process.Rules.DoubleMovementApplied); Equal(0, f.Preferences.Snapshots.Count);
                old = f.Runtime.Bind(interaction.Recipient, ControllerKind.Scripted); oldSession = old.Identity.Session;
                Equal(CommandStatus.Rejected, old.Submit(new(LocalGameplaySession.EndTurn, new([]))).Status);
                return new(0);
            },
            Preparation = f.Services.Preparation with
            {
                Briefing = f.Services.Preparation.Briefing with
                {
                    ShowBriefing = _ =>
                {
                    Equal(false, f.Runtime.Active); Equal(1, f.Titles); Equal(true, f.Suppressed);
                    Equal(false, f.Runtime.World.Entities.Units.Storage[f.Removed].Token.Occupied);
                    Equal(false, f.Runtime.Process.Rules.DoubleMovementApplied); Equal(0, f.Preferences.Snapshots.Count);
                    Throws<AccessException>(() => old!.OwnUnits()); return 0;
                }
                }
            }
        };
        var result = f.Start(); var game = result.Game!;
        Equal((CoreLoadStatus?)CoreLoadStatus.Success, result.Status); Equal(true, game.Ready); Equal(null, game.Player);
        Equal(0L, game.CompletedRounds); Equal(0, f.Load.Starts); Equal(2, f.Accesses); Equal(1, f.Decisions);
        Equal(1, f.Clears); Equal(1, f.Preferences.Snapshots.Count); Equal(true, f.Runtime.Process.Rules.DoubleMovementApplied);
        Equal(false, f.Runtime.World.Globals.GameOptions.WonderMovies);
        Equal(f.Selected[0], f.Runtime.World.Multiplayer.LocalHuman); Equal((sbyte)f.Selected[1], f.Runtime.World.Globals.PlayerCiv);
        Equal(CivilizationSet.Only(f.Selected[0]).With(f.Selected[1]), f.Runtime.World.Globals.HumanPlayers);
        Equal(1, f.Runtime.World.Multiplayer.ResumeEvent);
        Equal(GameRuleIdentityContent.Create(f.Services.Loading.Common.Bundle, f.Runtime.Process.Rules.Definitions), game.RuleIdentity);
        Equal(custom ? AdvanceIds.Radio : AdvanceIds.Construction, f.Runtime.Process.Rules.Definitions.Behaviors.Requirements[0].Reference);
        PumpHotseatOwner(game, () => game.CanSave);
        Equal((byte)f.Selected[0], game.Player!.Identity.Observer.Value); Equal(true, game.Player.Identity.Session != oldSession);
        Equal(CoreSaveStatus.Success, game.SaveClassic("scenario.HOT", f.Load.Input.Source.Storage));
        var exported = ClassicFiles.DecodeStoredSave(f.Load.Input.Source.Files["scenario.HOT"]);
        Equal((short)GameMode.Hotseat, exported.Globals.Multiplayer); Equal(gold + 7, exported.Civilizations[2].Gold);
        Equal(true, StateConversion.DecodeEventActions(exported.Events![0].Record.Actions).Consumed);
        Equal(original, SinglePlayerSnapshot.Capture(f.Load.Original.Game.Player!));
    }

    // M5 rules/S01/N04: the selected behavior survives F06 setup, load events,
    // both save profiles and subsequent seats; Classic events retain their one-shot state.
    private static void HotseatScenarioCustomRules()
    {
        HotseatScenarioSelection(true);
        using var source = new HotseatScenarioFixture(custom: true, protect: false);
        var game = source.Start().Game!; PumpHotseatOwner(game, () => game.CanSave);
        var bundle = source.Services.Loading.Common.Bundle;
        Equal(true, source.Runtime.World.Events.Collection.At(0).Values.Actions.Consumed);
        var saved = RoundTripHotseatOwner(game.CaptureNativeOwner());
        using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(saved);
        Equal(null, restored.Player); Equal(0, target.Input.Parses); Equal(0, target.Input.Music);
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
        Equal(game.RuleIdentity, restored.RuleIdentity); SameHotseatOwners(source.Runtime, target.Runtime);
        foreach (var owner in new[] { game, restored })
        {
            int first = owner.Player!.Identity.Observer.Value;
            _ = owner.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value != first);
            _ = owner.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value == first);
        }
        SameHotseatOwners(source.Runtime, target.Runtime);
        var auto = source.Load.Input.Source.Files.First(p => p.Key.EndsWith("_Auto.oc2save", StringComparison.Ordinal));
        var capsule = RuleContinuationCodec.Decode(auto.Value);
        Equal(bundle, capsule.Bundle); Equal(game.RuleIdentity, capsule.Identity);
        var classic = ClassicFiles.DecodeStoredSave(capsule.ClassicSave.ToArray());
        Equal(true, StateConversion.DecodeEventActions(classic.Events![0].Record.Actions).Consumed);
        int gold = classic.Civilizations[2].Gold;
        using var load = new LoadedOwnerFixture();
        using var loaded = LoadHotseatRuleCandidate(load, auto.Value);
        PumpHotseatOwner(loaded, () => loaded.CanSave);
        Equal(0, load.Reads); Equal(0, load.Parses); Equal(gold, load.Candidate!.World.Civilizations[2].Gold);
        Equal(game.RuleIdentity, loaded.RuleIdentity);
        Equal(AdvanceIds.Radio, load.Candidate.Process.Rules.Definitions.Behaviors.Requirements[0].Reference);
        Equal(true, load.Candidate.World.Events.Collection.At(0).Values.Actions.Consumed);
    }

    private static void HotseatScenarioRuleAdmission()
    {
        foreach (string fault in new[] { "reference", "archive", "variables", "cancel" })
        {
            using var source = new HotseatScenarioFixture(custom: true);
            var before = SinglePlayerSnapshot.Capture(source.Load.Original.Game!.Player!);
            var common = source.Services.Loading.Common;
            var bundle = fault switch
            {
                "reference" => CustomFortressBundle("authored.missing"),
                "archive" => common.Bundle with { Archive = null },
                "variables" => ScenarioVariableBundle(),
                _ => common.Bundle
            };
            source.Services = source.Services with { Loading = source.Services.Loading with { Common = common with { Bundle = bundle } } };
            if (fault == "reference") { ContentError("unresolved-reference", () => source.Start()); }
            if (fault == "archive") { Throws<InvalidDataException>(() => source.Start()); }
            if (fault == "variables") { Throws<NotSupportedException>(() => source.Start()); }
            if (fault == "cancel")
            {
                source.Services = source.Services with { LoadDecision = _ => throw new OperationCanceledException() };
                Throws<OperationCanceledException>(() => source.Start());
                Equal(false, source.Runtime.Active);
            }
            else { Equal(0, source.Decisions); Equal(0, source.Titles); }
            Equal(0, source.Preferences.Snapshots.Count);
            Equal(before, SinglePlayerSnapshot.Capture(source.Load.Original.Game.Player!));
        }
    }

    private static void HotseatScenarioRetries()
    {
        using var f = new HotseatScenarioFixture();
        int files = 0, briefings = 0, counts = 0, selections = 0;
        var input = f.Services.Loading.Common.Input;
        GameplayRandom? random = null;
        f.Services = f.Services with
        {
            ChooseFile = () =>
            {
                if (files > 1) { Equal("C:\\home", f.Files!.ScenarioDirectory); }
                ++files; return "C:\\saves\\start.SCN";
            },
            Loading = f.Services.Loading with
            {
                Common = f.Services.Loading.Common with
                {
                    Input = (runtime, state) =>
                {
                    random ??= runtime.GameplayRandom;
                    Equal(random, runtime.GameplayRandom);
                    return input(runtime, state) with { Enumerate = (_, _) => new(["first.ALT", "last.ALT"]) };
                }
                }
            },
            Preparation = f.Services.Preparation with
            { Briefing = f.Services.Preparation.Briefing with { ShowBriefing = _ => ++briefings == 1 ? -1 : 0 } },
            ChoosePlayerCount = (_, _) => ++counts == 1 ? -1 : 0,
            Humans = f.Services.Humans with
            {
                ChooseCivilization = (player, choices, _) =>
            {
                if (++selections == 1) { return -1; }
                return choices[player].Civilization;
            }
            }
        };
        var expected = new GameplayRandom(123, "scenario-hotseat");
        for (int attempt = 0; attempt < 4; ++attempt)
        {
            _ = expected.PrimaryCode(new ChoiceKey("F06.scenario-alternative", "scenario-hotseat/attempt/" + attempt + "/selection"));
            // Current HOT input imports its password block; unlike an ordinary
            // SAV it does not consume F06's 255 password-reset draws.
        }
        Equal((CoreLoadStatus?)CoreLoadStatus.Success, f.Start().Status);
        Equal(4, files); Equal(4, briefings); Equal(3, counts); Equal(3, selections);
        Equal(3, f.Clears); Equal(4, f.Decisions); Equal(4, f.Titles); Equal(1, f.Preferences.Snapshots.Count);
        Equal(expected.Capture(), f.Runtime.GameplayRandom.Capture());
        Equal(new PresentationRandom(456, "scenario-hotseat").Capture(), f.Runtime.PresentationRandom.Capture());
    }

    private static void HotseatScenarioFailures()
    {
        foreach (string fault in new[] { "file", "input", "access", "reply", "music", "setup", "cancel-token" })
        {
            using var f = new HotseatScenarioFixture(); var original = SinglePlayerSnapshot.Capture(f.Load.Original.Game!.Player!);
            IPlayerClient? old = null; using var cancellation = new CancellationTokenSource();
            if (fault == "file") f.Services = f.Services with { ChooseFile = () => null };
            if (fault == "input") f.Load.Input.Bytes = [1, 2, 3];
            if (fault == "access") f.Services = f.Services with { LoadAccess = _ => new(false) };
            if (fault == "music") f.Load.Input.FailMusic = true;
            if (fault == "reply") f.Services = f.Services with { LoadDecision = _ => new(int.MinValue) };
            if (fault == "setup") f.Services = f.Services with
            { Humans = f.Services.Humans with { ChooseLeader = (_, _) => throw new OperationCanceledException() } };
            if (fault == "cancel-token") f.Services = f.Services with
            {
                LoadDecision = interaction =>
            {
                old = f.Runtime.Bind(interaction.Recipient, ControllerKind.Scripted); cancellation.Cancel(); return new(0);
            }
            };
            if (fault is "reply" or "music") Throws<InvalidOperationException>(() => f.Start());
            else if (fault is "setup" or "cancel-token") Throws<OperationCanceledException>(() => f.Start(cancellation.Token));
            else
            {
                var result = f.Start(); Equal(null, result.Game);
                Equal(fault == "input" ? (CoreLoadStatus?)CoreLoadStatus.Input : null, result.Status);
                if (f.Files is not null) Equal("C:\\home", f.Files.ScenarioDirectory);
            }
            if (f.Load.Input.Candidate is not null) Equal(false, f.Load.Input.Candidate.Active);
            if (old is not null) Throws<AccessException>(() => old.OwnUnits());
            Equal(0, f.Preferences.Snapshots.Count); Equal(original, SinglePlayerSnapshot.Capture(f.Load.Original.Game.Player!));
        }
    }

    private static void HotseatScenarioInitialObserver()
    {
        using var f = new HotseatScenarioFixture();
        var saved = ClassicFiles.DecodeStoredSave(f.Load.Input.Bytes);
        f.Load.Input.Bytes = ClassicFiles.EncodeStoredSave(saved with
        {
            Globals = saved.Globals with { PlayerCiv = 0, SavedCurrentCiv = 0, TurnCiv = 0, HumanPlayers = 0 },
            Leaders = new([]),
            Multiplayer = saved.Multiplayer! with { ResumeCiv = 0 }
        });
        int observer = -1;
        f.Services = f.Services with
        {
            LoadAccess = access => { observer = access.Civilization.Value; return new(true); },
            LoadDecision = interaction =>
            { Equal((byte)0, interaction.Observer.Value); Equal(0, f.Runtime.World.Globals.HumanPlayers.Count); return new(0); }
        };
        Equal((CoreLoadStatus?)CoreLoadStatus.Success, f.Start().Status);
        Equal(0, observer); Equal(2, f.Runtime.World.Globals.HumanPlayers.Count);
        Equal(false, f.Runtime.World.Globals.HumanPlayers.Contains(0));
        PumpHotseatOwner(f.Load.Game!, () => f.Load.Game!.CanSave);
        Equal((byte)f.Selected[0], f.Load.Game!.Player!.Identity.Observer.Value);
    }
}
