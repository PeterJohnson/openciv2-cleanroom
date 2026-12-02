using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats;

public sealed record NativeRuleDefinitionState(RuleDefinitions Definitions, OwnedList<uint>? UnitFlags);

public static partial class NativeProcessCodec
{
    /// <summary>Canonical native process carrier for captured rule definitions. The rest of
    /// the process is default state, without executable bindings or live-game preferences.</summary>
    public static byte[] EncodeDefinitions(RuleDefinitions definitions, OwnedList<uint>? unitFlags = null)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var process = new ProcessContext();
        process.Rules.Definitions.Restore(definitions);
        RuleCompatibility.RestoreUnitFlags(process.Rules.Definitions, unitFlags);
        return Encode(process);
    }
    public static RuleDefinitions DecodeDefinitions(ReadOnlySpan<byte> bytes)
    {
        var saved = DecodeDefinitionState(bytes);
        if (saved.UnitFlags is not null)
        { throw new InvalidDataException("Use the definition-state decoder to retain unit compatibility metadata"); }
        return saved.Definitions;
    }
    public static NativeRuleDefinitionState DecodeDefinitionState(ReadOnlySpan<byte> bytes)
    {
        var tables = Decode(bytes).Rules.Definitions;
        var definitions = tables.Snapshot();
        var unitFlags = RuleCompatibility.CaptureUnitFlags(tables);
        if (!EncodeDefinitions(definitions, unitFlags).AsSpan().SequenceEqual(bytes))
        { throw new InvalidDataException("Noncanonical rule definition carrier"); }
        return new(definitions, unitFlags);
    }
}
