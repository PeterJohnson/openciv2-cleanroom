using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void NativeHotseatCodecResume() => NativeHotseatOwnerResume(true);
    private static void NativeHotseatCodecClassicScenario() => NativeHotseatOwnerClassicScenario(true);

    private static NativeHotseatOwnerState RoundTripHotseatOwner(NativeHotseatOwnerState saved)
    {
        byte[] bytes = NativeHotseatOwnerStateCodec.Encode(saved);
        var restored = NativeHotseatOwnerStateCodec.Decode(bytes);
        Sequence(bytes, NativeHotseatOwnerStateCodec.Encode(restored));
        Equal(saved.View, restored.View); Equal(saved.ReadGameplay(), restored.ReadGameplay());
        Array.Fill(bytes, (byte)0); // Decoding owns its storage.
        return restored;
    }

    private static void NativeHotseatCodecReports()
    {
        using var source = new HotseatOwnerFixture(); var game = source.Start()!;
        PumpHotseatOwner(game, () => game.CanSave);
        var unit = game.Player!.OwnUnits().Records.First(u => u.Type.Value == 0);
        _ = game.Player.Submit(new(LocalGameplaySession.Found,
            new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        _ = game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 1);
        foreach (var kind in Enum.GetValues<AdvisorKind>())
        {
            PumpHotseatOwner(game, () => game.CanSave);
            var request = game.Player!.Submit(new(LocalGameplaySession.PrepareAdvisor,
                new([new("kind", new CommandValue.Integer((int)kind))])));
            PumpHotseatOwner(game, () => game.Player!.Result(request.Correlation.Command)!.Status.Terminal());
            Equal(CommandStatus.Completed, game.Player!.Result(request.Correlation.Command)!.Status);
            var report = game.Player.ObserveAdvisor(kind); Equal(true, report is not null);
            CheckRestore(restored => Equal(report, restored.Player!.ObserveAdvisor(kind)));
        }
        PumpHotseatOwner(game, () => game.CanSave);
        var city = game.Player!.OwnCities().Records.Single(); var target = new CityTarget(city.Slot, city.Token);
        var cityRequest = game.Player.Submit(new(LocalGameplaySession.PrepareCity, new([new("city", new CommandValue.City(target))])));
        PumpHotseatOwner(game, () => game.Player!.Result(cityRequest.Correlation.Command)!.Status.Terminal());
        var prepared = game.Player!.ObserveCity(target); Equal(true, prepared is not null);
        CheckRestore(restored => Equal(prepared, restored.Player!.ObserveCity(target)));
        void CheckRestore(Action<HotseatGame> check)
        {
            var saved = RoundTripHotseatOwner(game.CaptureNativeOwner());
            using var next = new HotseatNativeRestoreFixture(); var restored = next.Restore(saved);
            Equal(null, restored.Player); Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
            SameHotseatOwners(source.Runtime, next.Runtime); check(restored);
        }
    }

    private static void NativeHotseatCodecPrivateQueue()
    {
        using var source = new HotseatOwnerFixture(); var game = source.Start()!;
        PumpHotseatOwner(game, () => game.CanSave);
        var request = game.Player!.Submit(new(LocalGameplaySession.EditRates, new([])));
        PumpHotseatOwner(game, () => game.Decision?.Interaction is not null);
        var interaction = game.Decision!.Interaction!;
        Equal(true, game.Player!.Reply(interaction.Id, 1).Accepted);
        PumpHotseatOwner(game, () => game.Player!.Result(request.Correlation.Command)!.Status.Terminal());
        byte[] bytes = NativeHotseatOwnerStateCodec.Encode(game.CaptureNativeOwner());
        var saved = NativeHotseatOwnerStateCodec.Decode(bytes);
        var updates = game.Player!.Updates();
        Equal(true, updates.Any(u => u.Interaction?.Id == interaction.Id));
        using var next = new HotseatNativeRestoreFixture(); var restored = next.Restore(saved);
        Equal(null, restored.Player); Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
        Equal(updates, restored.Player!.Updates());
        Equal(false, restored.Player.Reply(interaction.Id, 1).Accepted); // Historical prompt grants no fresh reply.
        SameHotseatOwners(source.Runtime, next.Runtime);
        var text = new ByteWriter(); text.I32(interaction.Spec.Prompt.Length);
        foreach (char unit in interaction.Spec.Prompt) { text.U16(unit); }
        int prompt = bytes.AsSpan(0, bytes.Length - 32).IndexOf(text.ToArray()); Equal(true, prompt >= 0);
        Equal((byte)0, bytes[prompt + text.Count]); // The rate prompt inherits its recipient.
        int recipient = prompt - 10; // Resolved recipient precedes observer and spec presence.
        Equal(interaction.Recipient.Value, BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(recipient)));
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(recipient), 2);
        SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
        Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(bytes));
    }

    // OC2HOT01 malformed inputs are rejected before acquiring player authority.
    private static void NativeHotseatCodecAdmission()
    {
        using var source = new HotseatOwnerFixture(); var game = source.Start()!;
        PumpHotseatOwner(game, () => game.CanSave);
        byte[] bytes = NativeHotseatOwnerStateCodec.Encode(game.CaptureNativeOwner());
        int[] blocks = new int[5]; int offset = 8;
        for (int i = 0; i < blocks.Length; ++i)
        { blocks[i] = offset; offset += 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset)); }
        Equal(bytes.Length - 32, offset);
        int metadata = blocks[4] + 4;
        Equal((byte)1, bytes[metadata]); Equal((byte)1, bytes[metadata + 1]);
        Reject(b => b[7] = (byte)'2'); // Unknown version.
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(blocks[0]), int.MaxValue));
        Reject(b => b[blocks[0] + 20] ^= 1); // Nested world checksum.
        Reject(b => b[blocks[1] + 5] = 0); // RNG component.
        Reject(b => b[metadata] = 2); // Invalid presence flag.
        Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(metadata + 2), 0)); // Runtime identity.
        Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(metadata + 18), 0)); // Participant identity.
        Reject(b => b[metadata + 34] = 7); // Frontend observer outside retained roster.
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(metadata + 35), (int)ControllerKind.Automation));
        Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(metadata + 44), 1)); // Next session counter.
        // The generated two-seat roster's explicit wire representation is unique here.
        var roster = new byte[22]; BinaryPrimitives.WriteInt32LittleEndian(roster, 2);
        BinaryPrimitives.WriteUInt64LittleEndian(roster.AsSpan(4), 1); roster[12] = 1;
        BinaryPrimitives.WriteUInt64LittleEndian(roster.AsSpan(13), 2); roster[21] = 2;
        int seatOffset = bytes.AsSpan(metadata, bytes.Length - 32 - metadata).IndexOf(roster) + metadata;
        Equal(true, seatOffset >= metadata); Sequence(roster, bytes.AsSpan(seatOffset, roster.Length).ToArray());
        Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(seatOffset + 13), 1)); // Duplicate participant.
        Reject(b => b[seatOffset + 21] = 1); // Duplicate civilization.
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(seatOffset), -1)); // Missing roster.
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(seatOffset + 22), -1)); // Missing host list.
        var savedInput = source.Runtime.CaptureHotseatInput(); var round = savedInput.Round;
        var prefix = new ByteWriter();
        prefix.U8(savedInput.InputHandled ? (byte)1 : (byte)0); prefix.U8(savedInput.AdvanceRequested ? (byte)1 : (byte)0);
        prefix.I32(savedInput.AdmittedCivilization); prefix.U64(unchecked((ulong)round.CompletedRounds));
        prefix.I32(round.NextCivilization); prefix.I32(round.Civilization);
        prefix.U8(round.SavedActor.HasValue ? (byte)1 : (byte)0);
        if (round.SavedActor is { } actor) { prefix.U8(actor); }
        prefix.U8(round.HumanMoved ? (byte)1 : (byte)0); prefix.U8(0); prefix.U8(round.TimedHuman ? (byte)1 : (byte)0);
        prefix.I32(0); prefix.U8(1); // Empty failure and present HumanMovementInputState.
        byte[] inputPrefix = prefix.ToArray();
        int inputOffset = bytes.AsSpan(metadata, bytes.Length - 32 - metadata).IndexOf(inputPrefix) + metadata;
        Equal(true, inputOffset >= metadata); Sequence(inputPrefix, bytes.AsSpan(inputOffset, inputPrefix.Length).ToArray());
        Reject(b => b[inputOffset] = 2); // Invalid input flag.
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(inputOffset + 2), 2)); // Wrong admitted actor.
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(inputOffset + 14), 1)); // Wrong next-civilization scan.
        Reject(b => b[inputOffset + inputPrefix.Length - 7] = 1); // Unsupported fallback.
        int archive = blocks[3] + 4;
        int resourceCount = archive + 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(archive));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(resourceCount), 65));
        // A valid envelope checksum cannot hide truncation or trailing bytes.
        var shortBytes = bytes[..^33].Concat(new byte[32]).ToArray(); Rehash(shortBytes);
        Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(shortBytes));
        var trailing = bytes[..^32].Concat(new byte[33]).ToArray(); Rehash(trailing);
        Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(trailing));
        var badHash = (byte[])bytes.Clone(); badHash[^1] ^= 1;
        Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(badHash));
        Equal(true, game.CanSave); Equal(true, game.CanCaptureNativeOwner);
        Sequence(bytes, NativeHotseatOwnerStateCodec.Encode(game.CaptureNativeOwner()));
        void Reject(Action<byte[]> edit)
        {
            var invalid = (byte[])bytes.Clone(); edit(invalid); Rehash(invalid);
            Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(invalid));
        }
        static void Rehash(byte[] value) => SHA256.HashData(value.AsSpan(0, value.Length - 32)).CopyTo(value, value.Length - 32);
    }
}
