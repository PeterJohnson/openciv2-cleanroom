using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Classic;

public static partial class ClassicRuleWriter
{
    /// <summary>S04 §8: consume 22 source chunks, retaining comment suffixes. The
    /// source starts at the first COSMIC row; EOF repeats the last successful chunk.</summary>
    public static byte[] EncodeCosmic(byte[] source, CosmicRules staged)
        => EncodeCosmicRows(source, 0, staged).Rows;

    /// <summary>S04 §§7–8: export staged parameters without publishing them to live
    /// rules. The shared separator scan starts after the writer's 22 chunk reads.</summary>
    public static byte[] ReplaceCosmic(byte[] source, CosmicRules staged)
    {
        ArgumentNullException.ThrowIfNull(staged);
        return ReplaceSections(source, new SectionReplacement[]
        { new("COSMIC", (bytes, offset) => EncodeCosmicRows(bytes, offset, staged)) });
    }

    private static SectionContent EncodeCosmicRows(byte[] source, int offset, CosmicRules staged)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(staged);
        using var output = new MemoryStream();
        byte[]? retained = null;
        foreach (byte value in CosmicConversion.Encode(staged))
        {
            if (offset < source.Length)
            {
                var chunk = new List<byte>();
                while (offset < source.Length && chunk.Count < 127)
                {
                    byte c = source[offset++];
                    if (c is 0 or 26)
                    { throw new InvalidDataException("COSMIC NUL/control-Z requires an explicit classic text-mode service"); }
                    if (c == '\r' && offset < source.Length && source[offset] == '\n')
                    { ++offset; c = (byte)'\n'; }
                    chunk.Add(c);
                    if (c == '\n')
                    { break; }
                }
                retained = chunk.ToArray();
            }
            if (retained is null)
            { throw new InvalidDataException("COSMIC first read has no source or retained chunk"); }
            output.Write(ClassicText.EncodeWindows1252(Number(value).PadRight(8), "COSMIC"));
            int comment = Array.IndexOf(retained, (byte)';');
            if (comment < 0)
            { output.Write("(null)"u8); }
            else
            {
                // Read in text mode, then write in text mode. Preserve all suffix
                // bytes, including undefined CP1252 values, without decoding them.
                foreach (byte c in retained.AsSpan(comment))
                {
                    if (c == '\n')
                    { output.WriteByte((byte)'\r'); }
                    output.WriteByte(c);
                }
            }
        }
        return new(output.ToArray(), offset);
    }
}
