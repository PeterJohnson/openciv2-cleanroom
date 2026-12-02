using System.Globalization;
using System.Text;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Classic;

/// <summary>S04 §§3,8 CIVILIZE rows and sequential section replacement. Produces an
/// unpublished image; the host owns RULES/BAK selection, replacement and failure reporting.</summary>
public static class ClassicRuleWriter
{
    public static byte[] EncodeAdvances(RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var output = new StringBuilder();
        for (int i = 0; i < RuleLimits.Advances; ++i)
        {
            var row = rules.Advances[i];
            string name = row.Identity.Name;
            if (name.IndexOfAny(['\0', '\r', '\n', ',', ';', '@']) >= 0 || name != name.Trim())
            { throw new InvalidDataException("Technology name cannot be represented as a classic rule token"); }
            output.Append(name).Append(',').Append(' ', Math.Max(0, 19 - name.Length));
            output.Append(Number(row.AiValue)).Append(',').Append(Number(row.CivilizedAiModifier).PadLeft(2)).Append(",  ");
            output.Append(Advance(row.Prerequisites[0], true)).Append(' ').Append(Advance(row.Prerequisites[1], true)).Append(' ');
            output.Append(Number(unchecked((sbyte)row.Epoch))).Append(", ").Append(Number(unchecked((sbyte)row.Category)));
            output.Append("    ; ").Append(Advance((AdvanceReference)i, false)).Append("\r\n");
        }
        return ClassicText.EncodeWindows1252(output.ToString(), "CIVILIZE");
    }

    public static byte[] ReplaceAdvances(byte[] source, RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(source);
        byte[] rows = EncodeAdvances(rules);
        int offset = 0, headerEnd = -1;
        while (offset < source.Length)
        {
            int start = offset;
            ReadChunk(source, ref offset);
            var chunk = source.AsSpan(start, offset - start);
            if (!chunk.IsEmpty && chunk[^1] == '\n')
            { chunk = chunk[..^1]; }
            if (!chunk.IsEmpty && chunk[^1] == '\r')
            { chunk = chunk[..^1]; }
            if (TextCase.Ascii.Equal(TextReader.Trim(chunk), "@CIVILIZE"u8))
            { headerEnd = offset; break; }
        }
        if (headerEnd < 0)
        { throw new InvalidDataException("RULES has no CIVILIZE section"); }
        while (offset < source.Length)
        {
            int start = offset;
            if (ReadChunk(source, ref offset) <= 1)
            { return [.. source.AsSpan(0, headerEnd), .. rows, .. source.AsSpan(start)]; }
        }
        throw new InvalidDataException("CIVILIZE section has no terminating separator");
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Advance(AdvanceReference reference, bool comma)
    {
        string code = RuleLoader.AdvanceCode(reference);
        return code + (comma ? "," : "") + new string(' ', Math.Max(0, 3 - code.Length));
    }

    // The classic text-mode view collapses CRLF before its 255-character reads.
    // Return the logical count while keeping physical offsets for exact outer bytes.
    private static int ReadChunk(ReadOnlySpan<byte> source, ref int offset)
    {
        int count = 0;
        while (offset < source.Length && count < 255)
        {
            byte value = source[offset++];
            ++count;
            if (value == '\r' && offset < source.Length && source[offset] == '\n')
            { ++offset; value = (byte)'\n'; }
            if (value == '\n')
            { break; }
        }
        return count;
    }
}
