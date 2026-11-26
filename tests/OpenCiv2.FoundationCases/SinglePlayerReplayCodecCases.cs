using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Authored codec metadata, not a desktop initialization/capture profile.
    private static SinglePlayerReplayInitialization CodecInitialization() => new("authored-owner/1", ReplayScript,
        new([new("rules", 17, ReplayInitialization)]), new([new("seed", new CommandValue.Text("18446744073709551615"))]));

    private static string ReplayOwnerInitialization => SinglePlayerReplayCodec.InitializationSha256(CodecInitialization());

    private static SinglePlayerReplayTape RoundTripOwnerTape(SinglePlayerReplayTape tape)
    {
        var initialization = CodecInitialization();
        var decoded = SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(new(initialization, tape)));
        Equal(tape, decoded.Tape); Equal(initialization, decoded.Initialization);
        return decoded.Tape;
    }

    private static SinglePlayerReplayDocument CodecDocument(params SinglePlayerReplayInput[] inputs)
    {
        var initialization = CodecInitialization();
        var boundary = new SinglePlayerReplayBoundary(ulong.MaxValue, 4, ulong.MaxValue - 1, ulong.MaxValue,
            ulong.MaxValue, ulong.MaxValue, ReplayInitialization, ReplayScript, ReplayInitialization, true, false, false, long.MaxValue);
        return new(initialization, new(SinglePlayerReplayCodec.InitializationSha256(initialization), ReplayScript,
            boundary, new(inputs.Select(input => new SinglePlayerReplayFrame(input, boundary)))));
    }

    private static void SinglePlayerReplayCodecValues()
    {
        var controller = new ControllerId(ulong.MaxValue);
        const string unusual = "\0\ud800\udc00\udfff";
        var arguments = new OwnedList<NamedValue>([
            new("same", new CommandValue.Integer(int.MinValue)), new("same", new CommandValue.Boolean(true)),
            new(unusual, new CommandValue.Text(unusual)), new("civ", new CommandValue.Civilization(new(byte.MaxValue))),
            new("unit", new CommandValue.Unit(new(new(ushort.MaxValue), new(uint.MaxValue)))),
            new("city", new CommandValue.City(new(new(ushort.MaxValue), new(0))))]);
        var steps = new LocalReplayStep[] {
            new LocalReplayStep.Submit(ControllerKind.Automation, new(unusual, arguments), new(ulong.MaxValue), CommandStatus.Rejected, unusual),
            new LocalReplayStep.Reply(ControllerKind.Frontend, new(0), int.MinValue, new(false, unusual)),
            new LocalReplayStep.TextReply(ControllerKind.Scripted, new(ulong.MaxValue), int.MaxValue, unusual, new(true, "ok")),
            new LocalReplayStep.Cancel(ControllerKind.Automation, new(0), new(false, "missing")),
            new LocalReplayStep.Advance(new(ulong.MaxValue), CommandStatus.Completed, "done", new(ulong.MaxValue), int.MaxValue),
            new LocalReplayStep.Advance(new(1), CommandStatus.Cancelled, "cancel", null, 0),
            new LocalReplayStep.Timeout(new(ulong.MaxValue)), new LocalReplayStep.Retire(new(ulong.MaxValue)) };
        var inputs = steps.Select((step, i) => (SinglePlayerReplayInput)new SinglePlayerReplayInput.Command(i < 4 ? controller : null, step)).ToList();
        inputs.Add(new SinglePlayerReplayInput.Bind(controller, ControllerKind.Automation));
        inputs.Add(new SinglePlayerReplayInput.Revoke(controller));
        inputs.Add(new SinglePlayerReplayInput.Save("../opaque-not-opened.SAV", ReplaySaveStatus.Output, null));
        inputs.Add(new SinglePlayerReplayInput.Save(unusual, ReplaySaveStatus.Success, ReplayInitialization));
        inputs.Add(new SinglePlayerReplayInput.Stop());
        var document = CodecDocument(inputs.ToArray());
        byte[] bytes = SinglePlayerReplayCodec.Encode(document);
        Equal(document, SinglePlayerReplayCodec.Decode(bytes));
        BytesEqual(bytes, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes)));
        // Literal format prefix, version and little-endian length; not a classic save or JSON envelope.
        BytesEqual("OC2REPLY"u8.ToArray(), bytes[..8]); Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
    }

    private static void SinglePlayerReplayCodecManifest()
    {
        var document = CodecDocument(new SinglePlayerReplayInput.Stop());
        var initial = document.Initialization with
        {
            Files = new([new("z", 0, ReplayScript), new("a", long.MaxValue, ReplayInitialization)]),
            Parameters = new([new("z", new CommandValue.Boolean(false)), new("a", new CommandValue.Integer(-1))])
        };
        var sorted = initial with { Files = new(initial.Files.Reverse()), Parameters = new(initial.Parameters.Reverse()) };
        Equal(SinglePlayerReplayCodec.InitializationSha256(initial), SinglePlayerReplayCodec.InitializationSha256(sorted));
        foreach (var changed in new[] {
            initial with { Profile = "authored-owner/2" }, initial with { EngineSha256 = ReplayInitialization },
            initial with { Files = new([new("z", 1, ReplayScript), initial.Files[1]]) },
            initial with { Files = new([new("z", 0, ReplayInitialization), initial.Files[1]]) },
            initial with { Parameters = new([new("seed", new CommandValue.Text("0"))]) } })
            Equal(false, SinglePlayerReplayCodec.InitializationSha256(initial) == SinglePlayerReplayCodec.InitializationSha256(changed));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with { Initialization = initial }));
        foreach (var invalid in new[] {
            initial with { Profile = "unversioned" }, initial with { Profile = "owner/01" },
            initial with { Files = new([initial.Files[0], initial.Files[0]]) },
            initial with { Files = new([new("bad", -1, ReplayScript)]) },
            initial with { Parameters = new([initial.Parameters[0], initial.Parameters[0]]) },
            initial with { Parameters = new([new("unit", new CommandValue.Unit(new(new(0), new(1))))]) },
            initial with { EngineSha256 = ReplayScript.ToUpperInvariant() } })
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.InitializationSha256(invalid));
        var rebound = document with { Initialization = initial, Tape = document.Tape with { InitializationSha256 = SinglePlayerReplayCodec.InitializationSha256(initial) } };
        Equal(sorted, SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(rebound)).Initialization);
    }

    private static void SinglePlayerReplayCodecMalformed()
    {
        byte[] valid = SinglePlayerReplayCodec.Encode(CodecDocument(new SinglePlayerReplayInput.Stop()));
        static byte[] Rehash(byte[] value) { SHA256.HashData(value.AsSpan(0, value.Length - 32)).CopyTo(value, value.Length - 32); return value; }
        void Reject(byte[] value) => Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(value));
        for (int length = 0; length < valid.Length; ++length)
        {
            Reject(valid[..length]);
            if (length >= 48) Reject(Rehash(valid[..length]));
        }
        var changed = (byte[])valid.Clone(); changed[10] = 1; Reject(Rehash(changed));
        changed = (byte[])valid.Clone(); changed[0] ^= 1; Reject(Rehash(changed));
        changed = (byte[])valid.Clone(); changed[20] ^= 1; Reject(changed);
        changed = new byte[valid.Length + 1]; valid.AsSpan(0, valid.Length - 32).CopyTo(changed); Reject(Rehash(changed));
        int manifestLength = BinaryPrimitives.ReadInt32LittleEndian(valid.AsSpan(12));
        int tapeStart = 16 + manifestLength;
        int frameCount = tapeStart + 64 + 148;
        changed = (byte[])valid.Clone(); BinaryPrimitives.WriteInt32LittleEndian(changed.AsSpan(frameCount), 65537); Reject(Rehash(changed));
        changed = (byte[])valid.Clone(); changed[frameCount + 4] = 255; Reject(Rehash(changed));
        changed = (byte[])valid.Clone(); changed[tapeStart + 64 + 137] = 2; Reject(Rehash(changed));
        changed = (byte[])valid.Clone(); changed[tapeStart] ^= 1; Reject(Rehash(changed));
        changed = (byte[])valid.Clone(); BinaryPrimitives.WriteInt32LittleEndian(changed.AsSpan(16), int.MaxValue); Reject(Rehash(changed));
        byte[] bind = SinglePlayerReplayCodec.Encode(CodecDocument(new SinglePlayerReplayInput.Bind(new(1), ControllerKind.Frontend)));
        bind[frameCount + 4 + 1 + 8] = 255; Reject(Rehash(bind));
        byte[] reply = SinglePlayerReplayCodec.Encode(CodecDocument(new SinglePlayerReplayInput.Command(new(1),
            new LocalReplayStep.Reply(ControllerKind.Frontend, new(0), 0, new(false, "missing")))));
        reply[frameCount + 4 + 1] = 2; Reject(Rehash(reply));
        foreach (var input in new SinglePlayerReplayInput[] {
            new SinglePlayerReplayInput.Bind(new(0), ControllerKind.Automation),
            new SinglePlayerReplayInput.Bind(new(1), (ControllerKind)255),
            new SinglePlayerReplayInput.Command(null, new LocalReplayStep.Save(ReplayScript)),
            new SinglePlayerReplayInput.Command(new(1), new LocalReplayStep.Retire(new(1))),
            new SinglePlayerReplayInput.Command(null, new LocalReplayStep.Cancel(ControllerKind.Frontend, new(1), new(false, "bad"))),
            new SinglePlayerReplayInput.Save("x", (ReplaySaveStatus)255, null) })
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(CodecDocument(input)));
    }

    private static void SinglePlayerReplayCodecBounds()
    {
        var maximumText = new string('x', SinglePlayerReplayCodec.MaximumText);
        var input = new SinglePlayerReplayInput.Command(new(1), new LocalReplayStep.TextReply(ControllerKind.Frontend,
            new(0), -1, maximumText, new(false, "rejected")));
        var document = CodecDocument(Enumerable.Repeat<SinglePlayerReplayInput>(input, 129).ToArray());
        byte[] bytes = SinglePlayerReplayCodec.Encode(document);
        Equal(true, bytes.Length > 16 * 1024 * 1024); // Not limited by the small JSON content parser.
        Equal(document, SinglePlayerReplayCodec.Decode(bytes));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(CodecDocument(input with
        {
            Step = ((LocalReplayStep.TextReply)input.Step) with { Text = maximumText + "x" }
        })));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(CodecDocument(Enumerable.Repeat<SinglePlayerReplayInput>(input, 512).ToArray())));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(CodecDocument(Enumerable.Repeat<SinglePlayerReplayInput>(new SinglePlayerReplayInput.Stop(), 65537).ToArray())));
        // Compact valid-shaped wire values must still obey the retained-object budget.
        var arguments = new OwnedList<NamedValue>(Enumerable.Repeat(new NamedValue("", new CommandValue.Integer(0)), 256));
        var submitted = new SinglePlayerReplayInput.Command(new(1), new LocalReplayStep.Submit(ControllerKind.Frontend,
            new("", arguments), new(1), CommandStatus.Rejected, ""));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(CodecDocument(Enumerable.Repeat<SinglePlayerReplayInput>(submitted, 2000).ToArray())));
        byte[] single = SinglePlayerReplayCodec.Encode(CodecDocument(submitted));
        int start = 16 + BinaryPrimitives.ReadInt32LittleEndian(single.AsSpan(12)) + 64 + 148 + 4;
        int frameLength = single.Length - 32 - start;
        var inflated = new byte[start + frameLength * 2000 + 32];
        single.AsSpan(0, start).CopyTo(inflated);
        BinaryPrimitives.WriteInt32LittleEndian(inflated.AsSpan(start - 4), 2000);
        for (int i = 0; i < 2000; ++i) single.AsSpan(start, frameLength).CopyTo(inflated.AsSpan(start + i * frameLength));
        SHA256.HashData(inflated.AsSpan(0, inflated.Length - 32)).CopyTo(inflated, inflated.Length - 32);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(inflated));
        var invalid = document.Initialization with { Parameters = new(Enumerable.Range(0, 33).Select(i => new NamedValue("p" + i, new CommandValue.Text(maximumText)))) };
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.InitializationSha256(invalid));
    }
}
