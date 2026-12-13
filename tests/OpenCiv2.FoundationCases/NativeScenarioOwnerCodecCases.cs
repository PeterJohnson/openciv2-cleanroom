using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void NativeOwnerCodecReports()
    {
        using var f = new LoadedOwnerFixture();
        var settler = f.Active.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        Equal(CommandStatus.Completed, DriveOwnedGame(f.Active, f.Active.Player, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))]))).Status);
        Equal(CoreSaveStatus.Success, f.Active.SaveClassic("city-owner.SAV", f.Source.Storage));
        f.Bytes = f.Source.Files["city-owner.SAV"];
        using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        foreach (var kind in Enum.GetValues<AdvisorKind>())
        {
            Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, new(SinglePlayerSession.PrepareAdvisor,
                new([new("kind", new CommandValue.Integer((int)kind))]))).Status);
            var before = game.Player.ObserveAdvisor(kind); Equal(true, before is not null);
            var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
            using var next = new LoadedOwnerFixture();
            var result = SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(next), _ => { }, _ => { },
                saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch));
            using var restored = result.Game;
            Equal(before, restored.Player.ObserveAdvisor(kind)); SameNativeOwners(f.Candidate!, next.Candidate!);
        }
        var city = game.Player.OwnCities().Records.Single(); var target = new CityTarget(city.Slot, city.Token);
        Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, new(SinglePlayerSession.PrepareCity,
            new([new("city", new CommandValue.City(target))]))).Status);
        var cityReport = game.Player.ObserveCity(target); Equal(true, cityReport is not null);
        var cityState = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        using var cityFixture = new LoadedOwnerFixture();
        var cityRestoration = SinglePlayerGame.RestoreNativeScenarioOwner(cityState, NativeOwnerRestoreServices(cityFixture), _ => { }, _ => { },
            cityState.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch));
        using var cityOwner = cityRestoration.Game;
        Equal(cityReport, cityOwner.Player.ObserveCity(target)); SameNativeOwners(f.Candidate!, cityFixture.Candidate!);
        // OC2OWN reports have no window history. Opening a restored city explicitly
        // prepares that projection without extending or rewriting the legacy record.
        Equal(null, cityOwner.Player.ObserveCityDetails(target));
        Equal(CommandStatus.Completed, DriveOwnedGame(cityOwner, cityOwner.Player, new(SinglePlayerSession.PrepareCity,
            new([new("city", new CommandValue.City(target))]))).Status);
        Equal(game.Player.ObserveCityDetails(target), cityOwner.Player.ObserveCityDetails(target));
        Equal(5, cityOwner.Player.ObserveCityDetails(target)!.Mood.Count);
    }
    private static byte[] NativeOwnerBlock(byte[] bytes, int index)
    {
        int offset = 8;
        for (int i = 0; i < index; ++i) { offset += 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset)); }
        return bytes.AsSpan(offset + 4, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset))).ToArray();
    }
    private static void NativeOwnerPendingCodecAdmission()
    {
        foreach (bool accepted in new[] { false, true })
        {
            using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
            var extra = game.Bind(ControllerKind.Automation); var runtime = f.Candidate!;
            var command = SuspendNativeRoundEvent(f, game, EventTrigger.Turn);
            Equal(false, game.CanCaptureNativeScenarioOwner); Throws<InvalidOperationException>(() => game.CaptureNativeScenarioOwner());
            if (accepted) { Equal(true, extra.Reply(game.Player.Result(command)!.Interaction!.Id, 0).Accepted); }
            game.Revoke(extra.Identity); Equal(true, game.CanCaptureNativeScenarioOwner);
            using (runtime.PinWorld()) { Equal(false, game.CanCaptureNativeScenarioOwner); }
            var saved = game.CaptureNativeScenarioOwner(); var bytes = NativeScenarioOwnerStateCodec.Encode(saved);
            int text = LastString("Checkpoint event 世界");
            Equal(2, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(text - 4)));
            Equal(game.Player.Identity.Observer.Value, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(text - 8)));
            Equal((byte)1, bytes[text - 9]); Equal((byte)1, bytes[text - 10]);
            Reject(b => b[7] = (byte)'1'); // A v2 image cannot masquerade as settled v1 input.
            Reject(b => b[^33] = 1); // Completion publication while the text is pending.
            Reject(b => b[text - 10] = 99); // Unknown dispatch phase.
            Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(text - 8), 1)); // Foreign text recipient.
            if (!accepted) { Reject(b => b[text + 4] ^= 1); } // Prepared text must match the live prompt.
            int call = LastString("native-owner/attempt/0/selected/play/round/0");
            Reject(b => b[call + 4] ^= 1); // Saved invocation cannot select a different round.
            int round = call - 21;
            Equal((byte)1, bytes[round]);
            if (accepted)
            {
                Equal((byte)1, bytes[round - 35]); Equal((byte)OperationInputKind.Choice, bytes[round - 34]);
                Reject(b => b[round - 34] = (byte)OperationInputKind.Timeout);
                Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(round - 27), 1));
            }
            else { Equal((byte)0, bytes[round - 1]); }
            byte[] corrupt = (byte[])bytes.Clone(); corrupt[text + 4] ^= 1;
            Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(corrupt));
            Equal(true, bytes.AsSpan().SequenceEqual(NativeScenarioOwnerStateCodec.Encode(saved)));
            WithRestoredNativeOwnerState(NativeScenarioOwnerStateCodec.Decode(bytes), (restoration, _) =>
            {
                Equal(game.Player.Result(command), restoration.Game.Player.Result(command));
                if (accepted)
                {
                    while (!restoration.Game.Player.Result(command)!.Status.Terminal())
                    { Equal(true, restoration.Game.AdvanceOne()); }
                    Equal(CommandStatus.Completed, restoration.Game.Player.Result(command)!.Status);
                }
            });
            runtime.World.Events.Collection.Reset(); Equal(false, game.CanCaptureNativeScenarioOwner);
            Throws<InvalidOperationException>(() => game.CaptureNativeScenarioOwner());
            int LastString(string value)
            {
                var encoded = new byte[4 + 2 * value.Length]; BinaryPrimitives.WriteInt32LittleEndian(encoded, value.Length);
                for (int i = 0; i < value.Length; ++i) { BinaryPrimitives.WriteUInt16LittleEndian(encoded.AsSpan(4 + i * 2), value[i]); }
                int found = bytes.AsSpan(0, bytes.Length - 32).LastIndexOf(encoded); Equal(true, found >= 0); return found;
            }
            void Reject(Action<byte[]> edit)
            {
                var invalid = (byte[])bytes.Clone(); edit(invalid);
                SHA256.HashData(invalid.AsSpan(0, invalid.Length - 32)).CopyTo(invalid, invalid.Length - 32);
                Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(invalid));
            }
        }
    }
    private static void NativeOwnerCodecAdmission()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var state = game.CaptureNativeScenarioOwner(); var bytes = NativeScenarioOwnerStateCodec.Encode(state);
        Equal("OC2OWN01", System.Text.Encoding.ASCII.GetString(bytes.AsSpan(0, 8)));
        int metadata = 8;
        for (int i = 0; i < 5; ++i) { metadata += 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(metadata)); }
        metadata += 4;
        // Fixed v1 prefixes: owner and frontend presence, four u64 IDs, observer u8,
        // kind/access i32, counters presence and six u64 counters, then command count.
        Equal((byte)1, bytes[metadata]); Equal((byte)1, bytes[metadata + 1]); Equal((byte)1, bytes[metadata + 43]);
        Reject(b => b[metadata] = 2);
        Reject(b => b[metadata + 1] = 0);
        Reject(b => Array.Clear(b, metadata + 2, 8));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(metadata + 35), 999));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(metadata + 92), -2));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(metadata + 92), NativeScenarioOwnerStateCodec.MaximumListItems + 1));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8), NativeScenarioOwnerStateCodec.MaximumBytes));
        byte[] corrupted = (byte[])bytes.Clone(); corrupted[metadata + 3] ^= 1;
        Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(corrupted));
        foreach (int length in new[] { 0, 8, 63, bytes.Length - 1 })
        { Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(bytes.AsSpan(0, length))); }
        var trailing = bytes[..^32].Concat(new byte[33]).ToArray(); Digest(trailing);
        Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(trailing));
        Sequence(bytes, NativeScenarioOwnerStateCodec.Encode(state));
        void Reject(Action<byte[]> edit)
        {
            byte[] invalid = (byte[])bytes.Clone(); edit(invalid); Digest(invalid);
            Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(invalid));
        }
        static void Digest(byte[] value) => SHA256.HashData(value.AsSpan(0, value.Length - 32)).CopyTo(value, value.Length - 32);
    }
}
