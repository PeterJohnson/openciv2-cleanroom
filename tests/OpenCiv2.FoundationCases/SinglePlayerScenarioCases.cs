using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static (byte[] Scenario, string Rules, string Labels, int Observer) DesktopArtworkFixture()
    {
        using var owner = new LoadedOwnerFixture();
        var saved = ClassicFiles.DecodeStoredSave(DesktopScenarioEntry(DesktopConquestGame(owner.Bytes, true)));
        int observer = saved.Globals.SavedCurrentCiv;
        return (ClassicFiles.EncodeStoredSave(saved), string.Concat(ClassicRuleSections()), LabelTable(888), observer);
    }

    /// <summary>Independently authored S01 desktop input on an implementation-generated world.</summary>
    public static byte[] DesktopEmbassyScenario(byte[] input)
    {
        var saved = ClassicFiles.DecodeStoredSave(DesktopScenarioEntry(input));
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Civilizations = new(saved.Civilizations.Select((stored, civ) =>
            {
                if (civ is not (1 or 2))
                { return stored; }
                var live = StateConversion.ToLive(stored);
                live.Treaties[3 - civ].Embassy = true;
                live.Advances = live.Advances.With(1);
                return StateConversion.PreserveOpaque(StateConversion.ToStored(live), stored);
            }))
        });
    }

    public static byte[] DesktopScenarioEntry(byte[] input)
    {
        var saved = ClassicFiles.DecodeStoredSave(LoadDesktopScenario(input));
        static OwnedList<byte> Name(string value)
        {
            var bytes = new byte[24];
            ClassicText.EncodeField(value).CopyTo(bytes, 0);
            return new(bytes);
        }
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Names = new(saved.Names.Select((names, civ) => names with
            {
                Leader = Name("Scenario Leader " + civ),
                Tribe = Name("Scenario People " + civ),
                Adjective = Name("Scenario " + civ)
            })),
            Scenario = StateConversion.ToStored(new OpenCiv2.Core.State.ScenarioParameters
            { Name = "Authored campaign", TechnologyParadigm = 17, StartYear = 100, YearIncrement = 5, MaximumTurns = 30 })
        });
    }

    // S01/F06/F04: authored full-owner scenarios; no original executable observations.
    private static ScenarioSinglePlayerServices ScenarioOwnerServices(LoadedOwnerFixture f,
        Func<OwnedList<ScenarioCivilizationOption>, int>? civilization = null)
    {
        var input = f.Services.Input;
        return new(f.Services with { Input = (runtime, files) => input(runtime, files) with { PresentTitle = () => { } } },
            () => "C:\\saves\\scenario.SAV", interaction => new(interaction.Spec.DefaultChoice ?? interaction.Spec.Choices[0]),
            new(year => year.ToString(CultureInfo.InvariantCulture), (_, _) => false, _ => 0,
                civilization ?? (choices => choices.First(c => c.Civilization != 4).Civilization),
                _ => 2, _ => 1, _ => new(true, "Scenario ruler")));
    }
    private static (CoreLoadStatus? Status, SinglePlayerGame? Game) StartOwnedScenario(LoadedOwnerFixture f,
        ScenarioSinglePlayerServices services, CancellationToken cancellation = default) =>
        SinglePlayerGame.StartScenario(new(960), new(123, 456), PreferenceFiles.Capture(f.Source.Entry.Runtime.Process),
            services, cancellation, "scenario-owner");

    private static void ScenarioOwnerSelectsNewHuman()
    {
        foreach (bool custom in new[] { false, true }) { ScenarioOwnerSelectsNewHuman(custom); }
    }

    private static void ScenarioOwnerSelectsNewHuman(bool custom)
    {
        using var f = new LoadedOwnerFixture(); int removed = f.Scenario();
        if (custom) { f.Services = f.Services with { Bundle = CustomFortressBundle() }; }
        int gold = ClassicFiles.DecodeStoredSave(f.Bytes).Civilizations[4].Gold;
        var previous = SinglePlayerSnapshot.Capture(f.Active.Player);
        int selected = 0, decisions = 0, titles = 0; IPlayerClient? oldClient = null; ClientIdentity? oldIdentity = null;
        var services = ScenarioOwnerServices(f, choices => selected = choices.First(c => c.Civilization != 4).Civilization);
        var input = services.Loading.Input;
        services = services with
        {
            Loading = services.Loading with { Input = (runtime, files) => input(runtime, files) with { PresentTitle = () => ++titles } },
            LoadDecision = interaction =>
            {
                ++decisions; Equal((byte)4, interaction.Observer.Value); Equal(0, titles);
                Equal(gold + 7, f.Candidate!.World.Civilizations[4].Gold);
                Equal(true, f.Candidate.World.Entities.Units.Storage[removed].Token.Occupied);
                oldClient = f.Candidate.Bind(interaction.Recipient, ControllerKind.Scripted);
                oldIdentity = oldClient.Identity;
                return new(interaction.Spec.DefaultChoice ?? interaction.Spec.Choices[0]);
            },
            Setup = services.Setup with
            {
                ShowBriefing = b =>
            {
                Equal(1, titles); Equal(false, b.Authored);
                Equal(true, f.Candidate!.World.Events.Collection.At(0).Values.Actions.Consumed);
                Equal(false, f.Candidate.World.Entities.Units.Storage[removed].Token.Occupied);
                Equal(false, f.Candidate.Active); return 0;
            }
            }
        };
        var result = StartOwnedScenario(f, services); using var game = result.Game!;
        Equal(custom, game.RuleIdentity.CustomMode);
        Equal((CoreLoadStatus?)CoreLoadStatus.Success, result.Status); Equal(true, game.Ready); Equal(false, game.Busy); Equal(0L, game.CompletedRounds);
        Equal(1, decisions); Equal(1, f.Reads); Equal(1, f.Parses); Equal(1, f.Music);
        Equal((byte)selected, game.Player.Identity.Observer.Value); Equal(true, game.Player.Identity.Session != oldIdentity!.Session);
        Throws<AccessException>(() => oldClient!.OwnUnits()); Equal(previous, SinglePlayerSnapshot.Capture(f.Active.Player));
        Equal(CivilizationSet.Only(selected), f.Candidate!.World.Globals.HumanPlayers);
        Equal((byte)4, f.Candidate.World.Multiplayer.Saved.ResumeCiv); Equal(4, f.Candidate.World.Multiplayer.ResumeCiv);
        Equal(1, f.Candidate.World.Multiplayer.ResumeEvent);
        Equal("Scenario ruler", CivilizationText.Leader(f.Candidate.World, f.Candidate.Process.Rules, selected));
        Equal(CoreSaveStatus.Success, game.SaveClassic("selected.SAV", f.Source.Storage));
        var saved = ClassicFiles.DecodeStoredSave(f.Source.Files["selected.SAV"]);
        Equal(selected, (int)saved.Globals.SavedCurrentCiv); Equal(selected, (int)saved.Globals.PlayerCiv);
        Equal(gold + 7, saved.Civilizations[4].Gold); Equal(1, saved.Events!.Count);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(game.RuleIdentity, RoundTripSingleOwner(game.CaptureNativeOwner()).RuleIdentity);
        Equal((byte)selected, game.Player.Identity.Observer.Value);
        f.Bytes = f.Source.Files["selected.SAV"];
        var reload = f.Load(961); using var resumed = reload.Game!;
        Equal(CoreLoadStatus.Success, reload.Status); Equal(CommandStatus.Completed, OwnedCommand(resumed, SinglePlayerSession.Advance).Status);
        Equal((byte)selected, resumed.Player.Identity.Observer.Value); Equal(1, f.Parses);
        Equal(gold + 7, f.Candidate!.World.Civilizations[4].Gold);
    }

    private static void ScenarioOwnerReloadKeepsRandom()
    {
        using var f = new LoadedOwnerFixture(); f.Scenario();
        var expected = new GameplayRandom(123, "scenario-owner"); expected.RecordChoices(1000); List<string> paths = [];
        for (int i = 0; i < 2; ++i)
        {
            int draw = expected.PrimaryCode(new ChoiceKey("F06.scenario-alternative", "scenario-owner/attempt/" + i + "/selection"));
            paths.Add(new[] { "start", "first", "last" }[draw * 3 / 32768]);
            // F06 §9 resets password bytes 0..254 on each complete local load.
            for (int b = 0; b < 255; ++b)
            {
                expected.PrimaryCode(new ChoiceKey("F06.password-reset.byte",
                    "scenario-owner/attempt/" + i + "/read/row/" + b / 32 + "/byte/" + b % 32));
            }
        }
        int files = 0, briefings = 0, decisions = 0;
        GameplayRandom? observed = null;
        var services = ScenarioOwnerServices(f); var input = services.Loading.Input;
        services = services with
        {
            ChooseFile = () => { ++files; return "C:\\saves\\start.SCN"; },
            Loading = services.Loading with
            {
                Input = (runtime, state) =>
            {
                if (observed is null) { observed = runtime.GameplayRandom; observed.RecordChoices(1000); }
                return input(runtime, state) with { Enumerate = (_, _) => new(["first.ALT", "last.ALT"]) };
            }
            },
            LoadDecision = interaction => { ++decisions; return new(interaction.Spec.DefaultChoice ?? interaction.Spec.Choices[0]); },
            Setup = services.Setup with
            {
                ShowBriefing = b =>
            {
                Equal("C:\\saves\\" + paths[briefings] + ".TXT", b.Resource);
                return ++briefings == 1 ? -1 : 0;
            }
            }
        };
        var result = StartOwnedScenario(f, services); using var game = result.Game!;
        Equal((CoreLoadStatus?)CoreLoadStatus.Success, result.Status); Equal(2, files); Equal(2, briefings); Equal(2, decisions);
        Equal(2, f.Reads); Equal(2, f.Parses); Equal(2, f.Music);
        Equal(expected.Capture(), f.Candidate!.GameplayRandom.Capture());
        Equal(new PresentationRandom(456, "scenario-owner").Capture(), f.Candidate.PresentationRandom.Capture());
    }

    private static void ScenarioOwnerFailureIsolation()
    {
        foreach (string fault in new[] { "file-cancel", "briefing-cancel", "input", "load-reply", "setup-cancel", "native-source" })
        {
            using var f = new LoadedOwnerFixture(); f.Scenario(); var previous = SinglePlayerSnapshot.Capture(f.Active.Player);
            int selections = 0; var services = ScenarioOwnerServices(f);
            services = services with { ChooseFile = () => fault == "file-cancel" || ++selections > 1 ? null : "C:\\saves\\scenario.SAV" };
            if (fault == "briefing-cancel") services = services with { Setup = services.Setup with { ShowBriefing = _ => -1 } };
            if (fault == "input") f.Bytes = f.Bytes[..12];
            if (fault == "load-reply") services = services with { LoadDecision = _ => new(int.MinValue) };
            if (fault == "setup-cancel") services = services with { Setup = services.Setup with { ChooseGender = _ => throw new OperationCanceledException() } };
            if (fault == "native-source")
            {
                var input = services.Loading.Input;
                services = services with
                {
                    Loading = services.Loading with
                    {
                        Input = (runtime, files) => input(runtime, files) with
                        { NativeEvents = new(NativeEventPack(new()), _ => { }, _ => { }) }
                    }
                };
                Throws<NotSupportedException>(() => StartOwnedScenario(f, services));
                f.Services = services.Loading; Throws<NotSupportedException>(() => f.Load());
            }
            else if (fault == "load-reply") Throws<InvalidOperationException>(() => StartOwnedScenario(f, services));
            else if (fault == "setup-cancel") Throws<OperationCanceledException>(() => StartOwnedScenario(f, services));
            else
            {
                var result = StartOwnedScenario(f, services); Equal(null, result.Game);
                Equal(fault == "input" ? (CoreLoadStatus?)CoreLoadStatus.Data : null, result.Status);
            }
            Equal(previous, SinglePlayerSnapshot.Capture(f.Active.Player));
            Equal(fault is "file-cancel" or "native-source" ? 0 : 1, f.Reads);
        }
    }

    private static void ScenarioOwnerLoadedObserverZero()
    {
        using var f = new LoadedOwnerFixture(); f.Scenario(); var saved = ClassicFiles.DecodeStoredSave(f.Bytes);
        f.Bytes = ClassicFiles.EncodeStoredSave(saved with
        { Globals = saved.Globals with { PlayerCiv = 0, SavedCurrentCiv = 0, TurnCiv = 0, HumanPlayers = 0 } });
        int observer = -1; var services = ScenarioOwnerServices(f, _ => 4);
        services = services with { LoadDecision = interaction => { observer = interaction.Observer.Value; return new(interaction.Spec.DefaultChoice ?? interaction.Spec.Choices[0]); } };
        var result = StartOwnedScenario(f, services); using var game = result.Game!;
        Equal((CoreLoadStatus?)CoreLoadStatus.Success, result.Status); Equal(0, observer); Equal((byte)4, game.Player.Identity.Observer.Value);
        Equal((byte)0, f.Candidate!.World.Multiplayer.Saved.ResumeCiv); Equal(0, f.Candidate.World.Multiplayer.ResumeCiv);
    }
}
