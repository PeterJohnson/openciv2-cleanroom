using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

/// <summary>Native S02 runtime state with UTF-8 strings and explicit native event identities.
/// F06's scalar record codec is reused; classic string encoding and pointer markers are absent.</summary>
public static class NativeEventSnapshotCodec
{
    public const int MaximumBytes = 64 * 1024 * 1024, MaximumEvents = 4096, MaximumStringBytes = 1024 * 1024;
    private const int MaximumMetadataBytes = 4096;
    private static ReadOnlySpan<byte> Magic => "OC2EVT01"u8;
    private static ReadOnlySpan<byte> EditedMagic => "OC2EVT02"u8;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static ContentReader Value(string value, string path) => new(JsonValue.Create(value), path);
    /// <summary>Shared admission for exact-owner bindings and quiescent event snapshots.</summary>
    public static void ValidateBindings(OwnedList<string> ids, OwnedList<string?>? editedSounds)
    {
        if (ids.Count > MaximumEvents || editedSounds is not null && editedSounds.Count != ids.Count)
        { throw new InvalidDataException("Invalid native event binding count."); }
        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in ids)
        {
            if (id is null || id.Length > MaximumMetadataBytes || !unique.Add(id))
            { throw new InvalidDataException("Native event bindings require unique IDs."); }
            Value(id, "event.id").Id();
        }
        if (editedSounds is not null)
        {
            foreach (string? sound in editedSounds)
            {
                if (sound is null)
                { continue; }
                if (sound.Length > MaximumMetadataBytes)
                { throw new InvalidDataException("Native event sound ID exceeds its budget."); }
                Value(sound, "event.sound").Id();
            }
        }
    }
    internal static void Validate(NativeEventSnapshot snapshot)
    {
        Value(snapshot.Owner.Id, "owner.id").Id();
        string revision = snapshot.Owner.Revision;
        if (revision.Length == 0 || revision[0] is < '1' or > '9' || revision.Any(c => c is < '0' or > '9'))
        { throw new InvalidDataException("Native event owner revision requires a canonical positive integer."); }
        Value(snapshot.Owner.Sha256, "owner.sha256").Sha256();
        Value(snapshot.Source.Sha256, "source.sha256").Sha256();
        ContentPaths.ValidateRelative(snapshot.Source.Path);
        if (snapshot.Source.Identity.Length == 0 || snapshot.Events.Count > MaximumEvents)
        { throw new InvalidDataException("Invalid native event snapshot source or count."); }
        ValidateBindings(new(snapshot.Events.Select(e => e.Id)), snapshot.EditedSounds);
        foreach (var entry in snapshot.Events)
        {
            if (entry.State.Strings.Count != Event.StringCount)
            { throw new InvalidDataException("Native event snapshot requires unique IDs and all string slots."); }
        }
    }

    public static byte[] Encode(NativeEventSnapshot snapshot)
    {
        Validate(snapshot);
        var output = new ByteWriter();
        output.Append(snapshot.EditedSounds is null ? Magic : EditedMagic);
        void Text(string? value, int maximum)
        {
            if (value is null)
            { output.I32(-1); return; }
            byte[] bytes = Utf8.GetBytes(value);
            if (bytes.Length > maximum || (long)output.Count + bytes.Length + 4 + 32 > MaximumBytes)
            { throw new InvalidDataException("Native event snapshot exceeds its byte budget."); }
            output.I32(bytes.Length);
            output.Append(bytes);
        }
        foreach (string value in new[] { snapshot.Owner.Id, snapshot.Owner.Revision, snapshot.Owner.Sha256,
            snapshot.Source.Path, snapshot.Source.Identity, snapshot.Source.Sha256 })
        { Text(value, MaximumMetadataBytes); }
        output.I32(snapshot.Events.Count);
        for (int index = 0; index < snapshot.Events.Count; ++index)
        {
            var entry = snapshot.Events[index];
            Text(entry.Id, MaximumMetadataBytes);
            if (snapshot.EditedSounds is { } sounds)
            { Text(sounds[index], MaximumMetadataBytes); }
            byte[] record = ClassicRecords.Encode(StateConversion.ToStored(entry.State.Values));
            if (StateConversion.ToLive(ClassicRecords.DecodeEventRecord(record)) != entry.State.Values)
            { throw new InvalidDataException("Native event scalar state is not representable by the F06 record codec."); }
            output.Append(record);
            foreach (string? value in entry.State.Strings)
            { Text(value, MaximumStringBytes); }
        }
        if ((long)output.Count + 32 > MaximumBytes)
        { throw new InvalidDataException("Native event snapshot exceeds its byte budget."); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    public static NativeEventSnapshot Decode(ReadOnlySpan<byte> bytes)
    {
        bool edited = bytes.StartsWith(EditedMagic);
        if (bytes.Length is < 68 or > MaximumBytes || !edited && !bytes.StartsWith(Magic))
        { throw new InvalidDataException("Unsupported native event snapshot."); }
        if (!SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Native event snapshot integrity failure."); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            var owner = new PackIdentity(Metadata(ref input), Metadata(ref input), Metadata(ref input));
            var source = new FileReceipt(Metadata(ref input), Metadata(ref input), Metadata(ref input));
            int count = input.I32();
            if (count is < 0 or > MaximumEvents)
            { throw new InvalidDataException("Native event snapshot count exceeds its budget."); }
            var events = new List<NativeSavedEvent>();
            var sounds = edited ? new List<string?>() : null;
            for (int i = 0; i < count; ++i)
            {
                string id = Metadata(ref input);
                if (sounds is not null)
                { sounds.Add(Text(ref input, MaximumMetadataBytes, nullable: true)); }
                var raw = input.Take(444);
                var values = StateConversion.ToLive(ClassicRecords.DecodeEventRecord(raw));
                // Unknown scalar bits, pointers and opaque padding are not native runtime state.
                if (!ClassicRecords.Encode(StateConversion.ToStored(values)).AsSpan().SequenceEqual(raw))
                { throw new InvalidDataException("Native event snapshot scalar record is not canonical."); }
                var strings = new string?[Event.StringCount];
                for (int j = 0; j < strings.Length; ++j)
                { strings[j] = Text(ref input, MaximumStringBytes, nullable: true); }
                events.Add(new(id, new(values, new(strings))));
            }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing native event snapshot bytes."); }
            var result = new NativeEventSnapshot(owner, source, new(events)) { EditedSounds = sounds is null ? null : new(sounds) };
            Validate(result);
            return result;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native event snapshot.", error); }
        catch (DecoderFallbackException error) { throw new InvalidDataException("Invalid native event snapshot text.", error); }
    }

    private static string Metadata(ref ByteReader input) => Text(ref input, MaximumMetadataBytes, nullable: false)!;
    private static string? Text(ref ByteReader input, int maximum, bool nullable)
    {
        int length = input.I32();
        if (nullable && length == -1)
        { return null; }
        if (length < 0 || length > maximum)
        { throw new InvalidDataException("Invalid native event snapshot text length."); }
        return Utf8.GetString(input.Take(length));
    }
}
