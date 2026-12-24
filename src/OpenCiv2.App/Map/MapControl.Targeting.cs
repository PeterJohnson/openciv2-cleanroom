using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using OpenCiv2.Contracts;
using OpenCiv2.MapRendering;

namespace OpenCiv2.App.Map;

internal sealed partial class MapControl
{
    private readonly DispatcherTimer hold = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private static readonly Cursor TargetCursor = new(StandardCursorType.Cross);
    private (UnitTarget Unit, MapPoint Source, int Domain, ulong Revision)? actor;
    private bool arming;
    private MapPoint? destination;
    private MapPoint[] preview = [];
    internal bool Targeting { get; private set; }
    internal event Action<UnitTarget, MapPoint, bool>? DestinationRequested;
    internal event Action? DropCancelled;
    private int? dropRange;
    private static readonly Cursor InvalidTarget = new(StandardCursorType.No);
    internal bool Dropping => dropRange.HasValue;
    internal bool CanStartDrop(UnitSlot slot) => actor is { } a && a.Unit.Slot == slot;
    internal string? TargetHint => dropRange is { } range
        ? $"Paradrop · Range {range} · {DropHint() ?? "Choose a landing tile"} · Esc cancels" : null;

    private string? DropHint()
    {
        if (scene is null || destination is not { } tile || actor is not { } current || dropRange is not int range)
        {
            return null;
        }

        int dx = Math.Abs(tile.X - current.Source.X);
        if (!scene.Map.Flat)
        {
            dx = Math.Min(dx, scene.Map.Width - dx);
        }

        if ((dx + Math.Abs(tile.Y - current.Source.Y)) / 2 > range)
        {
            return "Out of range";
        }

        if (scene.Tile(tile).Terrain == 10)
        {
            return "Ocean";
        }

        if (scene.Objects(tile).Unit is { Target: null })
        {
            return "Occupied";
        }

        return null;
    }

    internal void StartDrop(int range)
    {
        if (actor is null || Dropping)
        {
            return;
        }

        CancelGesture();
        dropRange = range;
        Targeting = true;
        Cursor = TargetCursor;
        Focus();
    }
    internal object? TargetSnapshot => Targeting ? new { destination, preview, dropRange, hint = DropHint() } : null;

    internal void SetActor((UnitTarget Unit, MapPoint Source, int Domain, ulong Revision)? value)
    {
        if (actor == value)
        {
            return;
        }

        // N03 clock ticks publish new observations while the pointer is down.
        // Preserve capture for panning even if the tick lands between the
        // press and the first motion. Never convert a stale press to an order.
        bool samePan = NetworkDrag != null && pointer != null && !Targeting &&
            actor is { } previous && value is { } current &&
            previous.Unit == current.Unit && previous.Source == current.Source && previous.Domain == current.Domain;
        if (samePan)
        {
            hold.Stop();
            panOnly = true;
        }
        else
        { CancelGesture(); }
        actor = value;
    }

    internal void CancelGesture()
    {
        if (!PlayInput)
        {
            return;
        }

        ReleasePointer();
        if (Dropping)
        {
            dropRange = null;
            DropCancelled?.Invoke();
        }
        arming = Targeting = false;
        destination = null;
        preview = [];
        Cursor = null;
        InvalidateVisual();
    }

    private void ArmGoto()
    {
        hold.Stop();
        if (actor is null || pointer is null || dragged || !IsEffectivelyEnabled || !IsFocused)
        {
            CancelGesture();
            return;
        }
        Targeting = arming = true;
        pressedDirection = null;
        Cursor = TargetCursor;
        Preview(origin);
    }

    private void Preview(Point point)
    {
        var tile = scene?.Pick(camera, point.X, point.Y, terrainOnly: true)?.Position;
        if (destination == tile)
        {
            return;
        }

        destination = tile;
        if (Dropping)
        {
            Cursor = DropHint() is null ? TargetCursor : InvalidTarget;
        }

        preview = !Dropping && scene is not null && tile is { } goal && actor is { } active
            ? Route(scene, active.Source, goal, active.Domain) : [];
        InvalidateVisual();
    }

    // U03 local, uniform-cost reverse flood over W03 observations only. This
    // estimate neither enters the retained search cache nor predicts admission.
    private static MapPoint[] Route(MapScene map, MapPoint start, MapPoint goal, int domain)
    {
        if (!map.InRegion(goal) || map.Tile(goal).Terrain is null || goal == start)
        {
            return [];
        }

        Dictionary<MapPoint, int> distance = new() { [goal] = 0 };
        Queue<MapPoint> queue = new();
        queue.Enqueue(goal);
        while (queue.TryDequeue(out var point) && !distance.ContainsKey(start))
        {
            int next = distance[point] + 1;
            if (next >= 23)
            {
                break;
            }

            for (int i = 0; i < 8; i++)
            {
                if (map.Neighbor(point, i) is not { } at || distance.ContainsKey(at) ||
                    !map.InRegion(at) || map.Tile(at).Terrain is not byte terrain ||
                    at != start && domain != 1 && (domain == 2) != (terrain == 10))
                {
                    continue;
                }

                distance.Add(at, next);
                queue.Enqueue(at);
            }
        }
        if (!distance.TryGetValue(start, out int length))
        {
            return [];
        }

        var path = new MapPoint[length + 1];
        path[0] = start;
        for (int step = 1; step <= length; step++)
        {
            for (int i = 0; i < 8; i++)
            {
                if (map.Neighbor(path[step - 1], i) is { } at && distance.TryGetValue(at, out int cost) && cost == length - step)
                { path[step] = at; break; }
            }
        }
        return path;
    }

    private void DrawTarget(DrawingContext context)
    {
        if (!Targeting || scene is null || destination is not { } goal || !scene.InRegion(goal))
        {
            return;
        }

        var shadow = new Pen(Brushes.Black, 4);
        var line = new Pen(DropHint() is null ? Brushes.Gold : Brushes.OrangeRed, 2);
        using var clip = context.PushClip(new Rect(Bounds.Size));
        double period = scene.Map.Width * MapCamera.HalfWidth * camera.Zoom;
        for (int i = 1; i < preview.Length; i++)
        {
            var from = preview[i - 1];
            var to = preview[i];
            if (!scene.PermitsSegment(from, to, out int x))
            {
                continue;
            }

            foreach (double offset in Copies(camera.ScreenX(from.X)))
            {
                Point a = new(camera.ScreenX(from.X) + offset, camera.ScreenY(from.Y));
                Point b = new(camera.ScreenX(x) + offset, camera.ScreenY(to.Y));
                context.DrawLine(shadow, a, b);
                context.DrawLine(line, a, b);
            }
        }
        foreach (double offset in Copies(camera.ScreenX(goal.X)))
        {
            Point center = new(camera.ScreenX(goal.X) + offset, camera.ScreenY(goal.Y));
            context.DrawEllipse(null, shadow, center, 10, 10);
            context.DrawEllipse(null, line, center, 10, 10);
        }

        IEnumerable<double> Copies(double x)
        {
            if (scene.Map.Flat)
            { yield return 0; yield break; }
            double margin = 64 * camera.Zoom;
            for (double dx = period * Math.Floor((-margin - x) / period); x + dx <= Bounds.Width + margin; dx += period)
            {
                yield return dx;
            }
        }
    }
}
