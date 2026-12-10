namespace OpenCiv2.Formats.Content;

public enum ResearchTextKind
{
    Choice, ForcedChoice, Goal, Help, HelpOption, FutureOption, PrerequisiteOption,
    ResearchPath, NoResearchPath, StealPath, NoStealPath, GoalAction,
    BrowseAdvances, BrowseUnits, BrowseImprovements, None, Back, Continue
}
public sealed record ResearchTextValues(string? Name = null, string? Prerequisite = null,
    string? Number = null, string? Civilization = null, string? Path = null);

/// <summary>Selected V03 navigation fragments. Choice identities and captured operands belong to the caller.</summary>
public sealed class NativeResearchText(ResolvedPack pack)
{
    public const int MaximumCharacters = 65_536;
    private readonly Dictionary<ResearchTextKind, NativeTextFragments> prepared = [];
    public string Read(ResearchTextKind kind, ResearchTextValues values)
    {
        (string suffix, string[] parameters) = kind switch
        {
            ResearchTextKind.Choice => ("choice", new string[] { }),
            ResearchTextKind.ForcedChoice => ("forced-choice", new string[] { "civilization" }),
            ResearchTextKind.Goal => ("goal", new string[] { }),
            ResearchTextKind.Help => ("help", new string[] { }),
            ResearchTextKind.HelpOption => ("help-option", new string[] { "name" }),
            ResearchTextKind.FutureOption => ("future-option", new string[] { "name", "number" }),
            ResearchTextKind.PrerequisiteOption => ("prerequisite-option", new string[] { "name", "prerequisite" }),
            ResearchTextKind.ResearchPath => ("research-path", new string[] { "name", "path" }),
            ResearchTextKind.NoResearchPath => ("no-research-path", new string[] { "name" }),
            ResearchTextKind.StealPath => ("steal-path", new string[] { "name", "path" }),
            ResearchTextKind.NoStealPath => ("no-steal-path", new string[] { "name" }),
            ResearchTextKind.GoalAction => ("goal-action", new string[] { }),
            ResearchTextKind.BrowseAdvances => ("browse-advances", new string[] { }),
            ResearchTextKind.BrowseUnits => ("browse-units", new string[] { }),
            ResearchTextKind.BrowseImprovements => ("browse-improvements", new string[] { }),
            ResearchTextKind.None => ("none", new string[] { }),
            ResearchTextKind.Back => ("back", new string[] { }),
            ResearchTextKind.Continue => ("continue", new string[] { }),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        string id = "research-navigation." + suffix;
        // A content binding owns this cache on the serialized session lane. It
        // stores parsed fragments only; operands and rendered strings are never cached.
        if (!prepared.TryGetValue(kind, out var fragments))
        {
            fragments = new(NativeTextFragments.Catalog(pack), [id], parameters);
            prepared.Add(kind, fragments);
        }
        var message = fragments.Read(id, name => (name switch
        {
            "name" => values.Name,
            "prerequisite" => values.Prerequisite,
            "number" => values.Number,
            "civilization" => values.Civilization,
            "path" => values.Path,
            _ => null
        }) ?? throw new InvalidDataException("Research text parameter is unavailable: " + name));
        string text = message.Title is { Length: > 0 } title
            ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumCharacters)
        { NativeTextFragments.Catalog(pack).Error("research text must be nonblank and within the supported message bound"); }
        return text;
    }
}
