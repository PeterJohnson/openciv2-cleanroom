using System.Globalization;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class SpaceshipText
{
    internal static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
    internal static string Read(OperationContext context, SpaceshipTextKind kind, string stock, SpaceshipTextValues? values = null)
        => context.SpaceshipText is { } read ? read(kind, values ?? new()) : stock;
    internal static string Bound(OperationContext context, string text)
    {
        if (context.SpaceshipText is not null && text.Length > NativeSpaceshipText.MaximumCharacters)
        { throw new InvalidDataException("Spaceship report exceeds the supported message bound"); }
        return text;
    }
}
