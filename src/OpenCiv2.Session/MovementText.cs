using System.Globalization;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class MovementText
{
    internal static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    internal static string Read(OperationContext context, MovementTextKind kind, string stock, MovementTextValues? values = null)
        => context.MovementText is { } reader ? reader(kind, values ?? new()) : stock;
}
