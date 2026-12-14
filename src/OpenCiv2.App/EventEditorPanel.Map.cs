using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using OpenCiv2.App.Map;
using OpenCiv2.Contracts;
using OpenCiv2.MapRendering;

namespace OpenCiv2.App;

internal sealed partial class EventEditorPanel
{
    private TextBox? pickField;
    private void BeginPick(TextBox field, int minimum, int maximum)
    {
        if (map?.Scene is not { } scene || draft is null || pickField is not null)
        { feedback.Text = "The map is unavailable. Enter coordinate pairs in the field."; return; }
        var points = new List<MapPoint>();
        var count = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var canvas = new EventMap(map, scene, points, maximum == 4) { Height = 214, ClipToBounds = true, Focusable = true };
        var accept = Button("pick-use", "Use selection", () =>
        {
            if (points.Count >= minimum && ReferenceEquals(scene, map.Scene))
            { field.Text = Points(points); CancelPick(); }
        });
        var undo = new Button { Content = "Undo point", Margin = new(0, 0, 8, 0) };
        Add("pick-undo", undo);
        undo.Click += (_, _) => { if (points.Count > 0) { points.RemoveAt(points.Count - 1); Update(); } };
        canvas.Chosen += AddPoint;
        var cancelPick = Button("pick-cancel", "Cancel selection", () => CancelPick());
        Add("pick-map", canvas);
        AutomationProperties.SetName(canvas, "Event map. Arrows move, Space selects. Manual coordinates remain available after cancelling.");
        pickField = field;
        picking.Children.Add(count);
        picking.Children.Add(canvas);
        picking.Children.Add(new WrapPanel { Children = { accept, undo, cancelPick } });
        form.IsVisible = help.IsVisible = false;
        picking.IsVisible = true;
        Refresh();
        Update();
        canvas.Focus();
        picking.BringIntoView();

        void AddPoint(MapPoint point)
        {
            if (points.Count == maximum)
            {
                if (maximum > 1)
                { return; }
                points.Clear();
            }
            points.Add(point);
            Update();
        }
        void Update()
        {
            string instruction = maximum switch
            {
                4 => "Select four corners in order around the boundary",
                1 => "Select the destination",
                _ => "Select one to ten locations in order"
            };
            count.Text = $"{instruction}   {points.Count}/{maximum}   {Points(points)}";
            undo.IsEnabled = points.Count != 0;
            accept.IsEnabled = points.Count >= minimum;
            canvas.InvalidateVisual();
        }
    }

    private bool EndPick()
    {
        if (pickField is null)
        { return false; }
        pickField = null;
        picking.IsVisible = false;
        picking.Children.Clear();
        foreach (string id in new[] { "pick-map", "pick-use", "pick-undo", "pick-cancel" })
        { Controls.Remove(id); }
        form.IsVisible = help.IsVisible = true;
        return true;
    }

    internal bool CancelPick()
    {
        var field = pickField;
        if (field is null || !EndPick())
        { return false; }
        Refresh();
        field.Focus();
        field.BringIntoView();
        return true;
    }

    private sealed class EventMap(MapControl map, MapScene scene, List<MapPoint> points, bool rectangle) : Control
    {
        internal event Action<MapPoint>? Chosen;
        private MapPoint? cursor;
        public override void Render(DrawingContext context)
        {
            if (!ReferenceEquals(map.Scene, scene))
            { return; }
            map.DrawSupport(context, Bounds.Size);
            var box = MapOverviewGeometry.Inner(scene.Map, Bounds.Width, Bounds.Height);
            Point Position(MapPoint point)
            {
                var p = MapOverviewGeometry.CenterOf(scene.Map, box, point);
                return new(p.X, p.Y);
            }
            var line = new Pen(DesktopTheme.Gold, 2);
            if (rectangle)
            {
                for (int i = 1; i < points.Count; ++i)
                { context.DrawLine(line, Position(points[i - 1]), Position(points[i])); }
                if (points.Count == 4)
                { context.DrawLine(line, Position(points[3]), Position(points[0])); }
            }
            foreach (var point in points)
            { context.DrawEllipse(DesktopTheme.Gold, new Pen(DesktopTheme.Ink, 1), Position(point), 4, 4); }
            if (cursor is { } selected)
            { context.DrawEllipse(null, new Pen(Brushes.White, 2), Position(selected), 6, 6); }
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || !ReferenceEquals(map.Scene, scene))
            { return; }
            e.Handled = true;
            var p = e.GetPosition(this);
            var box = MapOverviewGeometry.Inner(scene.Map, Bounds.Width, Bounds.Height);
            if (MapOverviewGeometry.Target(scene.Map, box, p.X, p.Y) is { } tile && scene.InRegion(tile))
            {
                Focus();
                cursor = tile;
                Chosen?.Invoke(tile);
                InvalidateVisual();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!ReferenceEquals(map.Scene, scene) || e.KeyModifiers != KeyModifiers.None)
            { return; }
            var point = cursor ?? map.Selection?.Position ?? new MapPoint(0, 0);
            int direction = e.Key switch { Key.Right => 1, Key.Down => 3, Key.Left => 5, Key.Up => 7, _ => -1 };
            if (direction >= 0)
            {
                var next = scene.Neighbor(point, direction) ?? point;
                if (scene.InRegion(next))
                { cursor = next; InvalidateVisual(); }
                e.Handled = true;
            }
            else if (e.Key == Key.Space && scene.InRegion(point))
            { Chosen?.Invoke(point); e.Handled = true; }
        }
    }
}
