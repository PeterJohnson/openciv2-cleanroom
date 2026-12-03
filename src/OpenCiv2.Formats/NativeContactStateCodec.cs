using System.Security.Cryptography;
using OpenCiv2.Core;
using OpenCiv2.Core.Units;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

/// <summary>OC2CON01 owned creation/contact continuations. Decoding is inert; a caller must
/// restore against matching world, rules, RNG and authority. This component grants no authority.</summary>
public static partial class NativeContactStateCodec
{
    public const int MaximumBytes = 8 * 1024 * 1024, MaximumDepth = 256, MaximumNodes = 65536,
        MaximumTextUnits = 65536, MaximumListItems = 4096;
    private static ReadOnlySpan<byte> Magic => "OC2CON01"u8;
    private sealed class Limits
    {
        private int nodes;
        internal void Enter(int depth)
        {
            if (depth >= MaximumDepth || ++nodes > MaximumNodes)
            { throw new InvalidDataException("Contact checkpoint nesting/node budget exceeded"); }
        }
    }
    private static T Required<T>(T? value) where T : class => value ?? throw new InvalidDataException("Missing contact checkpoint field");
    private static void Budget(ByteWriter output)
    {
        if (output.Count > MaximumBytes - 32)
        { throw new InvalidDataException("Contact checkpoint byte budget exceeded"); }
    }
    private static void Flag(ByteWriter output, bool value) => output.U8(value ? (byte)1 : (byte)0);
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid contact checkpoint flag") };
    private static void Text(ByteWriter output, string? value)
    {
        if (value?.Length > MaximumTextUnits || (long)output.Count + 4 + (value?.Length ?? 0) * 2 > MaximumBytes - 32)
        { throw new InvalidDataException("Contact checkpoint text budget exceeded"); }
        output.I32(value?.Length ?? -1);
        if (value is not null)
        { foreach (char unit in value) { output.U16(unit); } }
    }
    private static string? ReadText(ref ByteReader input)
    {
        int count = input.I32();
        if (count is < -1 or > MaximumTextUnits)
        { throw new InvalidDataException("Invalid contact checkpoint text length"); }
        if (count == -1)
        { return null; }
        var data = new ByteReader(input.Take(count * 2));
        var chars = new char[count];
        for (int i = 0; i < count; ++i)
        { chars[i] = (char)data.U16(); }
        return new(chars);
    }
    private static void Count(ByteWriter output, int count)
    {
        if (count is < -1 or > MaximumListItems)
        { throw new InvalidDataException("Contact checkpoint collection budget exceeded"); }
        output.I32(count);
    }
    private static int Count(ref ByteReader input)
    {
        int count = input.I32();
        if (count is < -1 or > MaximumListItems || count > input.Remaining.Length)
        { throw new InvalidDataException("Invalid contact checkpoint collection length"); }
        return count;
    }
    public static byte[] Encode(DiplomaticContactState saved) => Encode(1,
        (output, limits) => Write(output, Required(saved), limits, 0), () => DiplomaticContact.ValidateState(saved));
    public static byte[] Encode(UnitCreationState saved) => Encode(2,
        (output, limits) => Write(output, Required(saved), limits, 0), () => UnitCreation.ValidateState(saved));
    public static byte[] Encode(ScenarioUnitCreationState saved) => Encode(3,
        (output, limits) => Write(output, Required(saved), limits, 0), () => ScenarioUnitActions.ValidateState(saved));
    public static byte[] Encode(CivilizationEliminationState saved) => Encode(4,
        (output, limits) => Write(output, Required(saved), limits, 0), () => CivilizationElimination.ValidateState(saved));
    public static byte[] Encode(WorldDestructionEditState saved) => Encode(5,
        (output, limits) => Write(output, Required(saved), limits, 0), () => WorldDestructionEditor.ValidateState(saved));
    public static byte[] Encode(DiplomaticAudienceState saved) => Encode(6,
        (output, limits) => Write(output, Required(saved), limits, 0), () => DiplomaticAudience.ValidateState(saved));
    public static byte[] Encode(ScenarioPermissionState saved) => Encode(7,
        (output, limits) => Write(output, Required(saved), limits, 0), () => ScenarioPermissionActions.ValidateState(saved));
    private static byte[] Encode(byte kind, Action<ByteWriter, Limits> write, Action validate)
    {
        var output = new ByteWriter();
        output.Append(Magic);
        output.U8(kind);
        // Bound recursive structure before invoking the core's semantic validators.
        write(output, new());
        Validate(validate);
        Budget(output);
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    private delegate T ReadRoot<T>(ref ByteReader input, Limits limits);
    public static DiplomaticContactState DecodeContact(ReadOnlySpan<byte> bytes) => Decode(bytes, 1,
        (ref ByteReader input, Limits limits) => Required(ReadCoreDiplomaticContactState(ref input, limits, 0)), DiplomaticContact.ValidateState);
    public static UnitCreationState DecodeUnitCreation(ReadOnlySpan<byte> bytes) => Decode(bytes, 2,
        (ref ByteReader input, Limits limits) => Required(ReadCoreUnitsUnitCreationState(ref input, limits, 0)), UnitCreation.ValidateState);
    public static ScenarioUnitCreationState DecodeScenarioCreation(ReadOnlySpan<byte> bytes) => Decode(bytes, 3,
        (ref ByteReader input, Limits limits) => Required(ReadCoreScenarioUnitCreationState(ref input, limits, 0)), ScenarioUnitActions.ValidateState);
    public static CivilizationEliminationState DecodeElimination(ReadOnlySpan<byte> bytes) => Decode(bytes, 4,
        (ref ByteReader input, Limits limits) => Required(ReadCoreCivilizationEliminationState(ref input, limits, 0)), CivilizationElimination.ValidateState);
    public static WorldDestructionEditState DecodeDestruction(ReadOnlySpan<byte> bytes) => Decode(bytes, 5,
        (ref ByteReader input, Limits limits) => Required(ReadCoreWorldDestructionEditState(ref input, limits, 0)), WorldDestructionEditor.ValidateState);
    public static DiplomaticAudienceState DecodeAudience(ReadOnlySpan<byte> bytes) => Decode(bytes, 6,
        (ref ByteReader input, Limits limits) => Required(ReadCoreDiplomaticAudienceState(ref input, limits, 0)), DiplomaticAudience.ValidateState);
    public static ScenarioPermissionState DecodePermission(ReadOnlySpan<byte> bytes) => Decode(bytes, 7,
        (ref ByteReader input, Limits limits) => Required(ReadCoreScenarioPermissionState(ref input, limits, 0)), ScenarioPermissionActions.ValidateState);
    private static T Decode<T>(ReadOnlySpan<byte> bytes, byte kind, ReadRoot<T> read, Action<T> validate)
    {
        if (bytes.Length is < 42 or > MaximumBytes || !bytes.StartsWith(Magic) || bytes[8] != kind
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid contact checkpoint envelope"); }
        try
        {
            var input = new ByteReader(bytes[9..^32]);
            T saved = read(ref input, new());
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing contact checkpoint bytes"); }
            Validate(() => validate(saved));
            return saved;
        }
        catch (Exception error) when (error is DecodeException or OverflowException)
        { throw new InvalidDataException("Invalid contact checkpoint data", error); }
    }
    private static void Validate(Action validate)
    {
        try
        { validate(); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid contact checkpoint state", error); }
    }
}
