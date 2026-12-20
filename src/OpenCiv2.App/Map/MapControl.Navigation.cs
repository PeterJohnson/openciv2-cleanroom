using Avalonia;
using Avalonia.Threading;
using OpenCiv2.Contracts;

namespace OpenCiv2.App.Map;

internal sealed partial class MapControl
{
    private readonly DispatcherTimer edgeScroll = new();
    private MapPoint? acceptedTile;
    private ulong acceptedRevision;
    private Point edgePoint;
    private bool navigation;
    internal event Action<MapPoint>? TerrainHelpRequested;

    internal void SetNavigation(bool enabled)
    {
        navigation = enabled;
        if (!enabled)
        {
            acceptedTile = null;
            edgeScroll.Stop();
        }
    }

    private Vector EdgeDirection(Point point)
    {
        const double border = 9;
        if (!navigation || !PlayInput || !IsEffectivelyEnabled || !IsEffectivelyVisible || !IsPointerOver ||
            pointer is not null || scene is null || Targeting || host is not Avalonia.Controls.Window { IsActive: true } ||
            !new Rect(Bounds.Size).Contains(point))
        {
            return default;
        }

        return new(point.X < border ? 1 : point.X > Bounds.Width - border ? -1 : 0,
            point.Y < border ? 1 : point.Y > Bounds.Height - border ? -1 : 0);
    }

    private void TrackEdge(Point point)
    {
        edgePoint = point;
        if (EdgeDirection(point) == default)
        {
            edgeScroll.Stop();
        }
        else if (!edgeScroll.IsEnabled)
        {
            // Allow crossing the map into the menus and status panel.
            edgeScroll.Interval = TimeSpan.FromMilliseconds(300);
            edgeScroll.Start();
        }
    }

    private void ScrollEdge()
    {
        var direction = EdgeDirection(edgePoint);
        if (direction == default)
        {
            edgeScroll.Stop();
            return;
        }
        var previous = camera;
        Pan(direction.X * 12, direction.Y * 12);
        if (camera == previous)
        {
            edgeScroll.Stop();
            return;
        }
        Hover(scene?.Pick(camera, edgePoint.X, edgePoint.Y, terrainOnly: display.Bare, art: painter.SelectedArt));
        edgeScroll.Interval = TimeSpan.FromMilliseconds(40);
    }
}
