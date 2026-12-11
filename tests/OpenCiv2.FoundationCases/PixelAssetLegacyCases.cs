using System.Buffers.Binary;
using System.IO.Compression;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void PixelAssetLegacyReplay()
    {
        using var resource = typeof(FoundationSuite).Assembly.GetManifestResourceStream("OpenCiv2.FoundationCases.Fixtures.pixel-key-v36.oc2replay.gz")!;
        using var gzip = new GZipStream(resource, CompressionMode.Decompress);
        using var buffer = new MemoryStream(); gzip.CopyTo(buffer);
        byte[] bytes = buffer.ToArray();
        Equal("7f181ae745f8d2b31732fcd84420c049f5ba52c36fa74d61a08e28e4f7f18b1a", ContentIdentity.Sha256(bytes));
        var legacy = NativeScenarioReplayCodec.Decode(bytes);
        BytesEqual(bytes, NativeScenarioReplayCodec.Encode(legacy));
        Equal(false, legacy.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.PixelAsset>().Single().SampledKey);
        byte[] body = SinglePlayerReplayCodec.Encode(legacy.Replay)[..^32];
        Equal(36u, BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(8)));
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 37);
        var v37 = legacy with { Replay = SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)) };
        Equal(legacy.Replay, v37.Replay);

        ClassicAssetArchive? archive = null;
        using var fixture = new LoadedOwnerFixture();
        using var game = NativeScenarioReplay.Run(legacy, ReplayInitialization, ReplayScript, NativeOwnerRestoreServices(fixture), _ => { }, _ => { },
            NativeScenarioOwnerStateCodec.Decode(legacy.Owner.ToArray()).Authorizations, ReplayBindings(legacy),
            ruleAssetPublished: p => archive = ClassicAssetArchiveCodec.Decode(p.Archive.ToArray()));
        var old = archive!.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 0);
        Equal((80, 50, (byte)253, (byte)42), (old.Width, old.Height, old.Key, old.Pixel(0, 0)));
        WithReplayedNativeScenario(v37, (_, restored) => SameNativeReplayWorld(fixture.Candidate!, restored));

        using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
        var (current, close) = OpenAssetParent(game, RuleAssetParent.Unit);
        var editor = game.PixelAssetEditor(new(_ => archive, next => archive = next, new RuleExportStorage()));
        Equal(true, editor.Apply(PixelEdit(editor.Inspect(current())!, archive)).Receipt.Accepted); close();
        Equal((byte)7, archive.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 0).Key);
        var appended = recording.Capture();
        var mixed = legacy with
        {
            Replay = legacy.Replay with
            {
                Tape = legacy.Replay.Tape with
                { Frames = new(legacy.Replay.Tape.Frames.Concat(appended.Replay.Tape.Frames)) }
            }
        };
        mixed = NativeReplayRoundTrip(mixed);
        Equal(38u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(mixed.Replay).AsSpan(8)));
        Equal("False,True", string.Join(',', mixed.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.PixelAsset>().Select(p => p.SampledKey)));
        WithReplayedNativeScenario(mixed, (_, restored) => SameNativeReplayWorld(fixture.Candidate!, restored));

        var changed = legacy.Replay.Tape.Frames.Select(f => f.Input is SinglePlayerReplayInput.PixelAsset pixel
            ? f with { Input = pixel with { SampledKey = true } } : f);
        var tampered = legacy with { Replay = legacy.Replay with { Tape = legacy.Replay.Tape with { Frames = new(changed) } } };
        Throws<InvalidDataException>(() => WithReplayedNativeScenario(tampered, (_, _) => { }));
    }
}
