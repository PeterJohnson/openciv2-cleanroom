using System.Globalization;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class AudienceText
{
    internal static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    internal static string Read(OperationContext context, AudienceTextKind kind, string stock, AudienceTextValues? values = null)
        => context.AudienceText is { } reader ? reader(kind, values ?? new()) : stock;
    internal static string Bound(string text)
    {
        if (text.Length > NativeAudienceText.MaximumCharacters)
        { throw new InvalidDataException("Audience text exceeds the supported message bound"); }
        return text;
    }
}
