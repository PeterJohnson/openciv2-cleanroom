using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class NewGameView
{
    private readonly RuleIconSource icons;

    private readonly RuleIconControl questionArt = new() { Height = 46, Margin = new(0, 0, 6, 0), IsVisible = false };
    private OpenCiv2.Formats.Graphics.RgbaImage? SetupImage(string? id)
    {
        int resource = id switch
        {
            "size" or "custom-size" => 901,
            "parameter.LandForm" => 902,
            "difficulty" => 903,
            "opponents" => 904,
            string stage when stage.StartsWith("opponent.", StringComparison.Ordinal) || stage.StartsWith("hotseat-opponent.", StringComparison.Ordinal) => 904,
            "barbarians" => 905,
            "acceleration" => 906,
            "tribe" or "hotseat-tribe" or "gender" or "style" => 907,
            "rules" or "advanced" => 908,
            "parameter.LandMass" => 909,
            "parameter.Climate" => 912,
            "parameter.Age" => 910,
            "parameter.Temperature" => 911,
            "hotseat-world" or "hotseat-count" => 913,
            _ => 0
        };
        return resource == 0 ? null : icons.Artwork($"resource/intro.dll/gifs/{resource}");
    }

    private void Illustrate(ListBox list, SetupPrompt question)
    {
        if (question.Id == "size")
        {
            // Areas are nominal tile counts. The F05 map stores doubled X.
            var sizesList = new List<ListBoxItem>();
            foreach (var option in question.Options)
            {
                var row = new Grid { ColumnDefinitions = new("102,*,155"), ColumnSpacing = 10 };
                bool preset = option.Id is >= 0 and <= 2;
                var (width, height) = WorldSetupOperations.PresetDimensions(option.Id);
                string dimensions = "20–250 per side", area = "1,000–10,000 tiles";
                if (preset)
                {
                    dimensions = $"{width} × {height}";
                    area = $"{width * height:N0} tiles";
                }
                var name = new TextBlock { Text = option.Label.Split(' ')[0], FontFamily = DesktopTheme.Display, FontWeight = FontWeight.Bold };
                var scale = new StackPanel { Spacing = 4 };
                scale.Children.Add(new TextBlock { Text = dimensions, FontSize = 15 });
                if (preset)
                {
                    scale.Children.Add(new Border
                    {
                        Height = 5,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Width = width * height / 42.0,
                        Background = DesktopTheme.Gradient("#EBC77B", "#9D682D")
                    });
                }
                var count = new TextBlock { Text = area, HorizontalAlignment = HorizontalAlignment.Right };
                Grid.SetColumn(scale, 1);
                Grid.SetColumn(count, 2);
                row.Children.Add(name);
                row.Children.Add(scale);
                row.Children.Add(count);
                var item = new ListBoxItem { Content = row, Padding = new(14, 10), HorizontalContentAlignment = HorizontalAlignment.Stretch };
                AutomationProperties.SetName(item, $"{option.Label}, {dimensions}, {area}");
                sizesList.Add(item);
            }
            int selected = list.SelectedIndex;
            list.ItemsSource = sizesList;
            list.SelectedIndex = selected;
            return;
        }
        if (question.Id is "tribe" or "hotseat-tribe" or "scenario-civilization" or "scenario-human")
        {
            var monogram = new TextBlock
            {
                FontSize = 24,
                FontFamily = DesktopTheme.Display,
                Foreground = DesktopTheme.Gold,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var seal = new Border
            {
                Child = monogram,
                Width = 50,
                Height = 50,
                CornerRadius = new(25),
                BorderThickness = new(3),
                BorderBrush = DesktopTheme.Gold,
                Background = DesktopTheme.Highlight
            };
            var label = new TextBlock
            {
                FontSize = 18,
                FontFamily = DesktopTheme.Display,
                Foreground = DesktopTheme.Ink,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(label, 1);
            body.Children.Add(new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 12, Children = { seal, label } });
            list.MaxHeight = 235;
            void Update()
            {
                if (list.SelectedIndex < 0)
                {
                    return;
                }

                var option = question.Options[list.SelectedIndex];
                monogram.Text = System.Globalization.StringInfo.GetNextTextElement(option.Label);
                seal.Child = icons.Leader(option.Portrait) is { } portrait
                    ? RuleIconControl.Picture(portrait, option.Leader ?? option.Label, 36, 44) : monogram;
                label.Text = string.IsNullOrEmpty(option.Leader) ? option.Label : $"{option.Leader}  ·  {option.Label}";
            }
            list.SelectionChanged += (_, _) => Update();
            Update();
        }
        if (question.Id != "style" && !question.Id.StartsWith("parameter.", StringComparison.Ordinal))
        {
            return;
        }

        var rows = new List<ListBoxItem>();
        foreach (var option in question.Options)
        {
            var card = new StackPanel { Width = 128, Spacing = 8 };
            if (question.Id == "style" && icons.City(option.Id) is { } city)
            {
                var icon = new RuleIconControl { Width = 112, Height = 84, HorizontalAlignment = HorizontalAlignment.Center };
                icon.Show(city, option.Label);
                card.Children.Add(icon);
            }
            else if (option.Id == 3 && question.Id != "style")
            {
                card.Children.Add(new TextBlock
                {
                    Text = "?",
                    FontSize = 55,
                    Height = 84,
                    TextAlignment = TextAlignment.Center,
                    FontFamily = DesktopTheme.Display
                });
            }
            else
            {
                card.Children.Add(new SetupVignette(question.Id, option.Id) { Height = 84 });
            }

            card.Children.Add(new TextBlock { Text = option.Label, TextAlignment = TextAlignment.Center, FontSize = 15 });
            var item = new ListBoxItem { Content = card, Padding = new(8, 10) };
            AutomationProperties.SetName(item, option.Label);
            rows.Add(item);
        }
        int index = list.SelectedIndex;
        list.ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Orientation = Orientation.Horizontal });
        list.ItemsSource = rows;
        list.SelectedIndex = index;
    }

    // Fixed illustrations. No map creation, candidate access or gameplay draws.
    private sealed class SetupVignette(string stage, int choice) : Control
    {
        public override void Render(DrawingContext dc)
        {
            var land = Brush.Parse(stage switch
            {
                "parameter.Climate" => new[] { "#D9AF68", "#869952", "#39805F" }[choice],
                "parameter.Temperature" => new[] { "#E3ECDF", "#71995E", "#B9A14B" }[choice],
                _ => "#7E9657"
            });
            dc.DrawRectangle(DesktopTheme.Gradient("#5E8FAD", "#FFD397", "#36828D", "#225273"), null, new Rect(Bounds.Size));
            dc.DrawEllipse(Brush.Parse("#FFE9A3"), null, new(99, 22), 12, 12);
            int count = stage == "parameter.LandForm" ? 3 - choice : 1;
            double radius = stage == "parameter.LandMass" ? 25 + choice * 17 : 57;
            for (int i = 0; i < count; i++)
            {
                double x = 64 + (i - (count - 1) * .5) * 120 / count;
                double y = 53 + i % 2 * 9;
                dc.DrawEllipse(DesktopTheme.Gold, null, new(x, y + 2), radius / count, 14 / count);
                dc.DrawEllipse(land, null, new(x, y), radius / count, 14 / count);
                if (stage == "style")
                {
                    for (int j = 0; j < 4; j++)
                    {
                        double left = 32 + j * 16;
                        double top = 27 + (j * 13 + choice * 7) % 15;
                        dc.DrawRectangle(DesktopTheme.Cream, null, new Rect(left, top, 15, 55 - top));
                        dc.DrawRectangle(DesktopTheme.Ink, null, new Rect(left + 5, 46, 5, 9));
                        Roof(left, top, 15, 4 + choice * 3, Brush.Parse("#9F5035"));
                    }
                    continue;
                }
                double height = stage == "parameter.Age" ? 39 - choice * 13 : 26;
                Roof(x - radius * .68 / count, y, radius / count, height / count, Brush.Parse("#475B56"));
                Roof(x - radius * .26 / count, y + 3, radius * .8 / count, height * .74 / count, land);
                if (stage == "parameter.Temperature" && choice == 0)
                {
                    Roof(x - radius * .35, y - 17, radius * .34, 9, Brushes.White);
                }

                if (stage == "parameter.Climate" && choice > 0)
                {
                    for (int j = 0; j < choice * 4; j++)
                    {
                        Roof(27 + j * 9, 59 - j % 3 * 3, 11, 15, Brush.Parse("#164837"));
                    }
                }
            }
            void Roof(double left, double y, double width, double height, IBrush fill)
            {
                var shape = new StreamGeometry();
                using (var path = shape.Open())
                {
                    path.BeginFigure(new(left, y), true);
                    path.LineTo(new(left + width / 2, y - height));
                    path.LineTo(new(left + width, y));
                    path.EndFigure(true);
                }
                dc.DrawGeometry(fill, null, shape);
            }
        }
    }
}
