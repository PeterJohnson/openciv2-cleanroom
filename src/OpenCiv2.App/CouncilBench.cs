using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Five original portraits. The host's existing choice buttons retain reply ownership.</summary>
internal sealed class CouncilBench : StackPanel
{
    private static readonly string[] names = ["Military", "Science", "Economic", "Foreign", "Domestic"];
    private readonly Border[] frames = new Border[5];
    private readonly TextBlock caption = new() { FontSize = 16, TextWrapping = TextWrapping.Wrap, Margin = new(10, 6) };
    internal int Chapter { get; private set; }
    internal string Caption => caption.Text ?? "";
    internal CouncilPresentation? PreviewContent { get; private set; }
    private Action<int>? navigate;
    internal void Playing(int page) => navigate?.Invoke(page);
    internal CouncilBench(CouncilPresentation? presentation, string prompt, IReadOnlyDictionary<int, DialogChoiceButton> buttons, CouncilPreview? preview, Action<CouncilPresentation> play)
    {
        Spacing = 8;
        AutomationProperties.SetAutomationId(this, "council.bench");
        var row = new Grid { ColumnDefinitions = new("*,*,*,*,*"), ColumnSpacing = 5, Margin = new(0, 0, 10, 0) };
        Children.Add(row);
        var stock = prompt.StartsWith("High Council\n", StringComparison.Ordinal);
        int active = Array.FindIndex(names, n => prompt.StartsWith("High Council — " + n, StringComparison.Ordinal));
        var facts = stock ? prompt.Split('\n', 6).Skip(1).ToArray() : [];
        for (int i = 0; i < 5; i++)
        {
            int index = i;
            var tile = frames[i] = new Border
            {
                Background = DesktopTheme.Ink,
                BorderThickness = new(3),
                Child = new StackPanel
                {
                    Children ={
                        new Viewbox { Height=112, Child=new Portrait(i) { Width=108,Height=112 } },
                        new TextBlock { Text=names[i], Foreground=DesktopTheme.Cream, HorizontalAlignment=HorizontalAlignment.Center, FontWeight=FontWeight.Bold, Margin=new(2,3) }
                    }
                }
            };
            Control entry = tile;
            if (stock && facts.Length == 5)
            {
                var summary = new Button { Padding = new(0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = tile };
                AutomationProperties.SetName(summary, names[i] + " advice");
                AutomationProperties.SetAutomationId(summary, "council.summary." + i);
                summary.Click += (_, _) => Speak(index, facts[index]);
                entry = summary;
            }
            else if (buttons.Count == 6)
            {
                var choice = buttons[index];
                choice.Template = new FuncControlTemplate<DialogChoiceButton>((_, _) => tile);
                entry = choice;
            }
            Grid.SetColumn(entry, index);
            row.Children.Add(entry);
        }
        Children.Add(new Border { Background = Brush.Parse("#f1e4c6"), Child = caption });
        var chapters = presentation?.Chapters;
        var counter = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 0) };
        void Select(int page)
        {
            Chapter = page;
            var part = chapters![page];
            counter.Text = $"{page + 1} of {chapters.Count}";
            var speaker = part.Advisor is { } id ? (int)id : PreviewContent is null ? active : -1;
            Speak(speaker, (speaker >= 0 ? names[speaker] + "  ·  " : "") + (part.Caption ?? "No caption available."));
        }
        if (chapters is { Count: > 0 })
        {
            navigate = Select;
            Select(0);
            if (chapters.Count > 1 || preview is not null)
            {
                var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                void Add(string label, string id, Func<int> page)
                {
                    var button = new Button { Content = label };
                    AutomationProperties.SetAutomationId(button, "council." + id);
                    button.Click += (_, _) => Select(page());
                    controls.Children.Add(button);
                }
                Add("Previous", "previous", () => Math.Max(0, Chapter - 1));
                Add("Next speaker", "next", () => Math.Min(chapters.Count - 1, Chapter + 1));
                Add("Replay advice", "replay", () => 0);
                controls.Children.Add(counter);
                controls.IsVisible = chapters.Count > 1;
                Children.Add(controls);
                if (preview is not null && presentation is not null)
                {
                    var settings = new StackPanel { Spacing = 4 };
                    var opinions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                    var fields = new List<ComboBox>();
                    ComboBox Field(StackPanel row, string label, string id, string[] options, int initial)
                    {
                        var field = new ComboBox { ItemsSource = options, SelectedIndex = initial, MinWidth = 92 };
                        AutomationProperties.SetName(field, label);
                        AutomationProperties.SetAutomationId(field, "council.preview." + id);
                        row.Children.Add(new StackPanel { Children = { new TextBlock { Text = label }, field } });
                        return field;
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        fields.Add(Field(opinions, names[i], i.ToString(), Enumerable.Range(1, i == 4 ? 6 : 7).Select(n => n.ToString()).ToArray(), preview.Opinion(i) - 1));
                    }

                    settings.Children.Add(opinions);
                    var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                    var era = Field(actions, "Era", "era", ["Early", "Middle", "Late"], preview.Era);
                    var speaker = Field(actions, "Speaker", "speaker", [.. names, "Anarchy"], active < 0 ? 5 : active);
                    void ActionButton(string label, string key, bool reset)
                    {
                        var button = new Button { Content = label, VerticalAlignment = VerticalAlignment.Bottom };
                        AutomationProperties.SetAutomationId(button, "council.preview." + key);
                        button.Click += (_, _) =>
                        {
                            if (!IsEffectivelyVisible || !IsEffectivelyEnabled || era.SelectedIndex < 0 || speaker.SelectedIndex < 0 || fields.Any(c => c.SelectedIndex < 0))
                            {
                                return;
                            }

                            PreviewContent = reset ? null : presentation with { Chapters = preview.Select(era.SelectedIndex, speaker.SelectedIndex, fields.Select(c => c.SelectedIndex + 1).ToArray()) };
                            var content = PreviewContent ?? presentation;
                            chapters = content.Chapters;
                            controls.IsVisible = chapters.Count > 1;
                            Select(0);
                            play(content);
                        };
                        actions.Children.Add(button);
                    }
                    ActionButton("Preview", "show", false);
                    ActionButton("Actual advice", "reset", true);
                    settings.Children.Add(actions);
                    Children.Add(new Expander { Header = "Cheat preview · local opinions", IsExpanded = true, Content = settings });
                }
            }
        }
        else if (facts.Length == 5)
        {
            Speak(0, facts[0]);
        }
        else
        {
            Speak(active, prompt);
        }
    }
    private void Speak(int index, string text)
    {
        for (int i = 0; i < 5; i++)
        {
            frames[i].BorderBrush = i == index ? DesktopTheme.Gold : DesktopTheme.Ink;
            frames[i].Opacity = i == index || index < 0 ? 1 : .79;
        }
        caption.Text = text;
    }
    private sealed class Portrait(int id) : Control
    {
        public override void Render(DrawingContext c)
        {
            string[] coat = ["#963634", "#2b6b6d", "#73518c", "#395493", "#458046"];
            string[] skin = ["#be7648", "#efb47c", "#8c543b", "#d59773", "#995338"];
            string[] hair = ["#473131", "#d8c7aa", "#1b1822", "#712f22", "#28202c"];
            string face = skin[id], ink = hair[id];
            const string gold = "#efbb60", dark = "#2e1e27";
            using var clip = c.PushClip(new Rect(Bounds.Size));
            c.DrawRectangle(DesktopTheme.Gradient("#293042", coat[id]), null, new Rect(Bounds.Size));
            void Oval(string s, int x, int y, int w, int h) => c.DrawEllipse(Brush.Parse(s), null, new(x, y), w, h);
            void Stroke(string s, double x, double y, double u, double v, double w = 2) => c.DrawLine(new Pen(Brush.Parse(s), w), new(x, y), new(u, v));
            Oval("#45ffdf85", 54, 49, 43, 43);
            Oval(ink, 54, 43, id == 3 ? 33 : 28, id == 3 ? 42 : 33);
            if (id == 4)
            {
                Oval(ink, 54, 15, 19, 15);
            }

            Oval(dark, 54, 114, 56, 37);
            Oval(coat[id], 54, 115, 55, 34);
            Stroke(face, 54, 68, 54, 92, 23);
            foreach (int d in new[] { -1, 1 })
            {
                Oval(face, 54 + d * 24, 51, 5, 8);
                Oval(gold, 54 + d * 25, 61, 2, id == 3 || id == 4 ? 6 : 2);
                Stroke(gold, 54 + d * 22, 81, 54, 103, 4);
                Stroke(dark, 54 + d * 25, 83, 54 + d * 6, 104);
            }
            Oval(face, 54, 48, 24, 31);
            Oval(ink, 53, 23, 24, 10);
            if (id == 0)
            {
                Oval("#243d51", 54, 23, 31, 15);
                Stroke(gold, 26, 28, 82, 28, 5);
                Oval(gold, 54, 19, 5, 6);
                foreach (int x in new[] { 17, 91 })
                {
                    Oval(gold, x, 92, 11, 4);
                }
            }
            if (id == 1)
            {
                for (int x = 0; x < 7; x++)
                {
                    Oval(ink, 29 + 8 * x, 25 - x * (6 - x), 8, 10);
                }
            }

            if (id == 2)
            { Oval("#7f3439", 54, 22, 30, 14); Stroke(gold, 27, 30, 81, 30, 4); }
            if (id == 3)
            {
                for (int i = 0; i < 4; i++)
                {
                    Oval(ink, 33 + 4 * i, 41 - 6 * i, 7, 10);
                }
            }

            if (id == 4)
            {
                Stroke(gold, 32, 27, 74, 27, 3);
            }

            foreach (int d in new[] { -1, 1 })
            {
                int x = 54 + d * 10;
                Stroke(dark, x - 5, 42, x + 5, 41, 2);
                Oval("#ffefdb", x, 48, 5, 2);
                Oval(dark, x + id % 3 - 1, 48, 2, 3);
                if (id == 1)
                {
                    c.DrawEllipse(null, new Pen(Brush.Parse(dark), 2), new(x, 49), 9, 8);
                }
            }
            Stroke("#884432", 54, 50, 51, 57);
            Stroke("#884432", 51, 57, 56, 57);
            Stroke("#692f35", 48, 64, 54, 66);
            Stroke("#692f35", 54, 66, 61, 63);
            if (id == 0)
            { Oval(ink, 48, 61, 7, 3); Oval(ink, 60, 61, 7, 3); }
            if (id == 1 || id == 2)
            {
                Oval(ink, 54, 75, id == 1 ? 16 : 9, 8);
            }

            Oval(gold, 54, 102, 6, 6);
            Oval(dark, 54, 102, 3, 3);
        }
    }
}
