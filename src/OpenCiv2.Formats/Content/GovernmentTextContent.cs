namespace OpenCiv2.Formats.Content;

public enum GovernmentTextKind { Selection, Revolution, AdvanceRevolution }
public sealed record GovernmentTextValues(string? Current = null, string? Proposed = null);
public sealed record GovernmentPromptText(string Prompt, string StartRevolution, string KeepCurrent);

/// <summary>V02/V03 native prompt prose and action labels. Callers own choices,
/// numeric replies, eligibility and retained decisions.</summary>
public static class NativeGovernmentText
{
    public const int MaximumCharacters = 65_536;
    public static GovernmentPromptText Read(ResolvedPack pack, GovernmentTextKind kind, GovernmentTextValues values)
    {
        (string id, string[] parameters) = kind switch
        {
            GovernmentTextKind.Selection => ("government.selection", new string[] { }),
            GovernmentTextKind.Revolution => ("government.revolution", new string[] { "current" }),
            GovernmentTextKind.AdvanceRevolution => ("government.advance-revolution", new string[] { "current", "proposed" }),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var root = NativeTextFragments.Catalog(pack);
        var fragments = new NativeTextFragments(root, [id], parameters);
        var message = fragments.Read(id, name => (name switch
        {
            "current" => values.Current,
            "proposed" => values.Proposed,
            _ => null
        }) ?? throw new InvalidDataException("Government prompt parameter is unavailable: " + name));
        string prompt = message.Title is { Length: > 0 } title
            ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
        Validate(prompt);
        if (kind == GovernmentTextKind.Selection)
        {
            return new(prompt, "", "");
        }

        var labels = NativeLiteralLabels.Read(pack, ["government.start-revolution", "government.keep-current"]);
        string start = labels["government.start-revolution"], keep = labels["government.keep-current"];
        Validate(start);
        Validate(keep);
        return new(prompt, start, keep);

        void Validate(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumCharacters)
            {
                root.Error("government text must be nonblank and within the supported message bound");
            }
        }
    }
}
