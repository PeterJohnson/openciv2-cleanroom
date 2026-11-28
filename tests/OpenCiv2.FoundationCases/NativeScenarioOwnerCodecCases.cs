using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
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
