using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void SinglePlayerReplayCompactAudit()
    {
        static void Play(GeneratedOwnerFixture fixture, SinglePlayerGame owner)
        {
            Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
            Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.EndTurn).Status);
            Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
            Equal(CoreSaveStatus.Success, owner.SaveClassic("compact.SAV", fixture.Storage));
        }
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        Play(source, game);
        var tape = RoundTripOwnerTape(recorder.Capture());
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.AdvanceRun { Count: > 1 });
        var run = (SinglePlayerReplayInput.AdvanceRun)tape.Frames[index].Input;
        foreach (bool compact in new[] { false, true })
        {
            using var target = new GeneratedOwnerFixture(); using var repeated = target.Start(999)!;
            var bounded = repeated.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript,
                maximumFrames: tape.Frames.Count, compactAdvances: compact);
            Play(target, repeated);
            BytesEqual(source.Files["compact.SAV"], target.Files["compact.SAV"]);
            if (compact) { Equal(tape, bounded.Capture()); }
            else { Throws<InvalidOperationException>(() => bounded.Capture()); }
        }
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start(999)!)
        {
            SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Storage);
            BytesEqual(source.Files["compact.SAV"], target.Files["compact.SAV"]);
        }
        foreach (var changedRun in new[] { run with { AuditSha256 = ReplayScript }, run with { Count = run.Count - 1 }, run with { Count = run.Count + 1 } })
        {
            using var target = new GeneratedOwnerFixture(); using var replayed = target.Start(999)!;
            var changed = tape with { Frames = new(tape.Frames.Select((frame, i) => i == index ? frame with { Input = changedRun } : frame)) };
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(changed, replayed, ReplayOwnerInitialization, _ => target.Storage));
        }
        // Every intermediate result participates, even if its final boundary is unchanged.
        var after = tape.Frames[index].After;
        var step = new LocalReplayStep.Advance(new(1), CommandStatus.Pending, "", null, 0);
        string first = SinglePlayerReplayCodec.AdvanceAudit(null, null, step, after);
        foreach (var altered in new[] {
            SinglePlayerReplayCodec.AdvanceAudit(null, null, step with { Effects = 1 }, after),
            SinglePlayerReplayCodec.AdvanceAudit(null, null, step, after with { Revision = after.Revision + 1 }),
            SinglePlayerReplayCodec.AdvanceAudit(null, new(new(2, 2), null), step, after) })
            Equal(false, SinglePlayerReplayCodec.AdvanceAudit(first, null, step, after)
                == SinglePlayerReplayCodec.AdvanceAudit(altered, null, step, after));
    }

    private static void SinglePlayerReplayRunCodec()
    {
        var document = CodecDocument(new SinglePlayerReplayInput.AdvanceRun(65536, ReplayScript));
        byte[] encoded = SinglePlayerReplayCodec.Encode(document);
        Equal(3u, BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(encoded));
        int start = 16 + BinaryPrimitives.ReadInt32LittleEndian(encoded.AsSpan(12)) + 64 + 148 + 4;
        foreach (int count in new[] { -1, 0, 65537 })
        {
            var changed = (byte[])encoded.Clone();
            BinaryPrimitives.WriteInt32LittleEndian(changed.AsSpan(start + 2), count);
            SHA256.HashData(changed.AsSpan(0, changed.Length - 32)).CopyTo(changed, changed.Length - 32);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(changed));
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(CodecDocument(new SinglePlayerReplayInput.AdvanceRun(count, ReplayScript))));
        }
        var old = (byte[])encoded.Clone(); old[8] = 2;
        SHA256.HashData(old.AsSpan(0, old.Length - 32)).CopyTo(old, old.Length - 32);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(old));
        var oversized = CodecDocument(Enumerable.Repeat<SinglePlayerReplayInput>(new SinglePlayerReplayInput.AdvanceRun(65536, ReplayScript), 257).ToArray());
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(oversized));
        int frameLength = encoded.Length - 32 - start;
        var inflated = new byte[start + frameLength * 257 + 32];
        encoded.AsSpan(0, start).CopyTo(inflated);
        BinaryPrimitives.WriteInt32LittleEndian(inflated.AsSpan(start - 4), 257);
        for (int i = 0; i < 257; ++i) { encoded.AsSpan(start, frameLength).CopyTo(inflated.AsSpan(start + i * frameLength)); }
        SHA256.HashData(inflated.AsSpan(0, inflated.Length - 32)).CopyTo(inflated, inflated.Length - 32);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(inflated));
        using var target = new GeneratedOwnerFixture(); using var game = target.Start()!;
        Throws<InvalidDataException>(() => SinglePlayerReplay.Run(oversized.Tape, game, ReplayOwnerInitialization, _ => target.Storage));
        _ = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript); // Rejected before execution/attachment.
    }
}
