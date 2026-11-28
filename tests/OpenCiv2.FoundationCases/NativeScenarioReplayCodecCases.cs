using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void NativeReplayCodecAdmission()
    {
        var grant = new ScenarioGrant(ScenarioReadScope.All, new(["scenario.dialog", "scenario.change-money"]), new([new(new(1), new(4))]));
        var bind = new SinglePlayerReplayInput.ScenarioBind(new(3), ReplayScript, 1, grant) { TaskId = "task.test" };
        var legacy = CodecDocument(bind,
            new SinglePlayerReplayInput.ScenarioSubmit(new(3), new("unknown", new([new("text", new CommandValue.Text("世界\0\ud800"))])), new(7), CommandStatus.Rejected, "command_not_available"),
            new SinglePlayerReplayInput.ScenarioCancel(new(3), new(0), new(false, "command_not_available")),
            new SinglePlayerReplayInput.ScenarioRevoke(new(3)),
            new SinglePlayerReplayInput.Save("opaque/path", ReplaySaveStatus.Output, null));
        var boundary = legacy.Tape.Initial with { ScenarioSha256 = ReplayInitialization };
        var document = legacy with
        {
            Tape = legacy.Tape with
            {
                Initial = boundary,
                RulesSha256 = ReplayScript,
                Frames = new(legacy.Tape.Frames.Select(f => f with { After = boundary }))
            }
        };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document);
        Equal(6u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes));
        Equal(true, bytes.AsSpan().SequenceEqual(SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes))));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(legacy));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with { Tape = document.Tape with { RulesSha256 = null } }));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with
        {
            Tape = document.Tape with
            { Frames = new([document.Tape.Frames[0] with { After = legacy.Tape.Initial }]) }
        }));
        foreach (var bad in new[] {
            bind with { Controller = new(0) }, bind with { ApiVersion = 2 }, bind with { ScriptSha256 = "bad" }, bind with { TaskId = "bad task" },
            bind with { Grant = grant with { Read = (ScenarioReadScope)32 } },
            bind with { Grant = grant with { Operations = new(["repeat", "repeat"]) } },
            bind with { Grant = grant with { Recipients = new([new(new(1), new(0))]) } },
            bind with { Grant = grant with { Recipients = new([new(new(1), new(4)), new(new(1), new(5))]) } } })
        {
            var invalid = document with { Tape = document.Tape with { Frames = new([new(bad, boundary)]) } };
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(invalid));
        }
        int tag = 16 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12)) + 96 + 180 + 4 + 1;
        Equal((byte)6, bytes[tag]);
        Reject(b => b[tag] = 255);
        Reject(b => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(tag + 41), 2));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(tag + 45), 32));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(tag + 49), 65));
        void Reject(Action<byte[]> change)
        {
            var value = (byte[])bytes.Clone(); change(value);
            SHA256.HashData(value.AsSpan(0, value.Length - 32)).CopyTo(value, value.Length - 32);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(value));
        }
        var old = CodecDocument(new SinglePlayerReplayInput.Save("legacy", ReplaySaveStatus.Success, ReplayScript) { RuleContinuation = true });
        old = old with { Tape = old.Tape with { RulesSha256 = ReplayScript } };
        Equal(5u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(old).AsSpan(8)));
        Equal(old, SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(old)));
    }
}
