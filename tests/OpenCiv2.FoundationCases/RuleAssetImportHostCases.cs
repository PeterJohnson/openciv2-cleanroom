using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static ClassicAssetArchive InitialRuleAssets() => new(new[] { ClassicAssetKind.Technology, ClassicAssetKind.Terrain,
        ClassicAssetKind.TerrainOverlay, ClassicAssetKind.Unit, ClassicAssetKind.City }.Select(kind =>
        new ClassicAssetSnapshot(ClassicAssetFamily.Load(kind, SolidAssetSheet(13)), new uint[256])));

    // Actual staged parent sessions, including a technology whose selected cell differs from its row.
    private static (Func<RuleAssetRequest> Current, Action Cancel) OpenAssetParent(SinglePlayerGame game, RuleAssetParent parent)
    {
        var storage = new RuleExportStorage();
        switch (parent)
        {
            case RuleAssetParent.Advance:
                var advances = game.AdvanceRuleEditor(new(storage)); RuleHostApply(advances, AdvanceRuleEditKind.Begin);
                RuleHostApply(advances, AdvanceRuleEditKind.Fields, 0, advances.Inspect()!.Rows[0].Fields with { Category = 4, Epoch = 3 });
                return (() => new(parent, advances.Inspect()!.Revision, advances.Inspect()!.Session, 0), () => RuleHostApply(advances, AdvanceRuleEditKind.Cancel));
            case RuleAssetParent.Improvement:
                var improvements = game.ImprovementRuleEditor(new(storage)); ImprovementHostApply(improvements, ImprovementRuleEditKind.Begin);
                return (() => new(parent, improvements.Inspect()!.Revision, improvements.Inspect()!.Session, 1), () => ImprovementHostApply(improvements, ImprovementRuleEditKind.Cancel));
            case RuleAssetParent.Terrain:
                var terrains = game.TerrainRuleEditor(new(storage)); TerrainHostApply(terrains, TerrainRuleEditKind.Begin);
                return (() => new(parent, terrains.Inspect()!.Revision, terrains.Inspect()!.Session, 0), () => TerrainHostApply(terrains, TerrainRuleEditKind.Cancel));
            case RuleAssetParent.Unit:
                var units = game.UnitRuleEditor(new(storage, storage)); UnitHostApply(units, UnitRuleEditKind.Begin);
                return (() => new(parent, units.Inspect()!.Revision, units.Inspect()!.Session, 0), () => UnitHostApply(units, UnitRuleEditKind.Cancel));
            default: throw new ArgumentOutOfRangeException(nameof(parent));
        }
    }
    private static RuleAssetImportEdit RuleAssetEdit(IRuleAssetImporter port, RuleAssetRequest request, byte color = 42)
        => new(request, "chosen\\" + ClassicAssetLayout.SheetName(port.Inspect(request)!.Target.Kind) + ".BMP", new(SolidAssetSheet(color).EncodeBmp()), true);

    private static void RuleAssetHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithTerrainRuleOwner(ordinary, (game, runtime, _) =>
        {
            var live = InitialRuleAssets(); int reads = 0;
            var port = game.RuleAssetImporter(new(_ => { reads++; return live; }, next => live = next));
            Equal("stale_editor", port.Apply(new(new(RuleAssetParent.Advance, 0, 0, 0), "", null, true)).Receipt.Code);
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            foreach (var parent in Enum.GetValues<RuleAssetParent>().Where(parent => parent != RuleAssetParent.City))
            {
                var (current, cancel) = OpenAssetParent(game, parent); var request = current(); var edit = RuleAssetEdit(port, request);
                foreach (var (bad, code) in new (RuleAssetImportEdit, string)[] {
                    (edit with { Request = request with { Session = request.Session + 1 } }, "stale_editor"),
                    (edit with { Request = request with { Revision = request.Revision - 1 } }, "stale_target"),
                    (edit with { Request = request with { Parent = (RuleAssetParent)999 } }, "stale_editor"),
                    (edit with { Request = request with { Action = (RuleAssetAction)(-1) } }, "stale_editor"),
                    (edit with { Confirmed = false }, "cancelled"), (edit with { Image = null }, "invalid_image"),
                    (edit with { Path = "CITIES.BMP" }, "invalid_image") })
                { int count = reads; Equal(code, port.Apply(bad).Receipt.Code); Equal(count, reads); }
                var old = live; var selected = port.Inspect(request)!;
                if (parent == RuleAssetParent.Advance) { Equal(new ClassicAssetTarget(ClassicAssetKind.Technology, 19), selected.Target); }
                Import(request);
                if (parent == RuleAssetParent.Improvement)
                {
                    var cursor = current() with { Action = RuleAssetAction.Miscellaneous };
                    int count = reads; Equal("asset_unavailable", port.Apply(RuleAssetEdit(port, cursor)).Receipt.Code); Equal(count, reads);
                    Import(current() with { Action = RuleAssetAction.Miscellaneous, Choice = 1 });
                }
                if (parent == RuleAssetParent.Terrain)
                {
                    Equal(null, port.Inspect(current() with { Row = 4, Choice = 1 }));
                    Equal(null, port.Inspect(current() with { Row = 5, Choice = 16 }));
                    Import(current() with { Action = RuleAssetAction.Miscellaneous });
                    Import(current() with { Action = RuleAssetAction.River });
                    Import(current() with { Action = RuleAssetAction.Coast });
                }
                Equal("stale_target", port.Apply(edit).Receipt.Code);
                var accepted = live; cancel(); Equal(accepted.Identity, live.Identity); Equal(null, port.Inspect(current()));
                Equal(true, ReferenceEquals(old.Family("CITIES"), live.Family("CITIES")));

                void Import(RuleAssetRequest target)
                {
                    var selection = port.Inspect(target)!; var kind = selection.Target.Kind;
                    string sheet = ClassicAssetLayout.SheetName(kind); var prior = live;
                    Equal(ClassicAssetLayout.BulkCells(kind).Count(), port.Apply(RuleAssetEdit(port, target)).Imported);
                    foreach (int cell in ClassicAssetLayout.BulkCells(kind))
                    { Equal((byte)42, live.Family(sheet)!.OpenFamily().Sprite(kind, cell).Pixel(0, 0)); }
                    foreach (var other in Enum.GetValues<ClassicAssetKind>().Where(k => k != kind && ClassicAssetLayout.SheetName(k) == sheet))
                    {
                        // Other kinds in the same sheet retain their exact accepted sprites.
                        foreach (int cell in ClassicAssetLayout.BulkCells(other))
                        { Equal(true, ReferenceEquals(prior.Family(sheet)!.OpenFamily().Sprite(other, cell), live.Family(sheet)!.OpenFamily().Sprite(other, cell))); }
                    }
                }
            }
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
        });
    }
    private static void RuleAssetHostFailures()
    {
        foreach (var parent in Enum.GetValues<RuleAssetParent>().Where(parent => parent != RuleAssetParent.City)) WithTerrainRuleOwner(true, (game, _, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var (current, cancel) = OpenAssetParent(game, parent);
            var live = InitialRuleAssets(); var old = live; int phase = 0; IRuleAssetImporter? port = null;
            void Reentry()
            {
                Equal(null, port!.Inspect(current())); Throws<InvalidOperationException>(cancel);
                Throws<InvalidOperationException>(() => port.Apply(new(current(), "", null, true)));
                var units = game.UnitAssetImporter(new(_ => live, _ => { }));
                Throws<InvalidOperationException>(() => units.Apply(new(0, 0, 0, "", null, true)));
            }
            port = game.RuleAssetImporter(new(_ =>
            {
                Reentry();
                if (phase == 0) { throw new IOException("missing"); }
                if (phase == 1) { return new([]); }
                return live;
            }, next => { Reentry(); if (phase == 2) { throw new InvalidOperationException("publish"); } live = next; }));
            var edit = RuleAssetEdit(port, current());
            Equal("asset_source_failed", port.Apply(edit).Receipt.Code); Equal(old, live);
            phase = 1; Equal("asset_source_failed", port.Apply(edit).Receipt.Code); Equal(old, live);
            phase = 2; Throws<InvalidOperationException>(() => port.Apply(edit)); Equal(old, live);
            phase = 3; Equal("invalid_image", port.Apply(edit with { Image = new([0, 1]) }).Receipt.Code); Equal(old, live);
            Equal(true, port.Apply(edit).Receipt.Accepted); cancel(); Equal(true, game.Editor.Status.Available);
        });
    }
    private static void RuleAssetHostReplay()
    {
        using var fixture = new GeneratedOwnerFixture(); using var game = fixture.Start()!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var live = InitialRuleAssets(); var port = game.RuleAssetImporter(new(_ => live, next => live = next));
        foreach (var parent in Enum.GetValues<RuleAssetParent>().Where(parent => parent != RuleAssetParent.City))
        {
            var (current, cancel) = OpenAssetParent(game, parent); var edit = RuleAssetEdit(port, current());
            Equal("cancelled", port.Apply(edit with { Confirmed = false }).Receipt.Code);
            Equal(true, port.Apply(edit).Receipt.Accepted); cancel();
        }
        var tape = RoundTripOwnerTape(recorder.Capture()); var outputs = new List<AssetArchivePublication>();
        using var next = new GeneratedOwnerFixture(); using var restored = next.Start(999)!;
        SinglePlayerReplay.Run(tape, restored, ReplayOwnerInitialization, _ => next.Storage, ruleAssetPublished: outputs.Add);
        Equal(4, outputs.Count); Equal(live.Identity, ClassicAssetArchiveCodec.Decode(outputs[^1].Archive.ToArray()).Identity);
        int index = Array.FindIndex(tape.Frames.ToArray(), f => f.Input is SinglePlayerReplayInput.RuleAssetImport { Result.Receipt.Accepted: true });
        var original = (SinglePlayerReplayInput.RuleAssetImport)tape.Frames[index].Input;
        foreach (var changed in new[] {
            original with { Target = new(ClassicAssetKind.Technology, 0) }, original with { Target = null },
            original with { WorldSha256 = ReplayScript }, original with { DraftSha256 = ReplayScript },
            original with { PublishedSha256 = ReplayScript }, original with { Source = null }, original with { Source = new(false, null) },
            original with { Result = new(new(true, ""), 19) }, original with { Edit = original.Edit with { Confirmed = false } },
            original with { Edit = original.Edit with { Image = new(SolidAssetSheet(77).EncodeBmp()) } } })
        {
            var frames = tape.Frames.ToArray(); frames[index] = frames[index] with { Input = changed };
            using var target = new GeneratedOwnerFixture(); using var replayed = target.Start(999)!;
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { Frames = new(frames) }, replayed, ReplayOwnerInitialization, _ => target.Storage));
        }
    }
    private static void RuleAssetHostNativeReplay()
    {
        foreach (bool fail in new[] { false, true }) WithTribeRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); using var recording = BeginFixtureNativeReplay(game);
            var live = InitialRuleAssets(); var port = game.RuleAssetImporter(new(_ => fail ? throw new IOException("missing") : live, next => live = next));
            foreach (var parent in Enum.GetValues<RuleAssetParent>().Where(parent => parent != RuleAssetParent.City))
            {
                var (current, cancel) = OpenAssetParent(game, parent);
                Equal(!fail, port.Apply(RuleAssetEdit(port, current())).Receipt.Accepted); cancel();
            }
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal(30u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(document.Replay).AsSpan(8)));
            using var next = new LoadedOwnerFixture(); var outputs = new List<AssetArchivePublication>();
            using var restored = NativeScenarioReplay.Run(document, ReplayInitialization, ReplayScript, NativeOwnerRestoreServices(next), _ => { }, _ => { },
                NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray()).Authorizations, ReplayBindings(document), ruleAssetPublished: outputs.Add);
            SameNativeReplayWorld(runtime, next.Candidate!); Equal(fail ? 0 : 4, outputs.Count);
        });
    }
    private static void RuleAssetHostCodec()
    {
        var source = new AssetArchiveRead(true, new(ClassicAssetArchiveCodec.Encode(InitialRuleAssets())));
        var input = new SinglePlayerReplayInput.RuleAssetImport(new(new((RuleAssetParent)999, 2, 3, -1, (RuleAssetAction)(-1), 700), "ICONS.BMP", new([0, 255]), true),
            new(ClassicAssetKind.Technology, 19), new(new(false, "invalid_image")), source, null, ReplayScript, ReplayScript);
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(30u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes)); BytesEqual(bytes, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes)));
        byte[] body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 29);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        foreach (var changed in new[] { input with { Source = new(false, source.Archive) }, input with { Source = new(true, new([1, 2])) },
            input with { Target = null }, input with { Target = new((ClassicAssetKind)999, 0) }, input with { Target = new(ClassicAssetKind.Technology, 20) },
            input with { Source = new(true, new(ClassicAssetArchiveCodec.Encode(InitialUnitAssets()))) } })
        { Throws<InvalidDataException>(() => SinglePlayerReplayCodec.RuleAssetInputCost(changed)); }
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.RuleAssetInputCost(input with { Edit = input.Edit with { Image = new(new byte[ClassicAssetImport.MaximumBytes + 1]) } }));
    }
    private static void RuleAssetHostBudget()
    {
        using var fixture = new GeneratedOwnerFixture(); using var game = fixture.Start()!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, maximumBytes: 65536);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var (current, cancel) = OpenAssetParent(game, RuleAssetParent.Advance);
        var live = InitialRuleAssets(); var port = game.RuleAssetImporter(new(_ => live, next => live = next));
        Equal(true, port.Apply(RuleAssetEdit(port, current())).Receipt.Accepted); cancel();
        Equal((byte)42, live.Family("ICONS")!.OpenFamily().Sprite(ClassicAssetKind.Technology, 19).Pixel(0, 0));
        Throws<InvalidOperationException>(() => recorder.Capture()); Equal(true, game.Editor.Status.Available);
        (current, cancel) = OpenAssetParent(game, RuleAssetParent.Unit);
        var cities = ClassicAssetFamily.Load(ClassicAssetKind.City, SolidAssetSheet());
        foreach (var kind in new[] { ClassicAssetKind.City, ClassicAssetKind.CityMiscellaneous, ClassicAssetKind.Flag })
        { foreach (int cell in ClassicAssetLayout.BulkCells(kind)) { cities.Replace(kind, cell, SolidAsset(13)); } }
        for (int i = 0; i < 27; i++) { cities.Replace(ClassicAssetKind.City, i, SolidAsset(13, 640, 480)); }
        var units = ClassicAssetFamily.Load(ClassicAssetKind.Unit, SolidAssetSheet());
        for (int i = 0; i < 63; i++) { units.Replace(ClassicAssetKind.Unit, i, SolidAsset(13)); }
        live = new([new(cities, new uint[256]), new(units, new uint[256])]); var before = live;
        Equal("asset_resource_limit", port.Apply(RuleAssetEdit(port, current())).Receipt.Code);
        Equal(true, ReferenceEquals(before, live)); cancel();
    }
}
