using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void NativeCityFixtureContent(PackInput pack, RuleDefinitions rules)
    {
        var civilizations = new JsonArray();
        foreach (string plural in rules.Tribes.Select(t => t.Plural).Distinct(StringComparer.OrdinalIgnoreCase))
            civilizations.Add((JsonNode)new JsonObject { ["pluralName"] = plural, ["cityNames"] = new JsonArray("Native Home", "Native Reach") });
        civilizations.Add((JsonNode)new JsonObject { ["pluralName"] = "Renamed folk", ["cityNames"] = new JsonArray("Renamed Haven") });
        pack.Manifest["files"]!["cityNames"] = pack.Source("city-names.json", new JsonObject
        {
            ["format"] = "openciv2-city-names/1",
            ["civilizations"] = civilizations,
            ["fallbackNames"] = new JsonArray("Native Fallback")
        }.ToJsonString());
        pack.Manifest["files"]!["cityPreferences"] = pack.Source("city-preferences.json", """
            {"format":"openciv2-city-preferences/1","humanCityDefensePriority":"unchanged","buildPreferences":[]}
            """);
    }

    public static void WithNativeCityContentOwner(Action<SinglePlayerGame, SessionRuntime> run, Action<JsonObject>? editText = null)
    {
        using var f = new LoadedOwnerFixture();
        using var game = StartNativeOwner(f, NativeOwnerSelection(f, [], configure: pack =>
        {
            if (editText is null) return;
            var document = NativeThroneDocument(); editText(document);
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("unit-action.en.json", document.ToJsonString());
        }));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        run(game, f.Candidate!);
    }

    private static CommandUpdate FoundNativeCity(SinglePlayerGame game)
    {
        var unit = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        return DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))])));
    }

    // C01/F03 selected native content, actual founding, immutable archive and native owner/replay.
    private static void NativeOwnerCityNames()
    {
        foreach (bool rename in new[] { false, true })
            WithNativeCityContentOwner((game, runtime) =>
            {
                using var recording = BeginFixtureNativeReplay(game);
                int actor = game.Player.Identity.Observer.Value;
                int tribe = runtime.World.Civilizations[actor].Tribe;
                if (rename)
                {
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    var view = game.Editor.InspectCivilizations()!;
                    Equal(true, game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Names, view.Revision,
                        new((byte)actor), Names: new("Renamed ruler", "Renamed folk", "Renamed"))).Accepted);
                }
                var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                Equal(CommandStatus.Completed, FoundNativeCity(game).Status);
                // C01 selects the pooled leader plural, even when S03 changes the
                // civilization's separate custom display name.
                Equal("Native Home", game.Player.OwnCities().Records.Single().Name);
                Equal((byte)1, runtime.Process.Rules.Leaders[tribe].CityNameIndex);
                WithRestoredNativeOwnerState(saved, (restored, target) =>
                {
                    Equal(CommandStatus.Completed, FoundNativeCity(restored.Game).Status);
                    SameNativeReplayWorld(runtime, target);
                    Equal(game.Player.OwnCities().Records.Single().Name, restored.Game.Player.OwnCities().Records.Single().Name);
                });
                WithReplayedNativeScenario(recording.Capture(), (replayed, target) =>
                {
                    SameNativeReplayWorld(runtime, target);
                    Equal(game.Player.OwnCities().Records.Single().Name, replayed.Player.OwnCities().Records.Single().Name);
                });
            });
    }
    private static void NativeOwnerCityPreferences()
    {
        foreach (bool preferred in new[] { false, true })
            foreach (bool deprioritize in new[] { false, true })
                WithScenarioRuleIntegration((game, runtime, client, city) =>
                {
                    using var recording = BeginFixtureNativeReplay(game);
                    var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                    CommandUpdate Advice(SinglePlayerGame target) => DriveOwnedGame(target, target.Player,
                        new(SinglePlayerSession.ProductionAdvice, new([new("city", new CommandValue.City(city))])));
                    var result = Advice(game); Equal(CommandStatus.Completed, result.Status);
                    int building = (int)((CommandValue.Integer)result.Result.Single(v => v.Name == "building").Value).Value;
                    Equal(preferred, building == -BuildingIds.Barracks);
                    int unit = (int)((CommandValue.Integer)result.Result.Single(v => v.Name == "unit").Value).Value;
                    Equal(deprioritize, unit == 999);
                    WithRestoredNativeOwnerState(saved, (restored, target) =>
                    {
                        Equal(result.Result, Advice(restored.Game).Result);
                        SameNativeReplayWorld(runtime, target);
                    });
                    var automated = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.AutomateProduction,
                        new([new("city", new CommandValue.City(city)), new("mode", new CommandValue.Integer(2))])));
                    Equal(CommandStatus.Completed, automated.Status);
                    Equal(preferred, runtime.World.Entities.Cities.At(city.Slot).Production == -BuildingIds.Barracks);
                    if (preferred)
                    {
                        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                        var editor = game.ImprovementRuleEditor(new(new RuleExportStorage { FailRead = true }));
                        Equal(true, ImprovementHostApply(editor, ImprovementRuleEditKind.Begin).Receipt.Accepted);
                        Equal(true, ImprovementHostApply(editor, ImprovementRuleEditKind.Rename, BuildingIds.Barracks,
                            name: RuleText.Display(runtime.Process.Rules.Definitions.Improvements[BuildingIds.Palace].Identity.Name)).Receipt.Accepted);
                        Equal(true, ImprovementHostApply(editor, ImprovementRuleEditKind.Finish).Receipt.Accepted);
                        var renamed = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                        // A new classic conversion would diagnose this name collision; an admitted
                        // native owner still binds the preference to its stable facility ID.
                        ContentError("invalid-content", () => NativeCityContent.LoadPreferences(renamed.ReadContent().Load(),
                            runtime.Process.Rules.Definitions.Snapshot(), TextComparison.AsciiNameEqual));
                        var live = Advice(game);
                        WithRestoredNativeOwnerState(renamed, (restored, target) =>
                        {
                            Equal(live.Result, Advice(restored.Game).Result);
                            SameNativeReplayWorld(runtime, target);
                        });
                    }
                    WithReplayedNativeScenario(recording.Capture(), (replayed, target) => SameNativeReplayWorld(runtime, target));
                }, productionAdvice: true, preferenceAlternative: true, configureContent: pack =>
                {
                    pack.Manifest["files"]!["cityPreferences"] = pack.Source("selected-preferences.json", new JsonObject
                    {
                        ["format"] = "openciv2-city-preferences/1",
                        ["humanCityDefensePriority"] = deprioritize ? "deprioritize" : "unchanged",
                        ["buildPreferences"] = preferred ? new JsonArray("facility", "market", "facility") : new JsonArray()
                    }.ToJsonString());
                });
    }

    private static void NativeOwnerCityContentAdmission()
    {
        foreach (bool names in new[] { false, true })
        {
            using var f = new LoadedOwnerFixture();
            var before = SinglePlayerSnapshot.Capture(f.Active.Player);
            var selection = NativeOwnerSelection(f, [], configure: pack =>
            {
                if (names)
                    pack.Manifest["files"]!["cityNames"] = pack.Source("bad-names.json", """
                        {"format":"openciv2-city-names/1","civilizations":[],"fallbackNames":null}
                        """);
                else
                    pack.Manifest["files"]!["cityPreferences"] = pack.Source("bad-preferences.json", """
                        {"format":"openciv2-city-preferences/1","humanCityDefensePriority":"unchanged","buildPreferences":["missing"]}
                        """);
            });
            ContentError("invalid-content", () => StartNativeOwner(f, selection));
            Equal(before, SinglePlayerSnapshot.Capture(f.Active.Player));
        }
    }

    private static void NativeHotseatCityNames()
    {
        using var f = new HotseatScenarioFixture(protect: false);
        var started = StartNativeHotseat(f, NativeHotseatSelection(f, [])); var game = started.Game!;
        Equal((CoreLoadStatus?)CoreLoadStatus.Success, started.Status);
        PumpHotseatOwner(game, () => game.CanSave);
        int actor = game.Player!.Identity.Observer.Value;
        var unit = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        var request = new CommandRequest(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))]));
        var saved = RoundTripHotseatOwner(game.CaptureNativeOwner());
        using var target = new HotseatNativeRestoreFixture();
        var restored = target.Restore(saved, playWave: _ => { }, playMusic: _ => { });
        Equal(null, restored.Player); Equal(false, restored.AdvanceOne());
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
        foreach (var current in new[] { game, restored })
        {
            var player = current.Player!;
            var command = player.Submit(request);
            PumpHotseatOwner(current, () => player.Result(command.Correlation.Command)!.Status.Terminal());
            Equal(CommandStatus.Completed, player.Result(command.Correlation.Command)!.Status);
            Equal("Native Home", player.OwnCities().Records.Single().Name);
            _ = player.Submit(new(SinglePlayerSession.EndTurn, new([])));
            PumpHotseatOwner(current, () => current.CanSave && current.Player!.Identity.Observer.Value != actor);
            CheckRevoked(player, AccessFailure.Revoked);
            Equal(0, current.Player!.OwnCities().Records.Count);
        }
        SameHotseatOwners(f.Runtime, target.Runtime);
        Equal("Native Home", f.Runtime.World.Entities.Cities.Storage.ToArray().First(c => c.Owner.Value == actor && c.Name == "Native Home").Name);
    }

}
