using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class EncyclopediaView
{
    // A focus graph uses direct rule edges. Duplicate prerequisites occupy
    // separate rows and cycles can only advance by an explicit user action.
    private Control Relationships(EncyclopediaPages pages, EncyclopediaPage page, IReadOnlyList<EncyclopediaTreeNode> tree)
    {
        var root = tree[0];
        var chart = new TechnologyChart();
        AutomationProperties.SetAutomationId(chart, "encyclopedia.tree.graph");
        var left = new StackPanel { Spacing = 9, VerticalAlignment = VerticalAlignment.Center };
        var right = new StackPanel { Spacing = 9, VerticalAlignment = VerticalAlignment.Center };
        var center = Node(root.Link, root.Known, true);
        center.VerticalAlignment = VerticalAlignment.Center;
        chart.AddColumn(left, 0);
        chart.AddColumn(center, 1);
        chart.AddColumn(right, 2);
        foreach (int prior in root.Prerequisites)
        {
            var node = tree.First(a => a.Advance == prior);
            left.Children.Add(Node(node.Link, node.Known));
        }
        var unlocks = new WrapPanel();
        foreach (var next in pages.Unlocks(page.Topic.Id))
        {
            if (next.Kind != EncyclopediaKind.Advance)
            {
                var item = Link(next.Target);
                item.Margin = new(0, 0, 6, 6);
                unlocks.Children.Add(item);
                continue;
            }
            var branch = new StackPanel { Spacing = 3 };
            branch.Children.Add(Node(next.Target, next.Known));
            if (next.AlsoRequires is { } additional)
            {
                branch.Children.Add(Text("Also requires", 12, true));
                branch.Children.Add(Link(additional));
            }
            right.Children.Add(branch);
        }

        if (right.Children.Count > 2)
        {
            left.VerticalAlignment = VerticalAlignment.Top;
            center.VerticalAlignment = VerticalAlignment.Top;
            center.Margin = new(0, 44, 0, 0);
        }
        var headings = new Grid { ColumnDefinitions = new("*,*,*"), ColumnSpacing = 28 };
        foreach (var (column, label) in new[] { (0, "Requires"), (1, "Selected advance"), (2, "Leads to") })
        {
            var text = Text(label, 14, true);
            text.TextAlignment = TextAlignment.Center;
            text.Foreground = DesktopTheme.Cream;
            Grid.SetColumn(text, column);
            headings.Children.Add(text);
        }
        var result = new StackPanel { Spacing = 10 };
        result.Children.Add(new Border { Background = DesktopTheme.Highlight, Padding = new(0, 6), Child = headings });
        result.Children.Add(chart);
        if (left.Children.Count == 0)
        {
            left.Children.Add(Text("No prerequisites"));
        }

        if (right.Children.Count == 0)
        {
            right.Children.Add(Text("No further advances"));
        }

        if (unlocks.Children.Count > 0)
        {
            result.Children.Add(Text("Unlocks", 18, true));
            result.Children.Add(unlocks);
        }
        if (tree.Count > 1)
        {
            var earlier = new StackPanel { Spacing = 4 };
            foreach (var ancestor in tree.Skip(1))
            {
                var row = new WrapPanel();
                row.Children.Add(Link(ancestor.Link));
                row.Children.Add(Text(ancestor.Prerequisites.Count == 0 ? "  •  no prerequisites" : "  requires  "));
                foreach (var prior in ancestor.Prerequisites)
                {
                    row.Children.Add(Link(pages.Link(EncyclopediaKind.Advance, prior)));
                }

                earlier.Children.Add(row);
            }
            result.Children.Add(new Expander { Header = "All earlier requirements", Content = earlier, HorizontalAlignment = HorizontalAlignment.Stretch });
        }
        return result;

        Control Node(EncyclopediaPageLink link, bool? known, bool current = false)
        {
            var panel = new StackPanel { Spacing = 4 };
            var name = Link(link);
            name.HorizontalAlignment = HorizontalAlignment.Stretch;
            if (name is Button button)
            {
                button.Padding = new(5, 6);
                button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                button.Background = current ? DesktopTheme.Gold : DesktopTheme.Cream;
            }
            panel.Children.Add(name);
            if (known is bool status)
            {
                var state = Text(status ? "Known" : "Not known", 13, true);
                state.Foreground = status ? DesktopTheme.Highlight : DesktopTheme.Ink;
                state.TextAlignment = TextAlignment.Center;
                panel.Children.Add(state);
            }
            if (!current && link.TopicId is { } id)
            {
                var explore = new Button
                {
                    Content = "Explore tree",
                    Padding = new(4, 3),
                    Background = DesktopTheme.Highlight,
                    Foreground = DesktopTheme.Cream,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Center
                };
                AutomationProperties.SetAutomationId(explore, "encyclopedia.branch." + id);
                AutomationProperties.SetName(explore, "Explore technology tree for " + link.Name);
                explore.Click += (_, _) => Navigate(id, true);
                panel.Children.Add(explore);
            }
            return new Border
            {
                Background = Brush.Parse("#E9DFC1"),
                BorderBrush = current ? DesktopTheme.Highlight : DesktopTheme.Gold,
                BorderThickness = new(current ? 3 : 1),
                Padding = new(4),
                Child = panel
            };
        }
    }

    private sealed class TechnologyChart : Grid
    {
        public TechnologyChart()
        {
            ColumnDefinitions = new("*,*,*");
            ColumnSpacing = 28;
        }
        public void AddColumn(Control control, int column)
        {
            SetColumn(control, column);
            Children.Add(control);
            if (column == 2)
            {
                var wires = new Connectors(this) { IsHitTestVisible = false };
                SetColumnSpan(wires, 3);
                Children.Add(wires);
            }
        }
    }
    private sealed class Connectors(TechnologyChart chart) : Control
    {
        public override void Render(DrawingContext context)
        {
            base.Render(context);
            var center = chart.Children[1].Bounds;
            var pen = new Pen(DesktopTheme.Highlight, 2);
            foreach (int side in new[] { 0, 2 })
            {
                var column = (StackPanel)chart.Children[side];
                foreach (var card in column.Children)
                {
                    if (card is TextBlock)
                    {
                        continue;
                    }

                    var node = card is StackPanel branch ? branch.Children[0] : card;
                    var y = column.Bounds.Y + card.Bounds.Y + (node == card ? 0 : node.Bounds.Y) + node.Bounds.Height / 2;
                    var start = side == 0 ? new Point(column.Bounds.Right, y) : new Point(center.Right, center.Center.Y);
                    var end = side == 0 ? new Point(center.X, center.Center.Y) : new Point(column.Bounds.X, y);
                    var elbow = new Point((start.X + end.X) / 2, start.Y);
                    var turn = new Point(elbow.X, end.Y);
                    context.DrawLine(pen, start, elbow);
                    context.DrawLine(pen, elbow, turn);
                    context.DrawLine(pen, turn, end);
                    context.DrawLine(pen, end, new Point(end.X - 6, end.Y - 4));
                    context.DrawLine(pen, end, new Point(end.X - 6, end.Y + 4));
                }
            }
        }
    }
}
