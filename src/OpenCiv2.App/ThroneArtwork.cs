using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>P09 replacement artwork. The slot numbers belong to the saved room, not the draw order.</summary>
internal sealed class ThroneArtwork
{
    private static readonly string[] pieces = ["arch", "rug", "dais", "columns", "tapestry", "brazier", "throne", "ceiling-medallion"];
    private static readonly string[] names = ["Arch", "Rug", "Dais", "Columns", "Tapestry", "Braziers", "Throne", "Medallion"];
    private static readonly string[] ornaments = ["Globe", "Horse", "Plant", "Mirror", "Bust", "Clock", "Fountain"];
    internal static bool Available(RuleIconSource? icons) =>
        icons?.Artwork("resource/pv.dll/gifs/100") is not null &&
        pieces.All(piece => Enumerable.Range(1, 4).All(level => icons.Artwork($"palace/{piece}-{level}") is not null)) &&
        Enumerable.Range(0, 7).All(i => icons.Artwork($"palace/bonus-{i}") is not null);

    internal static string NameOf(int id) => id >= 100 ? ornaments[id - 100] : names[id];

    // Fit to the hall's centerline and floor. Width and height are limits for all four levels.
    private readonly record struct Mount(int Id, int Center, int Base, int Width, int Height);
    private static readonly Mount[] mounts = [
        new(7,320,88,76,76), new(0,320,317,256,262), new(4,320,266,148,151),
        new(3,136,360,134,196), new(3,504,360,134,196),
        new(1,320,455,316,129), new(2,320,399,270,129), new(6,320,365,128,164),
        new(5,164,419,72,114), new(5,476,419,72,114),
        new(100,54,440,54,52), new(101,112,440,54,52), new(102,225,448,54,52),
        new(103,320,448,54,52), new(104,415,448,54,52), new(105,528,440,54,52), new(106,586,440,54,52)
    ];

    private readonly List<(Mount Mount, RuleIconControl Icon, int Level)> layers = [];
    private readonly List<Border> outlines = [];
    private readonly RuleIconSource icons;
    private int selected = -1;
    internal IllustratedScene Scene { get; } = new() { Width = 640, Height = 480, ClipToBounds = true };

    internal ThroneArtwork(ThronePresentation snapshot, RuleIconSource icons)
    {
        this.icons = icons;
        Scene.Place(icons.Artwork("resource/pv.dll/gifs/100")!, "Throne room", new(0, 0, 640, 480));
        var room = snapshot.Room;
        bool complete = room.Pieces.All(n => n >= 4);
        foreach (var mount in mounts)
        {
            int id = mount.Id;
            int level = id < 100 ? room.Pieces[id] : complete && room.Overlays[id - 100] ? 1 : 0;
            var icon = new RuleIconControl();
            Scene.Children.Add(icon);
            layers.Add((mount, icon, level));
            SetPiece(mount, icon, level);
        }
    }

    private void SetPiece(Mount mount, RuleIconControl icon, int level)
    {
        int id = mount.Id;
        var art = level is < 1 or > 4 ? null : icons.Artwork(id >= 100
            ? $"palace/bonus-{id - 100}" : $"palace/{pieces[id]}-{level}");
        icon.Show(art, NameOf(id));
        if (art is null)
        { return; }
        double scale = Math.Min((double)mount.Width / art.Width, (double)mount.Height / art.Height);
        icon.Width = art.Width * scale;
        icon.Height = art.Height * scale;
        Canvas.SetLeft(icon, mount.Center - icon.Width / 2);
        Canvas.SetTop(icon, mount.Base - icon.Height);
    }

    // Preview the offered upgrade in place, including both sides of a paired furnishing.
    internal void Highlight(int id)
    {
        if (selected == id)
        { return; }
        foreach (var outline in outlines)
        { Scene.Children.Remove(outline); }
        outlines.Clear();
        foreach (var (mount, icon, level) in layers)
        {
            if (mount.Id == selected)
            { SetPiece(mount, icon, level); }
            if (mount.Id != id)
            { continue; }
            SetPiece(mount, icon, level + 1);
            var frame = new Border
            {
                BorderBrush = DesktopTheme.Gold,
                BorderThickness = new(3),
                CornerRadius = new(6),
                IsHitTestVisible = false,
                Width = icon.Width + 8,
                Height = icon.Height + 8
            };
            Canvas.SetLeft(frame, Canvas.GetLeft(icon) - 4);
            Canvas.SetTop(frame, Canvas.GetTop(icon) - 4);
            Scene.Children.Add(frame);
            outlines.Add(frame);
        }
        selected = id;
    }
}
