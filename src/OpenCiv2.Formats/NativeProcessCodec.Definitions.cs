using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats;

public static partial class NativeProcessCodec
{
    /// <summary>Canonical native process carrier for original event-binding definitions. The rest of
    /// the process is default state, without executable bindings or live-game preferences.</summary>
    public static byte[] EncodeDefinitions(RuleDefinitions definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var process = new ProcessContext();
        var tables = process.Rules.Definitions;
        tables.Behaviors = definitions.Behaviors;
        tables.Cosmic = definitions.Cosmic;
        tables.EnabledAdvanceCount = definitions.EnabledAdvanceCount;
        Copy(definitions.Advances, tables.Advances);
        Copy(definitions.Improvements, tables.Improvements);
        Copy(definitions.WonderObsolescence, tables.WonderObsolescence);
        Copy(definitions.Units, tables.Units);
        Copy(definitions.Terrain, tables.Terrain);
        Copy(definitions.Governments, tables.Governments);
        Copy(definitions.Tribes, tables.Tribes);
        Copy(definitions.Commodities, tables.Commodities);
        Copy(definitions.Orders, tables.Orders);
        Copy(definitions.Difficulties, tables.Difficulties);
        Copy(definitions.DiplomaticAttitudes, tables.DiplomaticAttitudes);
        return Encode(process);
        static void Copy<T>(OwnedList<T> source, T[] target)
        {
            if (source.Count != target.Length)
            { throw new InvalidDataException("Incomplete native event-binding rules"); }
            for (int i = 0; i < target.Length; ++i)
            { target[i] = source[i]; }
        }
    }
    public static RuleDefinitions DecodeDefinitions(ReadOnlySpan<byte> bytes)
    {
        var definitions = Decode(bytes).Rules.Definitions.Snapshot();
        if (!EncodeDefinitions(definitions).AsSpan().SequenceEqual(bytes))
        { throw new InvalidDataException("Noncanonical event-binding rule carrier"); }
        return definitions;
    }
}
