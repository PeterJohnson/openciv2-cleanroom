using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>One illustrated entry per public elimination record supplied by the outcome.</summary>
internal sealed class ConquestRoll : WrapPanel
{
    internal ConquestRoll(IEnumerable<ConquestPortrait> entries, RuleIconSource? icons = null)
    {
        foreach (var entry in entries)
        {
            Control medal = icons?.Leader(entry.Portrait) is { } leader
                ? RuleIconControl.Picture(leader, entry.People, 64, 78) : new Cameo(entry.Portrait) { Width = 72, Height = 78 };
            AutomationProperties.SetName(medal, $"{entry.People}, portrait {entry.Portrait}");
            Children.Add(new Border
            {
                Background = DesktopTheme.Ink,
                Padding = new(4),
                Margin = new(2),
                Width = 202,
                Child = new DockPanel
                {
                    LastChildFill = true,
                    Children =
                    {
                        medal,
                        new StackPanel
                        {
                            VerticalAlignment=VerticalAlignment.Center,
                            Margin=new(4,0), Spacing=4,
                            Children=
                            {
                                new TextBlock { Text=entry.People,TextWrapping=TextWrapping.Wrap,Foreground=DesktopTheme.Cream,FontWeight=FontWeight.Bold },
                                new TextBlock { Text=entry.Year,Foreground=DesktopTheme.Gold,TextWrapping=TextWrapping.Wrap }
                            }
                        }
                    }
                }
            });
        }
    }

    // Original medallions distinguish the recorded portrait indices without requiring a portrait library.
    internal sealed class Cameo(byte identity) : Control
    {
        public override void Render(DrawingContext c)
        {
            var gold = DesktopTheme.Gold;
            var bronze = Brush.Parse("#bb753e");
            var light = Brush.Parse("#ffe2a3");
            var shadow = Brush.Parse("#6e3a26");
            var dark = DesktopTheme.Ink;
            c.DrawEllipse(bronze, new Pen(gold, 2), new(36, 39), 34, 34);
            c.DrawEllipse(shadow, new Pen(light, 1), new(36, 39), 30, 30);
            for (int i = 0; i < 32; i++)
            {
                double a = i * Math.PI / 16;
                c.DrawEllipse(light, null, new(36 + 32 * Math.Cos(a), 39 + 32 * Math.Sin(a)), .8, .8);
            }
            using var clip = c.PushGeometryClip(new EllipseGeometry(new Rect(6, 9, 60, 60)));
            c.DrawEllipse(gold, null, new(35, 72), 25, 17);
            c.DrawRectangle(gold, null, new Rect(28, 41, 14, 18));
            c.DrawEllipse(light, null, new(36, 36), 14, 18);
            c.DrawEllipse(gold, null, new(38, 36), 11, 17);
            c.DrawEllipse(bronze, null, new(28, 37), 4, 5);
            c.DrawEllipse(dark, null, new(45, 32), 1.4, 1.4);
            c.DrawLine(new Pen(light, 3), new(48, 33), new(52 + identity % 3, 40));
            c.DrawLine(new Pen(shadow, 1.4), new(44, 45), new(48, 45));
            var hair = identity % 3 == 0 ? light : bronze;
            c.DrawEllipse(hair, null, new(26, 29), 9, 11);
            for (int i = 0; i < 6; i++)
            {
                c.DrawEllipse(hair, null, new(22 + 5 * i, 26 - i * (5 - i)), 4, 5);
            }

            if ((identity & 1) != 0)
            {
                c.DrawEllipse(hair, null, new(20, 45), 7, 15);
                c.DrawEllipse(light, null, new(28, 42), 2, 4);
            }
            if ((identity & 2) != 0)
            {
                c.DrawRectangle(bronze, null, new Rect(17, 18, 34, 9), 3, 3);
                c.DrawLine(new Pen(light, 2), new(18, 26), new(50, 26));
                c.DrawEllipse(dark, null, new(43, 22), 3, 3);
            }
            if ((identity & 4) != 0)
            {
                c.DrawEllipse(bronze, null, new(41, 51), 7, 6);
            }

            c.DrawLine(new Pen(shadow, 2), new(22, 58), new(40, 70));
        }
    }
}
