using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class GovernmentText
{
    internal static GovernmentPromptText Read(OperationContext context, GovernmentTextKind kind,
        string? current = null, string? proposed = null) => context.GovernmentText is { } authored
        ? authored(kind, new(current, proposed)) : kind switch
        {
            GovernmentTextKind.Selection => new("Choose a new government.", "", ""),
            GovernmentTextKind.Revolution => new($"Start a revolution against {current}?", "Start revolution", "Keep the current government"),
            GovernmentTextKind.AdvanceRevolution => new($"Begin a revolution from {current} toward {proposed}?", "Start revolution", "Keep current government"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
}
