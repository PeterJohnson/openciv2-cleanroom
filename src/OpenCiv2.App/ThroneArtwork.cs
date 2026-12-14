using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>P09 layer order with the supplied atlas's individually painted palace pieces.</summary>
internal sealed class ThroneArtwork
{
    private static readonly string[] pieces = ["throne", "dais", "columns", "arch", "rug", "brazier", "tapestry", "ceiling-medallion"];
    private static readonly string[] names = ["Throne", "Dais", "Columns", "Arch", "Rug", "Braziers", "Tapestry", "Medallion"];
    private static readonly string[] ornaments = ["Globe", "Horse", "Plant", "Mirror", "Bust", "Clock", "Fountain"];
    internal static string NameOf(int id) => id >= 100 ? ornaments[id - 100] : names[id];

    // Anchors are the horizontal center and baseline of each layer. Columns and lights flank the seat.
    private static readonly (int Id, int X, int Y, int Height)[] layers = [
        (6,320,280,241), (3,320,312,305), (2,148,323,316), (2,492,323,316),
        (7,320,85,76), (4,320,477,155), (1,320,369,96), (0,320,300,194),
        (5,194,348,103), (5,446,348,103), (100,74,345,86), (101,566,345,86),
        (102,45,416,91), (103,590,414,98), (104,141,395,70), (105,499,395,70), (106,320,475,97)
    ];
    private readonly Border focus = new()
    {
        BorderBrush = DesktopTheme.Gold,
        BorderThickness = new(4),
        CornerRadius = new(8),
        Background = Brush.Parse("#22ffdc61"),
        IsVisible = false
    };
    internal IllustratedScene Scene { get; } = new() { Width = 640, Height = 480, ClipToBounds = true };

    internal ThroneArtwork(ThronePresentation snapshot, RuleIconSource icons)
    {
        Scene.Place(icons.Artwork("resource/pv.dll/gifs/100")!, "Throne room", new(0, 0, 640, 480));
        var room = snapshot.Room;
        bool complete = room.Pieces.All(n => n >= 4);
        foreach (var (id, x, y, height) in layers)
        {
            string key;
            if (id >= 100)
            {
                if (!complete || !room.Overlays[id - 100])
                { continue; }
                key = $"palace/bonus-{id - 100}";
            }
            else
            {
                int level = room.Pieces[id];
                if (level is < 1 or > 4)
                { continue; }
                key = $"palace/{pieces[id]}-{level}";
            }
            var art = icons.Artwork(key)!;
            double width = height * (double)art.Width / art.Height;
            Scene.Place(art, NameOf(id), new(x - width / 2, y - height, width, height));
        }
        Scene.Children.Add(focus);
    }

    internal void Highlight(int id)
    {
        var (_, x, y, height) = layers.First(l => l.Id == id);
        focus.Width = id switch { 1 => 262, 3 => 352, 4 => 400, 6 => 152, _ => 98 };
        focus.Height = height;
        Canvas.SetLeft(focus, x - focus.Width / 2);
        Canvas.SetTop(focus, y - height);
        focus.IsVisible = true;
    }
}
