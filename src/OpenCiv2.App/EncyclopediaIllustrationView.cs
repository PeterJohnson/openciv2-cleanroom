using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Public rule art only. The topic and classification are retained values, not
/// a private book or live query. An explicit art refresh never rereads page text.</summary>
internal sealed class EncyclopediaIllustrationView : ContentControl
{
    private readonly RuleIconSource source;
    private readonly EncyclopediaPageTopic topic;
    private readonly (int Category, int Epoch)? classification;
    private readonly bool compact;
    private long version = -1;
    internal EncyclopediaIllustrationView(RuleIconSource source, EncyclopediaPageTopic topic,
        (int Category, int Epoch)? classification, bool compact = false)
    {
        this.source = source;
        this.topic = topic;
        this.classification = classification;
        this.compact = compact;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetAutomationId(this, "encyclopedia.art." + topic.Id);
        AutomationProperties.SetName(this, topic.Name + " illustration");
        Refresh();
    }
    internal void Refresh()
    {
        if (version == source.Version)
        { return; }
        version = source.Version;
        Content = null;
        IsVisible = false;
        try
        {
            int slot = topic.RuleSlot ?? -1;
            RgbaImage? illustration = compact ? null : topic.Kind switch
            {
                EncyclopediaKind.Advance when classification is { } tech => source.AdvanceArt(slot, topic.Name, tech.Category, tech.Epoch),
                EncyclopediaKind.Wonder => source.WonderArt(slot - 39, topic.Name),
                _ => null
            };
            RgbaImage? single = illustration ?? topic.Kind switch
            {
                EncyclopediaKind.Advance when classification is { } value => source.Technology(value.Category, value.Epoch),
                EncyclopediaKind.Improvement or EncyclopediaKind.Wonder => source.Building(slot),
                EncyclopediaKind.Unit => source.Unit(slot),
                EncyclopediaKind.Government => source.Government(slot),
                _ => null
            };
            var layers = topic.Kind == EncyclopediaKind.Terrain ? source.Terrain(slot) : single is null ? [] : new[] { single };
            if (layers.Count == 0)
            { return; }
            var logical = topic.Kind switch
            {
                EncyclopediaKind.Unit => new ArtPoint(64, 48),
                EncyclopediaKind.Terrain => new ArtPoint(64, 32),
                EncyclopediaKind.Government => new ArtPoint(34, 34),
                _ => new ArtPoint(36, 20)
            };
            double scale = compact ? Math.Min(36.0 / logical.X, 24.0 / logical.Y) : 2;
            if (illustration is not null)
            {
                logical = new(illustration.Width, illustration.Height);
                scale = Math.Min(108.0 / logical.X, 76.0 / logical.Y);
            }
            var grid = new Grid { Width = logical.X * scale, Height = logical.Y * scale };
            foreach (var image in layers)
            {
                var icon = new RuleIconControl { Width = grid.Width, Height = grid.Height };
                icon.Show(image, topic.Name);
                grid.Children.Add(icon);
            }
            Content = grid;
            IsVisible = true;
        }
        catch (Exception)
        {
            // Optional illustration failure must not erase authored prose, facts or choices.
            Content = new TextBlock { Text = "Artwork is unavailable." };
            IsVisible = true;
        }
    }
}
