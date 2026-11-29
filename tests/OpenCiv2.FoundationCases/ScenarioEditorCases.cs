using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §7 / S01 §2: accepted signed values and independent flags; no simulation normalization.
    private static void ScenarioEditorParameters()
    {
        var fixture = new RevelationFixture(); var world = fixture.World;
        var editor = new ScenarioParameterEditor(world, ClassicCalendar);
        world.Globals.Status.Scenario = true; world.Globals.FirstLaunchTurn = -1; world.Globals.Turn = 12;
        foreach (var kind in new[] { ScenarioWorldEditKind.TechnologyParadigm, ScenarioWorldEditKind.YearIncrement,
            ScenarioWorldEditKind.StartYear, ScenarioWorldEditKind.MaximumTurns, ScenarioWorldEditKind.DecisiveVictory,
            ScenarioWorldEditKind.MarginalVictory, ScenarioWorldEditKind.MarginalDefeat, ScenarioWorldEditKind.DecisiveDefeat })
            foreach (int value in new[] { int.MinValue, -32769, -1, 0, 32768, 65537, int.MaxValue })
            {
                Equal(ObjectEditResult.Applied, editor.Apply(kind, value));
                short actual = kind switch
                {
                    ScenarioWorldEditKind.TechnologyParadigm => world.Scenario.TechnologyParadigm,
                    ScenarioWorldEditKind.YearIncrement => world.Scenario.YearIncrement,
                    ScenarioWorldEditKind.StartYear => world.Scenario.StartYear,
                    ScenarioWorldEditKind.MaximumTurns => world.Scenario.MaximumTurns,
                    _ => world.Scenario.VictoryThresholds[(int)kind - (int)ScenarioWorldEditKind.DecisiveVictory]
                };
                Equal(unchecked((short)value), actual);
            }
        Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.StartYear, 100));
        Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.YearIncrement, -2));
        Equal((short)123, world.Globals.Year);
        world.Globals.Year = 0; Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.Refresh)); Equal((short)123, world.Globals.Year);
        foreach (int slot in Enumerable.Range(0, 8))
        { Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.ObjectiveCivilization, slot)); Equal((short)slot, world.Scenario.ObjectiveCiv); }
        foreach (int slot in new[] { -1, 8, 65536 }) Equal(ObjectEditResult.InvalidChoice, editor.Apply(ScenarioWorldEditKind.ObjectiveCivilization, slot));
        foreach (var kind in new[] { ScenarioWorldEditKind.RevolutionRestriction, ScenarioWorldEditKind.ObjectiveVictory,
            ScenarioWorldEditKind.WonderObjectives, ScenarioWorldEditKind.GovernmentLock, ScenarioWorldEditKind.NoConquestTechnology,
            ScenarioWorldEditKind.NoPollution, ScenarioWorldEditKind.HistoricalAi })
        {
            var before = world.Scenario.Flags;
            Equal(ObjectEditResult.Applied, editor.Apply(kind)); Equal(false, before == world.Scenario.Flags);
            Equal(ObjectEditResult.Applied, editor.Apply(kind)); Equal(before, world.Scenario.Flags);
        }
        foreach (string name in new[] { "", "A scenario", string.Concat(Enumerable.Repeat("🌎", 24)) })
        { Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.Name, text: name)); Equal(name, world.Scenario.Name); }
        byte[] saved = NativeWorldRecordCodec.Encode(world);
        foreach (var edit in new[] { new ScenarioWorldEdit(ScenarioWorldEditKind.Name, 0, Text: new('x', 25)),
            new(ScenarioWorldEditKind.Name, 0, Text: "x\0"), new(ScenarioWorldEditKind.Name, 0), new(ScenarioWorldEditKind.Refresh, 0, 1),
            new(ScenarioWorldEditKind.NoPollution, 0, Text: "ignored"), new((ScenarioWorldEditKind)255, 0) })
            Equal(ObjectEditResult.InvalidChoice, editor.Apply(edit.Kind, edit.Value, edit.Text));
        BytesEqual(saved, NativeWorldRecordCodec.Encode(world));
        Equal(0, fixture.Meetings.Count);
    }
    // S03 §7's direct visibility/ownership publications, including city-size and fertility preservation.
    private static void ScenarioEditorMap()
    {
        var fixture = new RevelationFixture(); var world = fixture.World; var map = world.Map;
        fixture.AddCity(0, 3, new(2, 2), 9); fixture.AddCity(3, 4, new(6, 4), 7);
        var editor = new ScenarioParameterEditor(world, ClassicCalendar);
        for (int i = 0; i < map.Tiles.Length; ++i)
        {
            ref var tile = ref map.Tiles[i]; tile.Features = (MapFeatures)(byte)(i % 256); tile.Fertility = (byte)(i % 16);
            tile.Owner = i % 10 == 9 ? null : (byte)(i % 10); tile.RevealedTo = CivilizationSet.Only(6); tile.Claimant = 4;
        }
        var before = map.Tiles.ToArray(); var regions = map.Regions.ToArray();
        Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.AssignUnowned));
        for (int i = 0; i < before.Length; ++i) Equal(before[i] with { Owner = before[i].Owner ?? 0 }, map.Tiles[i]);
        Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.ClearEmptyOwners));
        for (int i = 0; i < before.Length; ++i)
        {
            bool occupied = (before[i].Features & (MapFeatures.Unit | MapFeatures.CitySite)) != 0;
            Equal(before[i] with { Owner = occupied ? before[i].Owner ?? 0 : null }, map.Tiles[i]);
        }
        var owned = map.Tiles.ToArray();
        Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.Reveal));
        Equal(true, world.Scenario.Flags.WholeMapReveal);
        for (int i = 0; i < before.Length; ++i)
        {
            Equal(8, map.Tiles[i].RevealedTo.Count);
            for (int civ = 1; civ < 8; ++civ) Equal(owned[i].Features, map.RememberedLayer(civ)[i]);
            Equal(owned[i] with { RevealedTo = map.Tiles[i].RevealedTo }, map.Tiles[i]);
        }
        foreach (int city in new[] { 0, 3 })
        {
            ref readonly var record = ref world.Entities.Cities.Storage[city]; Equal(8, record.KnownTo.Count);
            for (int civ = 0; civ < 8; ++civ) Equal(unchecked((byte)record.Size), record.RememberedSize[civ]);
        }
        var cities = world.Entities.Cities.Scanned.ToArray();
        Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.Cover));
        Equal(false, world.Scenario.Flags.WholeMapReveal);
        for (int i = 0; i < before.Length; ++i)
        {
            bool occupied = (owned[i].Features & (MapFeatures.Unit | MapFeatures.CitySite)) != 0;
            var expected = occupied && owned[i].Owner is < 8 ? CivilizationSet.Only(owned[i].Owner!.Value) : default;
            Equal(owned[i] with { RevealedTo = expected }, map.Tiles[i]);
            for (int civ = 1; civ < 8; ++civ) Equal(owned[i].Features, map.RememberedLayer(civ)[i]);
        }
        Sequence(cities, world.Entities.Cities.Scanned.ToArray()); Sequence(regions, map.Regions.ToArray());
        Equal(0, fixture.Meetings.Count);
        world.Entities.Cities.Storage[3].Position = new(-1, -1);
        var image = NativeWorldRecordCodec.Encode(world);
        Equal(ObjectEditResult.Unavailable, editor.Apply(ScenarioWorldEditKind.Reveal));
        BytesEqual(image, NativeWorldRecordCodec.Encode(world));
    }
    private static void ScenarioEditorRuleConsumers()
    {
        var fixture = new RevelationFixture(); var world = fixture.World; var rules = fixture.Rules;
        world.Globals.Status.Scenario = true; world.Globals.RevealMap = 0;
        var editor = new ScenarioParameterEditor(world, ClassicCalendar);
        foreach (int wonder in new[] { 0, WonderIds.Manhattan })
        {
            rules.Improvements[39 + wonder] = rules.Improvements[39 + wonder] with { Prerequisite = AdvanceReference.None };
            Equal(true, BuildingAvailability.Wonder(world, rules, 1, wonder));
        }
        Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.WonderObjectives));
        Equal(false, BuildingAvailability.Wonder(world, rules, 1, 0));
        Equal(false, BuildingAvailability.Wonder(world, rules, 1, WonderIds.Manhattan));
        Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.HistoricalAi));
        Equal(false, BuildingAvailability.Wonder(world, rules, 1, 0));
        Equal(true, BuildingAvailability.Wonder(world, rules, 1, WonderIds.Manhattan));
        Equal(ObjectEditResult.Applied, editor.Apply(ScenarioWorldEditKind.Reveal));
        Equal(false, BuildingAvailability.Wonder(world, rules, 1, 0)); // WholeMapReveal is not the separate RevealMap bypass.
        Equal((byte)0, world.Globals.RevealMap);
        world.Globals.RevealMap = 1; Equal(true, BuildingAvailability.Wonder(world, rules, 1, 0));
        Equal(false, world.Scenario.Flags.ObjectiveVictory);
    }
    private static void ScenarioEditorHost()
    {
        foreach (bool ordinary in new[] { false, true })
            WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
            {
                var editor = game.Editor;
                Equal(null, editor.InspectScenario()); Equal("editor_disabled", editor.ApplyScenario(new(ScenarioWorldEditKind.Refresh, 0)).Code);
                Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                var inspection = editor.InspectScenario()!;
                byte[] before = NativeWorldRecordCodec.Encode(runtime.World);
                Equal(inspection, editor.InspectScenario()); BytesEqual(before, NativeWorldRecordCodec.Encode(runtime.World));
                Equal(8, inspection.Civilizations.Count);
                Equal(true, editor.ApplyScenario(new(ScenarioWorldEditKind.Name, inspection.Revision, Text: "Editor scenario")).Accepted);
                Equal("stale_target", editor.ApplyScenario(new(ScenarioWorldEditKind.Name, inspection.Revision, Text: "stale")).Code);
                InputReceipt Apply(ScenarioWorldEditKind kind, int value = 0) => editor.ApplyScenario(new(kind, editor.InspectScenario()!.Revision, value));
                foreach (var kind in new[] { ScenarioWorldEditKind.Refresh, ScenarioWorldEditKind.AssignUnowned, ScenarioWorldEditKind.ClearEmptyOwners,
                    ScenarioWorldEditKind.Reveal, ScenarioWorldEditKind.Cover, ScenarioWorldEditKind.ObjectiveVictory, ScenarioWorldEditKind.WonderObjectives,
                    ScenarioWorldEditKind.NoPollution, ScenarioWorldEditKind.NoConquestTechnology, ScenarioWorldEditKind.HistoricalAi }) Equal(true, Apply(kind).Accepted);
                Equal(true, Apply(ScenarioWorldEditKind.TechnologyParadigm, 0).Accepted); Equal((short)0, runtime.World.Scenario.TechnologyParadigm);
                Equal(true, Apply(ScenarioWorldEditKind.ObjectiveCivilization, 7).Accepted);
                int[] thresholds = [7, -3, 50, 100];
                for (int i = 0; i < 4; ++i) Equal(true, Apply(ScenarioWorldEditKind.DecisiveVictory + i, thresholds[i]).Accepted);
                Sequence(thresholds.Select(x => (short)x), editor.InspectScenario()!.VictoryThresholds);
                var city = game.Player.OwnCities().Records.Single();
                runtime.World.Entities.Cities.At(city.Slot).Flags.Objective = true;
                runtime.World.Globals.WonderCity[0] = (short)city.Slot.Value;
                runtime.World.Scenario.ObjectiveCiv = (short)game.Player.Identity.Observer.Value;
                var objectives = editor.InspectScenario()!;
                Equal(2, objectives.TotalObjectives); Equal(2, objectives.OwnedObjectives);
                if (ordinary)
                {
                    var saved = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
                    WithRestoredOrdinaryOwner(saved, (restored, target) =>
                    { Equal(objectives, restored.Game.Editor.InspectScenario()); SameNativeReplayWorld(runtime, target); });
                }
                else
                {
                    var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                    WithRestoredNativeOwnerState(saved, (restored, target) =>
                    { Equal(objectives, restored.Game.Editor.InspectScenario()); SameNativeReplayWorld(runtime, target); });
                }
                var pending = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                Equal(null, editor.InspectScenario()); Equal("editor_busy", editor.ApplyScenario(new(ScenarioWorldEditKind.Refresh, objectives.Revision)).Code);
                Equal(true, game.Player.Cancel(pending).Accepted); Equal(true, game.AdvanceOne());
                Equal(false, game.Player.Commands().Any(c => c.Name.Contains("editor", StringComparison.Ordinal)));
                Equal("command_not_available", game.Player.Submit(new("editor.scenario", new([]))).Code);
            });
    }
    private static void ScenarioEditorClassicExport()
    {
        WithGovernmentOwner(true, false, (game, runtime, _) =>
        {
            // Use classic-compatible authored state; the native scenario fixture carries Unicode event text.
            runtime.World.Globals.Status.Scenario = true;
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            foreach (var kind in Enum.GetValues<ScenarioWorldEditKind>())
            {
                bool number = kind is >= ScenarioWorldEditKind.TechnologyParadigm and <= ScenarioWorldEditKind.MaximumTurns
                    or >= ScenarioWorldEditKind.DecisiveVictory and <= ScenarioWorldEditKind.DecisiveDefeat;
                Equal(true, game.Editor.ApplyScenario(new(kind, game.Editor.InspectScenario()!.Revision,
                    kind == ScenarioWorldEditKind.ObjectiveCivilization ? 7 : number ? -123 : 0,
                    kind == ScenarioWorldEditKind.Name ? "Exported campaign" : null)).Accepted);
            }
            var bytes = new List<byte>(); bool closed = false;
            var storage = new CallbackStorage
            {
                ReplaceFile = _ => new CallbackOutput(data => { bytes.AddRange(data.ToArray()); return true; },
                () => { closed = true; return true; })
            };
            Equal(CoreSaveStatus.Success, game.SaveClassic("edited.SAV", storage)); Equal(true, closed);
            var stored = ClassicFiles.DecodeStoredSave(bytes.ToArray());
            Equal(StateConversion.ToStored(runtime.World.Scenario), stored.Scenario);
            BytesEqual(bytes.ToArray(), ClassicFiles.EncodeStoredSave(stored));
        });
    }
    private static void ScenarioEditorReplay()
    {
        WithGovernmentOwner(false, false, (game, runtime, _) =>
        {
            using var recorder = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
            var editor = game.Editor;
            Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            var edit = new ScenarioWorldEdit(ScenarioWorldEditKind.Name, editor.InspectScenario()!.Revision, Text: "Replay 🌎");
            Equal(true, editor.ApplyScenario(edit).Accepted); Equal(false, editor.ApplyScenario(edit).Accepted);
            foreach (var rejected in new[]
            {
                new ScenarioWorldEdit((ScenarioWorldEditKind)int.MinValue, editor.InspectScenario()!.Revision),
                new(ScenarioWorldEditKind.Name, editor.InspectScenario()!.Revision, Text: "rejected\0name"),
                new(ScenarioWorldEditKind.Refresh, editor.InspectScenario()!.Revision, int.MaxValue),
                new(ScenarioWorldEditKind.Name, editor.InspectScenario()!.Revision)
            }) Equal(false, editor.ApplyScenario(rejected).Accepted);
            // Mixed older editor input must keep version 9's optional name fields.
            Equal(true, editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer, 111)).Accepted);
            foreach (var kind in Enum.GetValues<ScenarioWorldEditKind>().Where(k => k != ScenarioWorldEditKind.Name))
                Equal(true, editor.ApplyScenario(new(kind, editor.InspectScenario()!.Revision)).Accepted);
            var document = recorder.Capture(); byte[] bytes = SinglePlayerReplayCodec.Encode(document.Replay);
            Equal(14u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
            Equal(document.Replay, SinglePlayerReplayCodec.Decode(bytes));
            WithReplayedNativeScenario(document, (restored, target) =>
            { SameNativeReplayWorld(runtime, target); Equal(editor.InspectScenario(), restored.Editor.InspectScenario()); });
            foreach (uint version in new uint[] { 7, 8, 9, 10, 11, 12, 13 })
            {
                var invalid = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(invalid.AsSpan(8), version);
                Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(invalid)));
            }
            int index = Enumerable.Range(0, document.Replay.Tape.Frames.Count).First(i => document.Replay.Tape.Frames[i].Input is SinglePlayerReplayInput.ScenarioEditor);
            var original = (SinglePlayerReplayInput.ScenarioEditor)document.Replay.Tape.Frames[index].Input;
            foreach (var change in new[] { original with { WorldSha256 = ReplayScript }, original with { Receipt = new(false, "") },
                original with { Edit = original.Edit with { Text = "changed" } } })
            {
                var tape = document.Replay.Tape with { Frames = new(document.Replay.Tape.Frames.Select((frame, i) => i == index ? frame with { Input = change } : frame)) };
                Throws<InvalidDataException>(() => WithReplayedNativeScenario(document with { Replay = document.Replay with { Tape = tape } }, (_, _) => { }));
            }
        });
    }
}
