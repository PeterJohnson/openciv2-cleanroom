using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // OC2CMD01 field walk for the authored one-binding/one-dialog fixture, used to exercise
    // malformed semantic relationships with otherwise valid framing and integrity.
    private static Dictionary<string, int> ScenarioChoiceImageOffsets(byte[] bytes)
    {
        var input = new ByteReader(bytes); input.Take(80);
        int seats = input.I32(); input.Take(seats * 9); Equal(1, input.I32());
        var positions = new Dictionary<string, int> { ["binding"] = input.Position };
        input.U64(); SkipScenarioImageText(ref input); SkipScenarioImageText(ref input); input.U32();
        positions["active"] = input.Position; input.U8(); positions["cursor"] = input.Position; input.U64();
        positions["scope"] = input.Position; input.I32();
        int operations = input.I32(); for (int i = 0; i < operations; ++i) { SkipScenarioImageText(ref input); }
        int recipients = input.I32(); input.Take(recipients * 9);
        Equal(1, input.I32()); positions["owner"] = input.Position; input.U64(); positions["command"] = input.Position; input.U64();
        SkipScenarioImageText(ref input); Equal(2, input.I32());
        for (int i = 0; i < 2; ++i)
        {
            SkipScenarioImageText(ref input);
            switch ((ValueKind)input.U8())
            {
                case ValueKind.Text: SkipScenarioImageText(ref input); break;
                case ValueKind.Civilization: input.U8(); break;
                case ValueKind.Integer: input.I32(); break;
                default: throw new InvalidOperationException("Unexpected fixture value");
            }
        }
        positions["status"] = input.Position; input.U8(); SkipScenarioImageText(ref input);
        Equal(0, input.I32()); Equal(0, input.I32()); positions["started"] = input.Position; input.U8();
        if (input.U8() != 0)
        {
            positions["interaction"] = input.Position; input.U64(); positions["recipient"] = input.Position; input.U64();
            positions["observer"] = input.Position; input.U8();
            if (input.U8() != 0) { input.U64(); }
        }
        positions["ready-count"] = input.Position;
        if (input.I32() != 0)
        {
            positions["ready-command"] = input.Position; input.U64(); positions["input-kind"] = input.Position; input.U8();
            if (input.U8() != 0) { positions["choice"] = input.Position; input.I32(); }
            if (input.U8() != 0)
            {
                positions["source-seat"] = input.Position; input.U64(); input.U8();
                if (input.U8() != 0) { positions["source-controller"] = input.Position; input.U64(); }
                positions["source-access"] = input.Position; input.U8();
            }
        }
        return positions;
    }
    private static void SkipScenarioImageText(ref ByteReader input) => input.Take(input.I32() * 2);

    private static void ScenarioCommandCodecAdmission()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
        var seat = game.Player.Identity.Participant;
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All,
            [SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, game.Player.Identity.Observer)));
        var choice = client.Submit(ScenarioChoiceRequest(seat)); Equal(true, game.AdvanceOne());
        byte[] bytes = ScenarioCommandStateCodec.Encode(runtime.CaptureScenarioCommands()); var positions = ScenarioChoiceImageOffsets(bytes);
        void Bad(Action<byte[]> alter)
        {
            var body = bytes[..^32]; alter(body);
            Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(NativeRecordSeal(body)));
        }
        var damaged = bytes.ToArray(); damaged[20] ^= 1; Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(damaged));
        foreach (int length in new[] { 0, 7, 79, 127, bytes.Length - 1 })
        { Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(bytes.AsSpan(0, length))); }
        Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(NativeRecordSeal([.. bytes[..^32], 0])));
        Bad(body => BinaryPrimitives.WriteUInt64LittleEndian(body.AsSpan(8), 0)); // Runtime.
        Bad(body => BinaryPrimitives.WriteUInt64LittleEndian(body.AsSpan(48), choice.Correlation.Command.Value)); // Exhausted next-command ordering.
        Bad(body => BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(80), -1)); // Participant count.
        Bad(body => body[positions["active"]] = 2);
        Bad(body => body[positions["active"]] = 0); // A revoked prompt must already be withdrawn.
        Bad(body => BinaryPrimitives.WriteUInt64LittleEndian(body.AsSpan(positions["cursor"]), 0));
        Bad(body => BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(positions["scope"]), 16));
        Bad(body => BinaryPrimitives.WriteUInt64LittleEndian(body.AsSpan(positions["owner"]), 0));
        Bad(body => body[positions["status"]] = (byte)CommandStatus.Completed);
        Bad(body => body[positions["started"]] = 0);
        Bad(body => BinaryPrimitives.WriteUInt64LittleEndian(body.AsSpan(positions["interaction"]), 0));
        Bad(body => BinaryPrimitives.WriteUInt64LittleEndian(body.AsSpan(positions["recipient"]), seat.Value + 100));
        Bad(body => body[positions["observer"]] = 7);
        Bad(body => BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(positions["ready-count"]), ScenarioCommandStateCodec.MaximumCommands + 1));
        var prompt = client.Result(choice.Correlation.Command)!.Interaction!;
        Equal(true, game.Player.Reply(prompt.Id, 0).Accepted);
        bytes = ScenarioCommandStateCodec.Encode(runtime.CaptureScenarioCommands()); positions = ScenarioChoiceImageOffsets(bytes);
        Bad(body => BinaryPrimitives.WriteUInt64LittleEndian(body.AsSpan(positions["ready-command"]), 0));
        Bad(body => body[positions["input-kind"]] = (byte)OperationInputKind.Begin);
        Bad(body => body[positions["input-kind"]] = (byte)OperationInputKind.Timeout);
        Bad(body => BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(positions["choice"]), 2));
        Bad(body => BinaryPrimitives.WriteUInt64LittleEndian(body.AsSpan(positions["source-seat"]), seat.Value + 1));
        Bad(body => BinaryPrimitives.WriteUInt64LittleEndian(body.AsSpan(positions["source-controller"]), client.Identity.Controller.Value));
        Bad(body => body[positions["source-access"]] = 255);
        // Rejected files do not mutate or advance the still-running source owner.
        Equal(CommandStatus.Pending, client.Result(choice.Correlation.Command)!.Status);
        Equal(true, game.AdvanceOne()); Equal(false, game.AdvanceOne());
    }

    private static void ScenarioCommandCodecLimits()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
        for (int i = 0; i < ScenarioCommandStateCodec.MaximumBindings; ++i)
        { game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [])); }
        var saved = RoundTripScenarioCommands(runtime); Equal(ScenarioCommandStateCodec.MaximumBindings, saved.Authorizations.Count);
        game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, []));
        Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Encode(runtime.CaptureScenarioCommands()));
        Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(new byte[ScenarioCommandStateCodec.MaximumBytes + 1]));
        byte[] bytes = ScenarioCommandStateCodec.Encode(saved); var body = bytes[..^32];
        int participants = BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(80));
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(84 + participants * 9), ScenarioCommandStateCodec.MaximumBindings + 1);
        Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(NativeRecordSeal(body)));
    }

    private static void ScenarioCommandCodecQueuedMoney()
    {
        foreach (bool cancelled in new[] { false, true })
        {
            using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
            var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioMoney]));
            var request = client.Submit(ScenarioMoneyRequest(29));
            if (cancelled) { Equal(true, client.Cancel(request.Correlation.Command).Accepted); }
            var saved = RoundTripScenarioCommands(runtime);
            int statusOffset = ScenarioChoiceImageOffsets(ScenarioCommandStateCodec.Encode(saved))["status"];
            using var next = new LoadedOwnerFixture(); using var restored = StartNativeOwner(next, NativeOwnerSelection(next, [])); var target = next.Candidate!;
            int gold = target.World.Civilizations[4].Gold, expected = gold + (cancelled ? 0 : 29);
            var active = target.RestoreScenarioCommands(saved, saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch))[0];
            Equal(cancelled ? CommandStatus.Cancelled : CommandStatus.Pending, active.Result(request.Correlation.Command)!.Status);
            Equal(gold, target.World.Civilizations[4].Gold);
            Equal(true, restored.AdvanceOne()); Equal(expected, target.World.Civilizations[4].Gold); Equal(false, restored.AdvanceOne());
            var complete = RoundTripScenarioCommands(target);
            if (!cancelled)
            {
                var invalid = ScenarioCommandStateCodec.Encode(complete)[..^32]; invalid[statusOffset] = (byte)CommandStatus.Cancelled;
                Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(NativeRecordSeal(invalid)));
            }
            using var last = new LoadedOwnerFixture(); using var final = StartNativeOwner(last, NativeOwnerSelection(last, [])); var destination = last.Candidate!;
            destination.World.Civilizations[4].Gold = expected;
            var retained = destination.RestoreScenarioCommands(complete, complete.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch))[0];
            Equal(cancelled ? CommandStatus.Cancelled : CommandStatus.Completed, retained.Result(request.Correlation.Command)!.Status);
            Equal(false, final.AdvanceOne()); Equal(expected, destination.World.Civilizations[4].Gold);
            Equal(active.Result(request.Correlation.Command), retained.Result(request.Correlation.Command));
            Equal(null, final.Player.Result(request.Correlation.Command));
            final.Revoke(retained.Identity); Equal(true, destination.RetireCommand(request.Correlation.Command));
            var empty = RoundTripScenarioCommands(destination); Equal(0, empty.Authorizations.Count);
            using var cleared = new LoadedOwnerFixture(); using var clearedGame = StartNativeOwner(cleared, NativeOwnerSelection(cleared, []));
            Equal(0, cleared.Candidate!.RestoreScenarioCommands(empty, empty.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch)).Count);
            Equal(false, clearedGame.CanSaveContinuation); // Authority-used survives even empty retired history.
        }
    }
}
