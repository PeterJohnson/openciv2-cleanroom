using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

internal sealed partial class RuleIconSource
{
    internal bool CustomRules { get; init; }

    private static bool MatchesAdvance(int slot, string name, int category, int epoch)
    {
        var advances = OpenCiv2.Formats.Content.ClassicRulesContent.Builtin.Rules.Definitions.Advances;
        if ((uint)slot >= advances.Count)
        { return false; }
        var subject = advances[slot];
        return subject.Identity.Name == name && (int)subject.Category == category && (int)subject.Epoch == epoch;
    }

    private RgbaImage? Illustration(string? icon, string picture)
    {
        if (icon is null || selection?.Image(icon) is { } symbol &&
            (symbol.ReplacesIcon || selection.Image(picture) is null || selection.Sources.Any(s =>
                s.Source is "scenario/ICONS.BMP" or "scenario/ICONS.GIF")))
        { return null; }
        return Artwork(picture);
    }

    internal RgbaImage? AdvanceArt(int? slot, string name, int category, int epoch) =>
        !CustomRules && slot is int i && MatchesAdvance(i, name, category, epoch)
            ? Illustration(RuleIconBindings.Technology(category, epoch), $"advance/{i}") : null;

    internal RgbaImage? WonderArt(int index, string name) =>
        !CustomRules && (uint)index < 28 &&
        name == OpenCiv2.Formats.Content.ClassicRulesContent.Builtin.Rules.Definitions.Improvements[39 + index].Identity.Name
            ? Illustration(RuleIconBindings.Building(39 + index), $"resource/wonder.dll/gifs/{20000 + index}") : null;
}
