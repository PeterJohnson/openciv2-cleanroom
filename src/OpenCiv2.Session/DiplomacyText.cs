using System.Globalization;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class DiplomacyText
{
    internal static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    internal static string Read(OperationContext context, DiplomacyTextKind kind, string stock, DiplomacyTextValues? values = null)
        => context.DiplomacyText is { } reader ? reader(kind, values ?? new()) : stock;
    internal static string Treaty(OperationContext context, bool alliance) => alliance
        ? Read(context, DiplomacyTextKind.Alliance, "an alliance") : Read(context, DiplomacyTextKind.Peace, "peace");
    internal static string Bound(string text)
    {
        if (text.Length > NativeDiplomacyText.MaximumCharacters)
        { throw new InvalidDataException("Diplomacy text exceeds the supported message bound"); }
        return text;
    }
}
