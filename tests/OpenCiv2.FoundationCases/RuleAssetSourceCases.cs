using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void ClassicAssetRuleRouting()
    {
        int cell = 0;
        for (int category = 0; category < 5; category++)
            for (int epoch = 0; epoch < 4; epoch++)
            { Equal(new ClassicAssetTarget(ClassicAssetKind.Technology, cell++), ClassicAssetRouting.Technology(category, epoch)); }
        for (int i = 0; i < 63; i++) { Equal(new ClassicAssetTarget(ClassicAssetKind.Unit, i), ClassicAssetRouting.Unit(i)); }
        for (int i = 1; i <= 66; i++) { Equal(new ClassicAssetTarget(ClassicAssetKind.Building, i - 1), ClassicAssetRouting.Improvement(i)); }
        int[] cells = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43];
        for (int row = 0; row < cells.Length; row++)
        { Equal(new ClassicAssetTarget(ClassicAssetKind.Terrain, cells[row]), ClassicAssetRouting.Terrain(row)); }
        for (int choice = 1; choice <= 16; choice++)
        {
            Equal(new ClassicAssetTarget(ClassicAssetKind.TerrainOverlay, 16 + choice - 1), ClassicAssetRouting.Terrain(3, choice));
            Equal(new ClassicAssetTarget(ClassicAssetKind.TerrainOverlay, 48 + choice - 1), ClassicAssetRouting.Terrain(4, choice));
            Equal(new ClassicAssetTarget(ClassicAssetKind.TerrainOverlay, 32 + choice - 1), ClassicAssetRouting.Terrain(5, choice));
        }
        foreach (int row in new[] { 3, 4, 5 })
        {
            Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.Terrain(row, -1));
            Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.Terrain(row, 17));
        }
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.Technology(5, 0));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.Technology(0, 4));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.Unit(63));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.Improvement(0));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.Improvement(67));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.Terrain(33));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.Terrain(3, 17));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.Terrain(14, 1));
    }

    private static void ClassicAssetMiscellaneousRouting()
    {
        int cell = 0;
        for (int variant = 0; variant < 2; variant++)
            for (int style = 0; style < 6; style++)
                for (int size = 0; size < 4; size++)
                { Equal(new ClassicAssetTarget(ClassicAssetKind.City, cell++), ClassicAssetRouting.City(style, size, variant)); }
        ClassicAssetTarget[] city = [new(ClassicAssetKind.CityMiscellaneous, 0), new(ClassicAssetKind.CityMiscellaneous, 2),
            new(ClassicAssetKind.Flag, 0), new(ClassicAssetKind.Flag, 2), new(ClassicAssetKind.Flag, 4), new(ClassicAssetKind.Flag, 6),
            new(ClassicAssetKind.Flag, 8), new(ClassicAssetKind.Flag, 10), new(ClassicAssetKind.Flag, 12), new(ClassicAssetKind.Flag, 14),
            new(ClassicAssetKind.CityMiscellaneous, 1), new(ClassicAssetKind.CityMiscellaneous, 3),
            new(ClassicAssetKind.Flag, 1), new(ClassicAssetKind.Flag, 3), new(ClassicAssetKind.Flag, 5), new(ClassicAssetKind.Flag, 7),
            new(ClassicAssetKind.Flag, 9), new(ClassicAssetKind.Flag, 11), new(ClassicAssetKind.Flag, 13), new(ClassicAssetKind.Flag, 15)];
        for (int i = 0; i < city.Length; i++) { Equal(city[i], ClassicAssetRouting.CityMiscellaneous(i)); }
        int[] terrain = [0, 1, 2, 6, 7, 8, 9, 10, 11, 12, 13, 14, 3, 4, 5, 15, 16, 17, 18, 19, 20, 21, 22, 23];
        for (int i = 0; i < terrain.Length; i++) { Equal(new ClassicAssetTarget(ClassicAssetKind.TerrainMiscellaneous, terrain[i]), ClassicAssetRouting.TerrainMiscellaneous(i)); }
        Equal(new ClassicAssetTarget(ClassicAssetKind.Cursor, 0), ClassicAssetRouting.ImprovementMiscellaneous(0));
        for (int i = 1; i <= 8; i++) { Equal(new ClassicAssetTarget(ClassicAssetKind.Explosion, i - 1), ClassicAssetRouting.ImprovementMiscellaneous(i)); }
        for (int i = 0; i < 20; i++) { Equal(new ClassicAssetTarget(ClassicAssetKind.TerrainOverlay, i < 16 ? i : 64 + i - 16), ClassicAssetRouting.River(i)); }
        for (int i = 0; i < 32; i++) { Equal(new ClassicAssetTarget(ClassicAssetKind.Coast, i), ClassicAssetRouting.Coast(i)); }
        foreach (var (select, count) in new (Func<int, ClassicAssetTarget>, int)[] {
            (ClassicAssetRouting.CityMiscellaneous, 20), (ClassicAssetRouting.TerrainMiscellaneous, 24),
            (ClassicAssetRouting.ImprovementMiscellaneous, 9), (ClassicAssetRouting.River, 20), (ClassicAssetRouting.Coast, 32) })
        { Throws<ArgumentOutOfRangeException>(() => select(-1)); Throws<ArgumentOutOfRangeException>(() => select(count)); }
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.City(6, 0, 0));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.City(0, 4, 0));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetRouting.City(0, 0, 2));
    }

    private static void RuleAssetAdvanceSource()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
        {
            var assets = game.RuleAssets(); var storage = new RuleExportStorage(); var rules = game.AdvanceRuleEditor(new(storage));
            Equal(null, assets.Inspect(new(RuleAssetParent.Advance, 0, 0, 0)));
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); RuleHostApply(rules, AdvanceRuleEditKind.Begin);
            var view = rules.Inspect()!; var old = new RuleAssetRequest(RuleAssetParent.Advance, view.Revision, view.Session, 99);
            Equal(true, assets.Inspect(old) is not null);
            var fields = view.Rows[99].Fields;
            RuleHostApply(rules, AdvanceRuleEditKind.Fields, 99, fields with { Category = 4, Epoch = 3 });
            RuleHostApply(rules, AdvanceRuleEditKind.Rename, 99, name: "Staged technology");
            view = rules.Inspect()!; var request = old with { Revision = view.Revision };
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            var result = assets.Inspect(request)!;
            Equal(new ClassicAssetTarget(ClassicAssetKind.Technology, 19), result.Target);
            Equal(99, result.MarkerRow); Equal("Staged technology", result.Name); Equal(view.Files, result.Files);
            Equal(result, game.RuleAssets().Inspect(request)); Equal(null, assets.Inspect(old));
            foreach (var bad in new[] { request with { Session = request.Session + 1 }, request with { Row = -1 }, request with { Row = 100 },
                request with { Action = RuleAssetAction.Coast }, request with { Choice = 1 }, request with { Parent = (RuleAssetParent)99 }, request with { Action = (RuleAssetAction)99 } })
            { Equal(null, assets.Inspect(bad)); }
            Equal(view.Revision, rules.Inspect()!.Revision); Equal(random, runtime.GameplayRandom.Capture());
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(0, storage.Calls.Count);
            Equal(false, game.CanSaveContinuation); Equal(false, game.AdvanceOne());
            RuleHostApply(rules, AdvanceRuleEditKind.Cancel); Equal(null, assets.Inspect(request));
            RuleHostApply(rules, AdvanceRuleEditKind.Begin); view = rules.Inspect()!;
            Equal(null, assets.Inspect(request with { Revision = view.Revision }));
            Equal(true, assets.Inspect(request with { Revision = view.Revision, Session = view.Session }) is not null);
            RuleHostApply(rules, AdvanceRuleEditKind.Cancel);
            game.Dispose(); Throws<ObjectDisposedException>(() => assets.Inspect(request));
        });
    }

    private static void RuleAssetUnitImprovementSource()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var assets = game.RuleAssets(); var storage = new RuleExportStorage(); var units = game.UnitRuleEditor(new(storage, storage));
            UnitHostApply(units, UnitRuleEditKind.Begin); UnitHostApply(units, UnitRuleEditKind.Rename, 61, name: "Staged unit");
            var unit = units.Inspect()!; var request = new RuleAssetRequest(RuleAssetParent.Unit, unit.Revision, unit.Session, 61);
            var result = assets.Inspect(request)!;
            Equal(new ClassicAssetTarget(ClassicAssetKind.Unit, 61), result.Target); Equal("Staged unit", result.Name);
            Equal(61, result.MarkerRow); Equal(unit.Files, result.Files);
            Equal(null, assets.Inspect(request with { Row = 62 })); Equal(null, assets.Inspect(request with { Choice = 1 }));
            Equal(null, assets.Inspect(request with { Parent = RuleAssetParent.Improvement }));
            UnitHostApply(units, UnitRuleEditKind.Cancel); Equal(null, assets.Inspect(request));
            var improvements = game.ImprovementRuleEditor(new(storage)); ImprovementHostApply(improvements, ImprovementRuleEditKind.Begin);
            var improvement = improvements.Inspect()!;
            request = new(RuleAssetParent.Improvement, improvement.Revision, improvement.Session, 0);
            Equal(null, assets.Inspect(request));
            foreach (int row in new[] { 1, 38, 39, 66 })
            { Equal(new ClassicAssetTarget(ClassicAssetKind.Building, row - 1), assets.Inspect(request with { Row = row })!.Target); }
            for (int choice = 0; choice < 9; choice++)
            { Equal(ClassicAssetRouting.ImprovementMiscellaneous(choice), assets.Inspect(request with { Action = RuleAssetAction.Miscellaneous, Choice = choice })!.Target); }
            Equal(null, assets.Inspect(request with { Action = RuleAssetAction.Miscellaneous, Choice = 9 }));
            Equal(null, assets.Inspect(request with { Row = 67 })); Equal(0, storage.Calls.Count);
            ImprovementHostApply(improvements, ImprovementRuleEditKind.Cancel); Equal(null, assets.Inspect(request));
        });
    }

    private static void RuleAssetTerrainSource()
    {
        foreach (bool ordinary in new[] { false, true }) WithTerrainRuleOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var storage = new RuleExportStorage();
            var rules = game.TerrainRuleEditor(new(storage)); TerrainHostApply(rules, TerrainRuleEditKind.Begin);
            var assets = game.RuleAssets(); var view = rules.Inspect()!;
            var request = new RuleAssetRequest(RuleAssetParent.Terrain, view.Revision, view.Session, 0);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            for (int row = 0; row < 33; row++)
            {
                var result = assets.Inspect(request with { Row = row });
                if (row is 13 or 24) { Equal(null, result); }
                else { Equal(ClassicAssetRouting.Terrain(row), result!.Target); Equal(row, result.MarkerRow); }
            }
            foreach (int row in new[] { 3, 4, 5 })
                for (int choice = 0; choice <= 16; choice++)
                {
                    var selection = assets.Inspect(request with { Row = row, Choice = choice });
                    Equal(ClassicAssetRouting.Terrain(row, choice), selection!.Target);
                }
            foreach (var (action, count) in new[] { (RuleAssetAction.River, 20), (RuleAssetAction.Coast, 32), (RuleAssetAction.Miscellaneous, 24) })
            {
                for (int choice = 0; choice < count; choice++)
                { Equal(true, assets.Inspect(request with { Action = action, Choice = choice }) is not null); }
                Equal(null, assets.Inspect(request with { Action = action, Choice = -1 }));
                Equal(null, assets.Inspect(request with { Action = action, Choice = count }));
            }
            Equal(null, assets.Inspect(request with { Row = 14, Choice = 1 }));
            Equal(view.Revision, rules.Inspect()!.Revision); Equal(random, runtime.GameplayRandom.Capture());
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(0, storage.Calls.Count);
            TerrainHostApply(rules, TerrainRuleEditKind.Cancel); Equal(null, assets.Inspect(request));
        });
    }

    private static void RuleAssetCallbackAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, _, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var storage = new RuleExportStorage();
            var rules = game.UnitRuleEditor(new(storage, storage)); UnitHostApply(rules, UnitRuleEditKind.Begin); StageSoundUnit(rules);
            var assets = game.RuleAssets(); var view = rules.Inspect()!;
            var request = new RuleAssetRequest(RuleAssetParent.Unit, view.Revision, view.Session, 29);
            int callbacks = 0;
            void Check() { callbacks++; Equal(null, assets.Inspect(request)); }
            var sounds = game.UnitSoundEditor(new(new SoundHostStorage(storage, Check), _ => { Check(); return true; }));
            Equal(true, assets.Inspect(request) is not null);
            Equal(true, sounds.Apply(SoundEdit(sounds)).Exported); Equal(2, callbacks);
            Equal(null, assets.Inspect(request));
            Equal(true, assets.Inspect(request with { Revision = rules.Inspect()!.Revision }) is not null);
            UnitHostApply(rules, UnitRuleEditKind.Cancel);
        });
    }
}
