using System.Globalization;
using System.Text;
using ClassicText = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Session;

/// <summary>P07 §23. A requested payment has no local treasury limit.</summary>
public readonly record struct ParleyGoldEdit(string Text, int Caret, int Amount)
{
    public const int Limit = 6;

    public static ParleyGoldEdit? Apply(string text, int selectionEnd, int? treasury)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(selectionEnd);
        if (text.Length > Limit)
        { return null; }
        // The scan still advances after shifting the suffix over a non-digit.
        for (int i = 0; i < text.Length; i++)
        {
            if (!char.IsAsciiDigit(text[i]))
            { text = text.Remove(i, 1); }
        }
        static int Parse(string value) => ClassicText.ParseDecimal(Encoding.Latin1.GetBytes(value));
        if (treasury is { } balance &&
            (text.Length > balance.ToString(CultureInfo.InvariantCulture).Length || Parse(text) > balance))
        {
            // Reject the excluded before-buffer write. A position beyond the
            // shortened string has no character to delete.
            if (selectionEnd == 0)
            { return null; }
            if (--selectionEnd < text.Length)
            { text = text.Remove(selectionEnd, 1); }
        }
        return new(text, Math.Min(selectionEnd, text.Length), Parse(text));
    }
}
