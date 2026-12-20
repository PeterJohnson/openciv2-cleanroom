using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>One retained public illustration. Refresh only replaces owned pixels.</summary>
internal sealed class RuleIllustrationView : ContentControl
{
    private readonly RuleIconSource source;
    private readonly RuleIllustration illustration;
    private readonly string label;
    private readonly int? advance;
    private long version = -1;
    internal RuleIllustrationView(RuleIconSource source, RuleIllustration illustration, string label, int? advance = null)
    {
        this.source = source;
        this.illustration = illustration;
        this.label = label;
        this.advance = advance;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(this, label + " illustration");
        Refresh();
    }
    internal void Refresh()
    {
        if (version == source.Version)
        { return; }
        version = source.Version;
        Content = null;
        IsVisible = false;
        if (!illustration.IsValid)
        { return; }
        try
        {
            var named = illustration.Kind == RuleIllustrationKind.Technology
                ? source.AdvanceArt(advance, label, illustration.Index / 4, illustration.Index % 4) : null;
            var pixels = named ?? illustration.Kind switch
            {
                RuleIllustrationKind.Technology => source.Technology(illustration.Index / 4, illustration.Index % 4),
                RuleIllustrationKind.Unit => source.Unit(illustration.Index),
                RuleIllustrationKind.Building => source.Building(illustration.Index),
                RuleIllustrationKind.Government => source.Government(illustration.Index),
                _ => null
            };
            if (pixels is null)
            { return; }
            var icon = new RuleIconControl
            {
                Width = illustration.Kind == RuleIllustrationKind.Unit ? 64 : 72,
                Height = illustration.Kind == RuleIllustrationKind.Unit ? 48 : 40
            };
            if (named is not null)
            {
                double scale = Math.Min(72.0 / named.Width, 40.0 / named.Height);
                icon.Width = named.Width * scale;
                icon.Height = named.Height * scale;
            }
            icon.Show(pixels, label);
            Content = icon;
            IsVisible = true;
        }
        catch (Exception)
        {
            // Optional artwork must never prevent a retained choice from being answered.
        }
    }
}
