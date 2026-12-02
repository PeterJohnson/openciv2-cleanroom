using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static ClassicAssetArchive InitialUnitAssets()
    {
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Unit, SolidAssetSheet(13));
        family.ReplaceUnitMarker(0, new(23, 12)); family.ReplaceUnitMarker(63, new(47, 14));
        uint[] palette = new uint[256]; palette[202] = 0x123456;
        return new([new(family, palette, SolidAsset(9, 64, 48)),
            new(ClassicAssetFamily.Load(ClassicAssetKind.City, SolidAssetSheet(33)), palette)]);
    }
    private static UnitAssetImportEdit AssetEdit(IUnitAssetImporter port, byte color = 42)
    {
        var view = port.Inspect(0)!;
        return new(view.Request.Revision, view.Request.Session, 0, "chosen\\UNITS.BMP",
            new(SolidAssetSheet(color).EncodeBmp()), true);
    }
    private static void UnitAssetHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithTribeRuleOwner(ordinary, (game, runtime, _) =>
        {
            var live = InitialUnitAssets(); var cities = live.Family("CITIES"); int reads = 0, publications = 0;
            var port = game.UnitAssetImporter(new(_ => { reads++; return live; }, next => { live = next; publications++; }));
            Equal(null, port.Inspect(0)); Equal("stale_editor", port.Apply(new(0, 0, 0, "", null, true)).Receipt.Code);
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var rules = game.UnitRuleEditor(new(new RuleExportStorage(), new RuleExportStorage())); UnitHostApply(rules, UnitRuleEditKind.Begin);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            var edit = AssetEdit(port);
            Equal(null, port.Inspect(-1)); Equal(null, port.Inspect(62));
            foreach (var (value, code) in new (UnitAssetImportEdit, string)[]
            {
                (edit with { Session = edit.Session + 1 }, "stale_editor"),
                (edit with { Revision = edit.Revision - 1 }, "stale_target"),
                (edit with { Row = 62 }, "stale_editor"), (edit with { Confirmed = false }, "cancelled"),
                (edit with { Image = null }, "invalid_image"), (edit with { Path = "CITIES.BMP" }, "invalid_image")
            }) { Equal(code, port.Apply(value).Receipt.Code); }
            Equal(0, reads); Equal(0, publications);
            Equal("invalid_image", port.Apply(edit with { Image = new([0, 1, 2]) }).Receipt.Code);
            Equal(1, reads); Equal(0, publications);
            Equal(63, port.Apply(edit).Imported); Equal(1, publications);
            for (int i = 0; i < 63; i++) { Equal((byte)42, live.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, i).Pixel(0, 0)); }
            Equal(new ArtPoint(23, 12), live.Family("UNITS")!.OpenFamily().UnitMarker(0)); Equal(new ArtPoint(47, 14), live.Family("UNITS")!.OpenFamily().UnitMarker(63));
            Equal((byte)9, live.Family("UNITS")!.UnitBackdrop!.Pixel(0, 0));
            Equal(0x123456u, live.Family("UNITS")!.Palette[202]);
            Equal(true, ReferenceEquals(cities, live.Family("CITIES")));
            Equal("stale_target", port.Apply(edit).Receipt.Code);
            UnitHostApply(rules, UnitRuleEditKind.Cancel);
            Equal(null, port.Inspect(0)); Equal((byte)42, live.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 62).Pixel(0, 0));
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
        });
    }
    private static void UnitAssetHostFailures()
    {
        WithTribeRuleOwner(true, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var rules = game.UnitRuleEditor(new(new RuleExportStorage(), new RuleExportStorage())); UnitHostApply(rules, UnitRuleEditKind.Begin);
            var live = InitialUnitAssets(); var old = live; int phase = 0;
            IUnitAssetImporter? port = null;
            void Reentry()
            {
                Equal(null, port!.Inspect(0));
                Equal(null, game.RuleAssets().Inspect(new(RuleAssetParent.Unit, rules.Inspect()!.Revision, rules.Inspect()!.Session, 0)));
                Throws<InvalidOperationException>(() => UnitHostApply(rules, UnitRuleEditKind.Cancel));
                Throws<InvalidOperationException>(() => port.Apply(new(0, 0, 0, "", null, true)));
                var sound = game.UnitSoundEditor(new(new RuleExportStorage(), _ => true));
                Throws<InvalidOperationException>(() => sound.Apply(new(0, 0, 0, UnitSoundSlot.Attack, null)));
            }
            port = game.UnitAssetImporter(new(_ =>
            {
                Reentry();
                if (phase == 0) { throw new IOException("missing source"); }
                if (phase == 1) { return new([new(ClassicAssetFamily.Load(ClassicAssetKind.City, SolidAssetSheet()), new uint[256])]); }
                return live;
            }, next => { Reentry(); if (phase == 2) { throw new InvalidOperationException("publication failure"); } live = next; }));
            var edit = AssetEdit(port);
            Equal("asset_source_failed", port.Apply(edit).Receipt.Code); Equal(old, live);
            phase = 1; Equal("asset_source_failed", port.Apply(edit).Receipt.Code); Equal(old, live);
            phase = 2; Throws<InvalidOperationException>(() => port.Apply(edit)); Equal(old, live);
            phase = 3; Equal(true, port.Apply(edit).Receipt.Accepted);
            UnitHostApply(rules, UnitRuleEditKind.Cancel); Equal(true, game.Editor.Status.Available);
        });
    }
    private static void UnitAssetHostReplay()
    {
        using var fixture = new GeneratedOwnerFixture(); using var game = fixture.Start()!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var rules = game.UnitRuleEditor(new(new RuleExportStorage(), new RuleExportStorage())); UnitHostApply(rules, UnitRuleEditKind.Begin);
        var live = InitialUnitAssets(); var port = game.UnitAssetImporter(new(_ => live, next => live = next));
        Equal(true, port.Apply(AssetEdit(port)).Receipt.Accepted);
        Equal(true, port.Apply(AssetEdit(port, 55)).Receipt.Accepted);
        UnitHostApply(rules, UnitRuleEditKind.Cancel);
        var tape = RoundTripOwnerTape(recorder.Capture()); var outputs = new List<UnitAssetPublication>();
        using var next = new GeneratedOwnerFixture(); using var restored = next.Start(999)!;
        SinglePlayerReplay.Run(tape, restored, ReplayOwnerInitialization, _ => next.Storage, unitAssetPublished: outputs.Add);
        Equal(2, outputs.Count);
        Equal((byte)42, ClassicAssetArchiveCodec.Decode(outputs[0].Archive.ToArray()).Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 62).Pixel(0, 0));
        Equal(live.Identity, ClassicAssetArchiveCodec.Decode(outputs[1].Archive.ToArray()).Identity);
        int index = Array.FindIndex(tape.Frames.ToArray(), f => f.Input is SinglePlayerReplayInput.UnitAssetImport);
        var original = (SinglePlayerReplayInput.UnitAssetImport)tape.Frames[index].Input;
        foreach (var changed in new[]
        {
            original with { WorldSha256 = ReplayScript }, original with { DraftSha256 = ReplayScript },
            original with { PublishedSha256 = ReplayScript }, original with { Source = null },
            original with { Source = new(false, null) }, original with { Result = new(new(true, ""), 62) },
            original with { Edit = original.Edit with { Confirmed = false } },
            original with { Edit = original.Edit with { Image = new(SolidAssetSheet(77).EncodeBmp()) } }
        })
        {
            var frames = tape.Frames.ToArray(); frames[index] = frames[index] with { Input = changed };
            using var target = new GeneratedOwnerFixture(); using var replayed = target.Start(999)!;
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { Frames = new(frames) }, replayed, ReplayOwnerInitialization, _ => target.Storage));
        }
    }
    private static void UnitAssetHostNativeReplay()
    {
        foreach (bool fail in new[] { false, true }) WithTribeRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); using var recording = BeginFixtureNativeReplay(game);
            var rules = game.UnitRuleEditor(new(new RuleExportStorage(), new RuleExportStorage())); UnitHostApply(rules, UnitRuleEditKind.Begin);
            var live = InitialUnitAssets(); var port = game.UnitAssetImporter(new(_ => fail ? throw new IOException("missing") : live, next => live = next));
            Equal(!fail, port.Apply(AssetEdit(port)).Receipt.Accepted); UnitHostApply(rules, UnitRuleEditKind.Cancel);
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal(29u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(document.Replay).AsSpan(8)));
            using var next = new LoadedOwnerFixture(); var publications = new List<UnitAssetPublication>();
            using var restored = NativeScenarioReplay.Run(document, ReplayInitialization, ReplayScript, NativeOwnerRestoreServices(next), _ => { }, _ => { },
                NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray()).Authorizations, ReplayBindings(document), unitAssetPublished: publications.Add);
            SameNativeReplayWorld(runtime, next.Candidate!); Equal(fail ? 0 : 1, publications.Count);
        });
    }
    private static void UnitAssetHostCodec()
    {
        var source = new UnitAssetRead(true, new(ClassicAssetArchiveCodec.Encode(InitialUnitAssets())));
        var input = new SinglePlayerReplayInput.UnitAssetImport(new(2, 3, -1, "UNITS.BMP", new([0, 255]), true),
            new(new(false, "invalid_image")), source, null, ReplayScript, ReplayScript);
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(29u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes)); BytesEqual(bytes, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes)));
        byte[] body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 28);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        Throws<InvalidDataException>(() => SinglePlayerReplayCodec.UnitAssetInputCost(input with { Source = new(false, source.Archive) }));
        Throws<InvalidDataException>(() => SinglePlayerReplayCodec.UnitAssetInputCost(input with { Source = new(true, new([1, 2, 3])) }));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.UnitAssetInputCost(input with { Edit = input.Edit with { Image = new(new byte[ClassicAssetImport.MaximumBytes + 1]) } }));
    }
    private static void UnitAssetHostBudget()
    {
        using var fixture = new GeneratedOwnerFixture(); using var game = fixture.Start()!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, maximumBytes: 65536);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var rules = game.UnitRuleEditor(new(new RuleExportStorage(), new RuleExportStorage())); UnitHostApply(rules, UnitRuleEditKind.Begin);
        var live = InitialUnitAssets(); var port = game.UnitAssetImporter(new(_ => live, next => live = next));
        Equal(true, port.Apply(AssetEdit(port)).Receipt.Accepted); UnitHostApply(rules, UnitRuleEditKind.Cancel);
        Equal((byte)42, live.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 62).Pixel(0, 0));
        Throws<InvalidOperationException>(() => recorder.Capture()); Equal(true, game.Editor.Status.Available);
        UnitHostApply(rules, UnitRuleEditKind.Begin);
        var cities = ClassicAssetFamily.Load(ClassicAssetKind.City, SolidAssetSheet());
        foreach (var kind in new[] { ClassicAssetKind.City, ClassicAssetKind.CityMiscellaneous, ClassicAssetKind.Flag })
        {
            foreach (int cell in ClassicAssetLayout.BulkCells(kind)) { cities.Replace(kind, cell, SolidAsset(13)); }
        }
        for (int i = 0; i < 27; i++) { cities.Replace(ClassicAssetKind.City, i, SolidAsset(13, 640, 480)); }
        var units = ClassicAssetFamily.Load(ClassicAssetKind.Unit, SolidAssetSheet());
        for (int i = 0; i < 63; i++) { units.Replace(ClassicAssetKind.Unit, i, SolidAsset(13)); }
        live = new([new(cities, new uint[256]), new(units, new uint[256])]);
        var before = live;
        Equal("asset_resource_limit", port.Apply(AssetEdit(port)).Receipt.Code);
        Equal(true, ReferenceEquals(before, live));
        UnitHostApply(rules, UnitRuleEditKind.Cancel);
    }
}
