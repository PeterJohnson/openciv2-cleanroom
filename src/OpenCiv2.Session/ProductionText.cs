using System.Globalization;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class ProductionText
{
    internal static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    internal static string Read(OperationContext context, ProductionTextKind kind, string stock, ProductionTextValues? values = null)
        => context.ProductionText is { } read ? read(kind, values ?? new()) : stock;
    internal static string Bound(string text)
    {
        if (text.Length > NativeProductionText.MaximumCharacters)
        { throw new InvalidDataException("Production text exceeds the supported message bound"); }
        return text;
    }
}
