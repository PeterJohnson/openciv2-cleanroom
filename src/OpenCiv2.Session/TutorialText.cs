using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class TutorialText
{
    public static string Read(OperationContext context, TutorialTextKind kind, string stock, TutorialTextValues? values = null)
        => context.TutorialText is { } authored ? authored(kind, values) : stock;
}
