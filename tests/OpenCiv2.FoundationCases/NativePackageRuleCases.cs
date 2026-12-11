using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static NativeScenarioSelection NativePackageStartup(bool hotseat, bool packageRules = true)
    {
        void Configure(PackInput pack)
        {
            var rules = new RulesInput(); rules.Rules["units"]![0]!["name"] = "Package settlers";
            PackageRules(pack, rules);
            if (!packageRules) pack.Manifest["scenarios"]![0]!.AsObject().Remove("ruleSource");
            var text = NativeEspionageDocument();
            // Desktop scenario setup can enter the first turn with tutorials enabled.
            foreach (var message in NativeTutorialDocument()["messages"]!.AsArray()
                .Where(message => message!["id"]!.GetValue<string>().StartsWith("tutorial.", StringComparison.Ordinal)))
            { text["messages"]!.AsArray().Add(message!.DeepClone()); }
            text["messages"]!.AsArray().Add(JsonNode.Parse("""
                {"id":"scenario.loaded","parameters":{"name":"text"},"body":[{"text":"Independent native campaign "},{"parameter":"name"}],
                 "choices":[{"id":"continue","label":[{"text":"Begin campaign"}]}]}
                """));
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("text.en.json", text.ToJsonString());
            pack.Manifest["files"]!["documents"]!["en"] = pack.Source("documents.en.json",
                """{"format":"openciv2-documents/1","locale":"en","briefings":[],"credits":[]}""");
            var events = JsonNode.Parse(pack.Files["events.json"])!;
            foreach (var row in events["events"]!.AsArray()) row!["actions"]!.AsObject().Remove("playSound");
            pack.Manifest["files"]!["events"] = pack.Source("events.json", events.ToJsonString());
            pack.Manifest["resources"] = new JsonArray();
        }
        if (hotseat)
        {
            using var fixture = new HotseatScenarioFixture(protect: false);
            return NativeHotseatSelection(fixture, [], singlePlayer: true, configure: Configure);
        }
        using var single = new LoadedOwnerFixture();
        return NativeOwnerSelection(single, [], configure: Configure);
    }

    private static void PackageRules(PackInput pack, RulesInput rules)
    {
        pack.Manifest["scenarios"]![0]!["ruleSource"] = "package";
        pack.Manifest["files"]!["rules"] = pack.Source("selected-rules.json", rules.Rules.ToJsonString());
        pack.Manifest["compatibility"] = pack.Source("selected-compatibility.json", rules.Compatibility.ToJsonString());
        NativeCityFixtureContent(pack, Installed(rules.Load().Input).Definitions.Snapshot());
    }

    private static LoadedSinglePlayerServices RejectHostRules(LoadedSinglePlayerServices services)
    {
        var original = services.Input;
        return services with
        {
            Input = (runtime, files) =>
            {
                var input = original(runtime, files);
                return input with { Input = input.Input with { LoadContent = () => throw new InvalidOperationException("Host rules were consulted") } };
            }
        };
    }

    private static void NativePackageRuleSelection()
    {
        var root = new PackInput();
        root.Manifest["scenarios"] = JsonNode.Parse("""[{"id":"scenario.test","world":null,"ruleSource":"package"}]""");
        var leaf = new PackInput("authored.child", false); leaf.Parent(root);
        var archive = ContentArchive.Capture(leaf.Mount(), [root.Mount()]);
        Equal(ScenarioRuleSource.Package, archive.Load().Scenarios[0].RuleSource);
        leaf.Manifest["scenarios"] = JsonNode.Parse("""[{"id":"scenario.test","world":null,"ruleSource":"host"}]""");
        Equal(ScenarioRuleSource.Host, ContentPacks.Resolve(leaf.Mount(), [root.Mount()]).Scenarios[0].RuleSource);
        leaf.Manifest["scenarios"]![0]!.AsObject().Remove("ruleSource");
        Equal(ScenarioRuleSource.Host, ContentPacks.Resolve(leaf.Mount(), [root.Mount()]).Scenarios[0].RuleSource);
        foreach (JsonNode? invalid in new JsonNode?[] { JsonValue.Create("automatic"), JsonValue.Create(true), JsonValue.Create(1), null })
        {
            leaf.Manifest["scenarios"]![0]!["ruleSource"] = invalid;
            ContentError("invalid-content", () => ContentPacks.Resolve(leaf.Mount(), [root.Mount()]));
        }
        root.Files.Clear(); leaf.Files.Clear();
        Equal(ScenarioRuleSource.Package, archive.Load().Scenarios[0].RuleSource);
    }

    public static void WithNativePackageRuleOwner(Action<SinglePlayerGame, SessionRuntime> run)
        => WithNativePackageRuleOwner((game, runtime, _) => run(game, runtime));

    private static void WithNativePackageRuleOwner(Action<SinglePlayerGame, SessionRuntime, LoadedOwnerFixture> run)
    {
        using var fixture = new LoadedOwnerFixture();
        var rules = new RulesInput(); rules.Rules["units"]![0]!["name"] = "Package settlers";
        var selection = NativeOwnerSelection(fixture, [], configure: pack => PackageRules(pack, rules));
        fixture.Services = RejectHostRules(fixture.Services);
        using var game = StartNativeOwner(fixture, selection);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal("Package settlers", fixture.Candidate!.Process.Rules.Definitions.Units[0].Identity.Name);
        Equal(0, fixture.Candidate.Process.Rules.Labels.Entries.Count);
        run(game, fixture.Candidate, fixture);
    }

    private static void NativePackageRuleOwner() => WithNativePackageRuleOwner((game, runtime, fixture) =>
    {
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        using var recording = BeginFixtureNativeReplay(game);
        Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, AdvisorRequest(AdvisorKind.Military)).Status);
        WithRestoredNativeOwnerState(saved, (restored, target) =>
        {
            Equal(CommandStatus.Completed, DriveOwnedGame(restored.Game, restored.Game.Player, AdvisorRequest(AdvisorKind.Military)).Status);
            SameNativeReplayWorld(runtime, target);
        });
        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
        recording.Dispose();
        foreach (bool edited in new[] { false, true })
        {
            if (edited) EditContinuationRules(game);
            var definitions = runtime.Process.Rules.Definitions.Snapshot();
            Equal(CoreSaveStatus.Success, game.SaveContinuation("package.oc2save", fixture.Source.Storage));
            var bytes = fixture.Source.Files["package.oc2save"];
            var capsule = ScenarioContinuationCodec.Decode(bytes);
            Equal(ScenarioRuleSource.Package, capsule.Pack.Scenarios.Single().RuleSource);
            Equal(edited, capsule.Definitions is not null);
            using var target = new LoadedOwnerFixture(); target.Services = RejectHostRules(target.Services);
            using var restored = ResumeNativeOwner(target, bytes, []);
            Equal(definitions, target.Candidate!.Process.Rules.Definitions.Snapshot());
            Equal(CommandStatus.Completed, OwnedCommand(restored, SinglePlayerSession.Advance).Status);
            Equal(definitions, target.Candidate.Process.Rules.Definitions.Snapshot());
            Equal(runtime.World.Civilizations[4].Gold, target.Candidate.World.Civilizations[4].Gold);
            Equal(true, target.Candidate.World.Events.Collection.At(0).Values.Actions.Consumed);
        }
    });

    private static void NativePackageRuleFailure()
    {
        using var fixture = new LoadedOwnerFixture();
        var before = SinglePlayerSnapshot.Capture(fixture.Active.Player);
        var selection = NativeOwnerSelection(fixture, [], configure: pack =>
        {
            var rules = new RulesInput(); PackageRules(pack, rules);
            rules.Rules["units"]![0]!["movementPoints"] = "bad";
            pack.Manifest["files"]!["rules"] = pack.Source("selected-rules.json", rules.Rules.ToJsonString());
        });
        fixture.Services = RejectHostRules(fixture.Services);
        int decisions = 0;
        Throws<ContentException>(() => StartNativeOwner(fixture, selection, _ => { ++decisions; return new(0); }));
        Equal(0, decisions); Equal(before, SinglePlayerSnapshot.Capture(fixture.Active.Player));
    }

    private static void NativePackageRuleHotseat()
    {
        using var fixture = new HotseatScenarioFixture(protect: false);
        var selection = NativeHotseatSelection(fixture, [], configure: pack => PackageRules(pack, new RulesInput()));
        fixture.Services = fixture.Services with
        { Loading = fixture.Services.Loading with { Common = RejectHostRules(fixture.Services.Loading.Common) } };
        var started = StartNativeHotseat(fixture, selection); var game = started.Game!;
        Equal((CoreLoadStatus?)CoreLoadStatus.Success, started.Status);
        PumpHotseatOwner(game, () => game.CanSave);
        Equal((byte)12, fixture.Runtime.Process.Rules.Definitions.Units[0].Movement); // Native six points, N04 doubled once.
        var saved = RoundTripHotseatOwner(game.CaptureNativeOwner());
        using (var target = new HotseatNativeRestoreFixture())
        {
            var restored = target.Restore(saved, playWave: _ => { }, playMusic: _ => { });
            Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
            SameHotseatOwners(fixture.Runtime, target.Runtime);
        }
        int first = game.Player!.Identity.Observer.Value;
        game.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value != first);
        game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == first);
        var bytes = fixture.Load.Input.Source.Files.First(p => p.Key.EndsWith("_Auto.oc2save", StringComparison.Ordinal)).Value;
        using var loading = new LoadedOwnerFixture(); loading.Services = RejectHostRules(loading.Services);
        var resumed = HotseatGame.LoadScenarioContinuation(new(1996), new(123, 456),
            PreferenceFiles.Capture(loading.Source.Entry.Runtime.Process), "C:\\native\\resume.oc2save", bytes,
            new(loading.Services, new(() => { }, _ => { }, () => { }, () => { }, () => { }, () => { })), _ => { }, _ => { });
        using var loaded = resumed.Game!; PumpHotseatOwner(loaded, () => loaded.CanSave);
        Equal(CoreLoadStatus.Success, resumed.Status); Equal(game.RuleIdentity, loaded.RuleIdentity);
        Equal((byte)12, loading.Candidate!.Process.Rules.Definitions.Units[0].Movement);
    }

    private static void HiddenLifecycleAnnouncements()
    {
        using var runtime = new SessionRuntime(new(), new(1997));
        runtime.World.Globals.Multiplayer = GameMode.Hotseat;
        runtime.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(3);
        runtime.World.Multiplayer.LocalHuman = -1;
        runtime.RegisterCommand(CommandDefinitionFor(_ => new TestContinuation((context, _) =>
        {
            var presentation = new SinglePlayerLifecyclePresentation(() => context, () => -1);
            presentation.Destroyed(new(2, 4, "Highland", "River Folk", 0));
            presentation.SpaceshipLost(new(2, "Highland", false));
            presentation.Schism(new(2, 4, "Highland", "River"));
            return CommandDone(1);
        })));
        runtime.BeginClientSession(new());
        var first = SessionClient(runtime, 1); var other = SessionClient(runtime, 3); var ai = SessionClient(runtime, 2);
        var command = ai.Submit(CommandRequestFor()).Correlation.Command;
        Equal(true, runtime.AdvanceOne()); Equal(CommandStatus.Completed, RequiredResult(ai, command).Status);
        var notices = first.ObserveNotices()!;
        Equal(3, notices.Items.Count); Sequence(notices.Items.Select(n => n.Text), other.ObserveNotices()!.Items.Select(n => n.Text));
        Equal(0, ai.ObserveNotices()!.Items.Count);
        Equal(false, runtime.AdvanceOne()); Equal(notices, first.ObserveNotices());
    }
}
