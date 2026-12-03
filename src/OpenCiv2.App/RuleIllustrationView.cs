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
    private long version = -1;
    internal RuleIllustrationView(RuleIconSource source, RuleIllustration illustration, string label)
    {
        this.source = source;
        this.illustration = illustration;
        this.label = label;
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
            var pixels = illustration.Kind switch
            {
                RuleIllustrationKind.Technology => source.Technology(illustration.Index / 4, illustration.Index % 4),
                RuleIllustrationKind.Unit => source.Unit(illustration.Index),
                RuleIllustrationKind.Building => source.Building(illustration.Index),
                _ => null
            };
            if (pixels is null)
            { return; }
            var icon = new RuleIconControl
            {
                Width = illustration.Kind == RuleIllustrationKind.Unit ? 64 : 72,
                Height = illustration.Kind == RuleIllustrationKind.Unit ? 48 : 40
            };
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
