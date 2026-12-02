using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats;

public static partial class NativeProcessCodec
{
    /// <summary>Canonical native process carrier for captured rule definitions. The rest of
    /// the process is default state, without executable bindings or live-game preferences.</summary>
    public static byte[] EncodeDefinitions(RuleDefinitions definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var process = new ProcessContext();
        process.Rules.Definitions.Restore(definitions);
        return Encode(process);
    }
    public static RuleDefinitions DecodeDefinitions(ReadOnlySpan<byte> bytes)
    {
        var definitions = Decode(bytes).Rules.Definitions.Snapshot();
        if (!EncodeDefinitions(definitions).AsSpan().SequenceEqual(bytes))
        { throw new InvalidDataException("Noncanonical rule definition carrier"); }
        return definitions;
    }
}
