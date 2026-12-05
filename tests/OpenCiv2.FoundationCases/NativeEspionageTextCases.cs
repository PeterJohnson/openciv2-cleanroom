using System.Text.Json.Nodes;
using OpenCiv2.Base;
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
    private static JsonObject NativeEspionageDocument()
    {
        var document = NativeThroneDocument();
        foreach (var (id, text) in new[]
        {
            ("city.embassy", "Native embassy %STRING0"), ("city.investigate", "Native investigation"),
            ("city.steal", "Native technology theft"), ("city.sabotage", "Native sabotage"),
            ("city.poison", "Native poisoning"), ("city.plant-nuclear", "Native nuclear device"),
            ("city.incite", "Native revolt"), ("spy-annotation", " (authored Spy)"),
            ("revolt.cancel", "Native withdraw"), ("revolt.ordinary", "Native payment"),
            ("revolt.incident", "Native incident"), ("revolt.double", "Native double payment")
        }) document["labels"]!.AsArray().Add((JsonNode)new JsonObject { ["id"] = "espionage." + id, ["text"] = text });
        return document;
    }
    private static void NativeEspionageTextSelection()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var document = NativeEspionageDocument();
            var pack = NativeThronePack(document, locale);
            Equal(new CityMissionText("Native embassy %STRING0", "Native investigation", "Native technology theft", "Native sabotage",
                "Native poisoning", "Native nuclear device", "Native revolt", " (authored Spy)"), NativeEspionageText.Missions(pack));
            Equal(new RevoltOptionText("Native withdraw", "Native payment", "Native incident", "Native double payment"), NativeEspionageText.Revolt(pack));
            document["labels"]!.AsArray().Single(row => row!["id"]!.GetValue<string>() == "espionage.city.embassy")!["text"] = "";
            Equal("", NativeEspionageText.Missions(NativeThronePack(document, locale)).Embassy);
        }
    }
    private static void NativeEspionageTextAdmission()
    {
        void Reject(Action<JsonArray> change, bool revolt = false)
        {
            var document = NativeEspionageDocument(); change(document["labels"]!.AsArray());
            var pack = NativeThronePack(document);
            ContentError("invalid-content", () => { if (revolt) _ = NativeEspionageText.Revolt(pack); else _ = NativeEspionageText.Missions(pack); });
        }
        Reject(rows => rows.Remove(rows.Single(row => row!["id"]!.GetValue<string>() == "espionage.city.plant-nuclear"))); // Hidden nuclear option still belongs to the complete mission source.
        Reject(rows => rows.Remove(rows.Single(row => row!["id"]!.GetValue<string>() == "espionage.revolt.double")), true);
        Reject(rows => rows.Add(rows[0]!.DeepClone()));
        Reject(rows => rows.Single(row => row!["id"]!.GetValue<string>() == "espionage.city.embassy")!["text"] = 7);
        Reject(rows => rows.Single(row => row!["id"]!.GetValue<string>() == "espionage.city.embassy")!["action"] = "invented-operation");
        var document = NativeEspionageDocument(); document["labels"]!.AsArray().Remove(document["labels"]!.AsArray().Single(row => row!["id"]!.GetValue<string>() == "espionage.revolt.double"));
        document["labels"]!.AsArray().Add((JsonNode)new JsonObject { ["id"] = "unrelated" });
        _ = NativeEspionageText.Missions(NativeThronePack(document)); // Revolt content is read only at its owning branch.
    }

    public static void WithNativeEspionageOwner(Action<SinglePlayerGame, SessionRuntime, UnitTarget, CityTarget> run)
        => WithNativeEspionageOwner(run, true, null);
    private static void WithNativeEspionageOwner(Action<SinglePlayerGame, SessionRuntime, UnitTarget, CityTarget> run,
        bool treaty, Action<JsonObject>? edit, GameplayBundle? bundle = null, Action<PackInput>? configure = null)
    {
        using var f = new LoadedOwnerFixture(); ConfigureScenarioRuleCapture(f);
        var saved = ClassicFiles.DecodeStoredSave(f.Bytes);
        int actor = saved.Units[0].Owner.Value, other = saved.Cities[1].Owner.Value;
        var units = saved.Units.ToArray(); units[0] = units[0] with { Type = new(UnitTypeIds.Spy) };
        var civilizations = saved.Civilizations.Select((stored, index) =>
        {
            var civ = StateConversion.ToLive(stored);
            if (index == actor)
            {
                civ.UnitsActive[UnitTypeIds.Armor] = 0; civ.UnitsActive[UnitTypeIds.Spy] = 1;
                civ.Gold = 10000; civ.Treaties[other].Peace = treaty;
            }
            if (index == other) { civ.Government = Government.Monarchy; civ.Treaties[actor].Peace = treaty; }
            return StateConversion.PreserveOpaque(StateConversion.ToStored(civ), stored);
        });
        f.Bytes = ClassicFiles.EncodeStoredSave(saved with { Units = new(units), Civilizations = new(civilizations) });
        var input = f.Source.Entry.Input; var rules = input.Definitions.Units.ToArray();
        rules[UnitTypeIds.Spy] = rules[UnitTypeIds.Warriors] with
        { Identity = rules[UnitTypeIds.Spy].Identity, Role = RuleRole.Diplomacy, Movement = 9, Attack = 0 };
        f.Source.Entry.Input = input with { Definitions = input.Definitions with { Units = new(rules) }, MovementPoints = new(rules.Select(u => (int)u.Movement / 3)) };
        using var game = StartNativeOwner(f, NativeOwnerSelection(f, [], configure: pack =>
        {
            var text = NativeEspionageDocument(); edit?.Invoke(text);
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("espionage.en.json", text.ToJsonString());
            configure?.Invoke(pack);
        }, selectedBundle: bundle));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var unit = game.Player.OwnUnits().Records.Single();
        var city = new CityTarget(new(1), f.Candidate!.World.Entities.Cities.Storage[1].Token);
        run(game, f.Candidate!, new(unit.Slot, unit.Token), city);
    }

    private static CommandUpdate ReachNativeEspionageMenu(SinglePlayerGame game, UnitTarget unit)
    {
        var result = DriveOwnedGame(game, game.Player, ArrivalMoveRequest(unit), true);
        Equal(CommandStatus.AwaitingInteraction, result.Status);
        Equal(true, result.Interaction!.Spec.Options!.Any(o => o.Label == "Native embassy %STRING0 (authored Spy)"));
        Equal(false, result.Interaction.Spec.Options!.Any(o => o.Value == (int)CityMission.PlantNuclear));
        Equal(game.Player.Identity.Participant, result.Interaction.Recipient);
        Equal(false, game.CanCaptureNativeScenarioOwner); // This enclosing pending movement remains unsupported.
        return result;
    }
    private static void FinishNativeEspionage(SinglePlayerGame game, CommandUpdate result)
    {
        for (int i = 0; i < 1000 && !result.Status.Terminal(); ++i)
        {
            if (result.Interaction is { } prompt) Equal(true, game.Player.Reply(prompt.Id, prompt.Spec.Choices[0]).Accepted);
            game.AdvanceOne(); result = game.Player.Result(result.Correlation.Command)!;
        }
        Equal(CommandStatus.Completed, result.Status);
    }
    private static void NativeEspionageOwnerOptions()
    {
        foreach (bool treaty in new[] { false, true })
            foreach (bool revolt in new[] { false, true })
                WithNativeEspionageOwner((game, runtime, unit, city) =>
                {
                    int actor = game.Player.Identity.Observer.Value, other = runtime.World.Entities.Cities.At(city.Slot).Owner.Value;
                    using var recording = BeginFixtureNativeReplay(game);
                    var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                    void Execute(SinglePlayerGame owner, SessionRuntime world)
                    {
                        int gold = world.World.Civilizations[actor].Gold;
                        var menu = ReachNativeEspionageMenu(owner, unit);
                        Equal(true, world.World.Civilizations[actor].Treaties[other].Contact);
                        var next = ReplyOwnedOutcome(owner, menu, (int)(revolt ? CityMission.Incite : CityMission.Embassy));
                        Equal(CommandStatus.AwaitingInteraction, next.Status);
                        if (revolt)
                        {
                            var options = next.Interaction!.Spec.Options!;
                            Equal("Native withdraw", options.Single(o => o.Value == 0).Label);
                            Equal(treaty ? "Native incident" : "Native payment", options.Single(o => o.Value == 1).Label);
                            Equal(treaty, options.Any(o => o.Value == 2));
                            if (treaty) Equal("Native double payment", options.Single(o => o.Value == 2).Label);
                            next = ReplyOwnedOutcome(owner, next, 0);
                        }
                        FinishNativeEspionage(owner, next);
                        Equal(gold, world.World.Civilizations[actor].Gold);
                        Equal(!revolt, world.World.Civilizations[actor].Treaties[other].Embassy);
                        Equal(false, world.World.Civilizations[other].Treaties[actor].Embassy);
                        Equal(true, owner.CanCaptureNativeScenarioOwner);
                    }
                    Execute(game, runtime);
                    WithRestoredNativeOwnerState(saved, (restored, state) => { Execute(restored.Game, state); SameNativeReplayWorld(runtime, state); });
                    WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (_, state) => SameNativeReplayWorld(runtime, state));
                    WithReplayedNativeScenario(recording.Capture(), (_, state) => SameNativeReplayWorld(runtime, state));
                }, treaty, null);
    }
    // V06 private mission/offer/report choices; N01 authenticated command ownership.
    private static void NativeEspionageOwnerPrivacy()
    {
        foreach (bool revolt in new[] { false, true })
            WithNativeEspionageOwner((game, runtime, unit, city) =>
            {
                byte other = runtime.World.Entities.Cities.At(city.Slot).Owner.Value;
                var foreign = SessionClient(runtime, other);
                var menu = ReachNativeEspionageMenu(game, unit);
                Equal(null, foreign.Result(menu.Correlation.Command));
                Equal(false, foreign.Reply(menu.Interaction!.Id, (int)CityMission.Embassy).Accepted);
                var next = ReplyOwnedOutcome(game, menu, (int)(revolt ? CityMission.Incite : CityMission.Embassy));
                Equal(CommandStatus.AwaitingInteraction, next.Status);
                Equal(null, foreign.Result(next.Correlation.Command));
                Equal(false, foreign.Reply(next.Interaction!.Id, 0).Accepted);
                Equal(false, foreign.Updates().Any(update => update.Interaction is not null));
                FinishNativeEspionage(game, ReplyOwnedOutcome(game, next, 0));
            });
    }

    private static void NativeEspionageOwnerMissingText()
    {
        foreach (bool revolt in new[] { false, true })
            WithNativeEspionageOwner((game, runtime, unit, city) =>
            {
                int actor = game.Player.Identity.Observer.Value, other = runtime.World.Entities.Cities.At(city.Slot).Owner.Value;
                int gold = runtime.World.Civilizations[actor].Gold;
                var result = DriveOwnedGame(game, game.Player, ArrivalMoveRequest(unit), true);
                if (revolt) result = ReplyOwnedOutcome(game, result, (int)CityMission.Incite);
                Equal(CommandStatus.Failed, result.Status);
                Equal(true, runtime.World.Civilizations[actor].Treaties[other].Contact);
                Equal(false, runtime.World.Civilizations[actor].Treaties[other].Embassy);
                Equal(gold, runtime.World.Civilizations[actor].Gold);
            }, true, document => document["labels"]!.AsArray().Remove(document["labels"]!.AsArray().Single(
                row => row!["id"]!.GetValue<string>() == (revolt ? "espionage.revolt.double" : "espionage.city.plant-nuclear"))));
    }
}
