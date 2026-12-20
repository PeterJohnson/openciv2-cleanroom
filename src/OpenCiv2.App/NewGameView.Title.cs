using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OpenCiv2.App;

internal sealed partial class NewGameView
{
    private readonly Border backdrop = new() { IsVisible = false, IsHitTestVisible = false, Background = DesktopTheme.Ink };
    private readonly Grid stage = new() { Margin = new(22) };
    private readonly StackPanel footer = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly bool fullGraphics;
    private bool onTitle;

    private void Home()
    {
        message.Text = "";
        prompt = null;
        ResetPage();
        onTitle = true;
        var title = new TextBlock
        {
            Text = "OpenCiv2",
            FontSize = 59,
            FontWeight = FontWeight.Bold,
            FontFamily = DesktopTheme.Display,
            Foreground = DesktopTheme.Gradient("#FFF8DC", "#FFE09A", "#ECA74F"),
            HorizontalAlignment = HorizontalAlignment.Center,
            Effect = new DropShadowEffect { Color = Color.Parse("#070E1A"), OffsetY = 4, BlurRadius = 5 }
        };
        var panel = new StackPanel { Width = 324, Spacing = 2 };
        DesktopTheme.HighlightRows(panel);
        var small = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 4 };
        var buttons = new List<Button>();
        void Row(string id, string label, Action action, bool utility = false)
        {
            var row = new Button
            {
                Content = label,
                Background = Brushes.Transparent,
                Foreground = utility ? DesktopTheme.Gold : DesktopTheme.Cream,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new(1),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new(10, 1),
                Height = utility ? 32 : 37,
                FontFamily = DesktopTheme.Display,
                FontSize = utility ? 16 : 18,
                CornerRadius = new(0)
            };
            AutomationProperties.SetAutomationId(row, "setup." + id);
            controls.Add(id, row);
            row.Click += (_, _) =>
            {
                if (onTitle && controls.GetValueOrDefault(id) == row && packageEditor is null)
                {
                    action();
                }
            };
            (utility ? small : panel).Children.Add(row);
            buttons.Add(row);
        }
        panel.Children.Add(new TextBlock
        {
            Text = "Choose a Game",
            Foreground = DesktopTheme.Gold,
            FontFamily = DesktopTheme.Display,
            FontSize = 21,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        static Border Line() => new() { Height = 1, Background = DesktopTheme.Gold, Margin = new(4, 6) };
        panel.Children.Add(Line());
        Row("start", "Start a New Game", () => NewWorld(false, false));
        Row("custom", "Customize World", () => NewWorld(true, false));
        Row("map", "Start on a Premade World", () => FilePage("map"));
        Row("play-scenario", "Play a Scenario", () => FilePage("scenario"));
        Row("load-game", "Load a Saved Game", () => FilePage("save"));
        Row("local", "Hotseat", HotseatPage);
        if (SeamApp.OpenLobby != null)
        {
            Row("network", "TCP/IP Multiplayer", NetworkPage);
        }
        if (back is not null)
        {
            Row("return", "Return to Game", back);
        }

        panel.Children.Add(Line());
        Row("settings", "Settings", SettingsPage, true);
        Row("tools", "Tools", ToolsPage, true);
        Row("quit", "Quit", () => (TopLevel.GetTopLevel(this) as Window)?.Close(), true);
        panel.Children.Add(small);
        var page = new StackPanel { Spacing = 13, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        page.Children.Add(title);
        page.Children.Add(DesktopTheme.Frame(panel, true));
        var caption = new TextBlock
        {
            Text = fullGraphics ? "Full graphics" : "Preview graphics  ·  Open Settings for full graphics",
            FontSize = 14,
            Foreground = DesktopTheme.Cream,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
        page.Children.Add(new Border { Background = Brush.Parse("#D5142237"), Padding = new(12, 4), Child = caption, HorizontalAlignment = HorizontalAlignment.Center });
        page.KeyDown += (_, key) =>
        {
            if (!onTitle || key.KeyModifiers != KeyModifiers.None)
            {
                return;
            }

            int index = buttons.FindIndex(b => b.IsFocused);
            int next = key.Key switch
            {
                Key.Up or Key.Left => (index + buttons.Count - 1) % buttons.Count,
                Key.Down or Key.Right => (index + 1) % buttons.Count,
                Key.Home => 0,
                Key.End => buttons.Count - 1,
                _ => -1
            };
            if (next < 0)
            {
                return;
            }

            key.Handled = true;
            buttons[next].Focus(NavigationMethod.Directional);
        };
        stage.Children.Add(new Viewbox { Stretch = Stretch.Uniform, Child = page, MaxHeight = 690 });
        FocusLater(buttons[0]);
        if (!string.IsNullOrEmpty(feedback) && feedback != "Setup cancelled.")
        {
            string error = feedback;
            feedback = "";
            Reset("Unable to start", error);
            message.Text = error;
            Button("settings", "Review settings", SettingsPage);
            if (back is not null)
            {
                Button("return", "Return to Game", back);
            }

            Button("home", "Return to title", Home);
            FocusLater(controls["home"]);
            return;
        }
        feedback = "";
        if (SeamApp.GraphicsPreferences is { } settings)
        { _ = ShowArtwork(settings, caption, stage.Children[0]); }
    }

    private async Task ShowArtwork(IGraphicsPreferences settings, TextBlock caption, Control page)
    {
        var selection = await settings.InspectArtwork(null, null, null, false);
        if (!onTitle || !stage.Children.Contains(page) || closed)
        { return; }
        if (selection is not null || settings.Artwork.Mode == ArtworkMode.Classic)
        {
            caption.Text = DesktopArtwork.Summary(selection, fullGraphics).Split('\n')[0].Split(" — ")[0]
                + " · Settings for sources";
        }
        if (settings.LaunchArtwork.Length != 0)
        { caption.Text += " · " + settings.LaunchArtwork; }
        if (selection?.Image("desktop/title")?.Pixels is { } image)
        {
            var art = RuleIconControl.Picture(image, "Title", image.Width, image.Height);
            backdrop.Child = new Viewbox { Child = art, Stretch = Stretch.Uniform };
            backdrop.IsVisible = true;
        }
    }

    private void FocusLater(Control target) => Dispatcher.UIThread.Post(() =>
    {
        if (!closed && target.IsEffectivelyVisible && TopLevel.GetTopLevel(target) is not null)
        {
            target.Focus(NavigationMethod.Tab);
        }
    }, DispatcherPriority.Loaded);

    private void NewWorld(bool custom, bool seats)
    {
        directory.Text = SeamApp.GraphicsPreferences?.Artwork.NewWorldDirectory ?? "";
        hotseat.IsChecked = seats;
        customize.IsChecked = custom;
        _ = Start();
    }

    private void HotseatPage()
    {
        Reset("Local multiplayer", "Hotseat players take private turns on this computer.");
        Button("hotseat-new", "Start a New Game", () => NewWorld(false, true));
        Button("hotseat-custom", "Customize World", () => NewWorld(true, true));
        Button("hotseat-map", "Premade World", () => FilePage("map", true));
        Button("hotseat-scenario", "Play a Scenario", () => FilePage("scenario", true));
        Button("hotseat-load", "Load a Saved Game", () => FilePage("save", true));
        Button("home", "Back", Home);
        FocusLater(controls["hotseat-new"]);
    }

    private bool replacing;
    internal void LoadFromPlay(string source)
    {
        replacing = true;
        loadPath.Text = source;
        FilePage("save");
    }

    private readonly TextBlock sourceHint = new()
    {
        FontWeight = FontWeight.Bold,
        Foreground = DesktopTheme.Highlight,
        TextTrimming = TextTrimming.CharacterEllipsis,
        MaxWidth = 596,
        HorizontalAlignment = HorizontalAlignment.Left
    };

    private void DescribeFile()
    {
        // A filename is an aid to selection. Only the candidate reader
        // validates the file. Never inspect a private seat's game on typing.
        string file = Path.GetFileName(loadPath.Text?.Trim()) ?? "";
        string kind = Path.GetExtension(file).ToUpperInvariant() switch
        {
            ".OC2SAVE" => "Native save",
            ".HOT" => "Classic hotseat save",
            ".SAV" => "Classic saved game",
            ".SCN" => "Classic scenario",
            ".MP" => "Premade map",
            ".OC2PACK" or ".JSON" => "Content package or manifest",
            _ => "Selected file"
        };
        sourceHint.IsVisible = file.Length != 0;
        sourceHint.Text = $"{kind}  ·  {file}";
        ToolTip.SetTip(sourceHint, sourceHint.Text);
    }

    private void FilePage(string mode, bool seats = false)
    {
        directory.Text = "";
        hotseat.IsChecked = seats;
        customize.IsChecked = false;
        var (title, hint) = mode switch
        {
            "map" => ("Premade World", "Choose a .MP map and the classic data folder it uses."),
            "scenario" => ("Play a Scenario", "Choose a native .oc2pack package or a classic .SCN or .SAV scenario."),
            _ => ("Load a Saved Game", "Use Game content to choose which files beside a classic save take priority. For modified rules, select the matching data folder.")
        };
        Reset(seats ? "Hotseat · " + title : title, hint);
        Add("load-path", "Game file", loadPath);
        DescribeFile();
        body.Children.Add(sourceHint);
        Button("browse-save", "Browse files…", async () => await BrowseSave());
        if (mode != "map" && SeamApp.GraphicsPreferences is { } settings)
        {
            Button("inspect-art", "Check content", async () =>
            {
                string path = loadPath.Text?.Trim() ?? "";
                if (Path.GetExtension(path).ToUpperInvariant() is not (".SAV" or ".HOT" or ".SCN"))
                { message.Text = "Choose a classic file to check its folder. Native saves restore captured content."; return; }
                try
                {
                    var home = FileDirectory(mode == "save");
                    var selection = await settings.InspectArtwork(null, mode == "save" && !settings.Artwork.SaveArtwork ? null : path, home, mode == "scenario");
                    string? source = Path.GetDirectoryName(Path.GetFullPath(path));
                    if (mode != "scenario" && !string.IsNullOrWhiteSpace(home) && Path.GetFullPath(home) == source)
                    { source = null; }
                    var content = await settings.InspectContent(settings.Artwork, source, true, mode == "save" ? home : null);
                    if (controls.ContainsKey("inspect-art") && path == loadPath.Text?.Trim() && home == FileDirectory(mode == "save"))
                    { message.Text = settings.LaunchArtwork + " " + content + "\n" + DesktopArtwork.Summary(selection, fullGraphics, details: true); }
                }
                catch (Exception error) when (error is IOException or ArgumentException or NotSupportedException)
                { message.Text = "Check the selected file path."; }
            });
            if (mode == "save")
            {
                Button("game-content", "Game content…", () =>
                {
                    var home = directory.Text;
                    ArtworkPage(settings, () => { FilePage(mode, seats); directory.Text = home; });
                });
                Join("browse-save", "inspect-art", "game-content");
            }
            else
            { Join("browse-save", "inspect-art"); }
        }
        directory.PlaceholderText = mode == "save" ? "Optional • Leave empty for Modern" : string.IsNullOrEmpty(SeamApp.GraphicsPreferences?.Artwork.Installation)
            ? "Required for classic files" : "Use the original game folder for classic files";
        Add("directory", mode == "save" ? "Data folder for modified classic games" : "Classic data folder (classic files only)", directory);
        Button("browse", "Browse folder…", async () => await Browse());
        message.Text = "";
        body.Children.Add(message);
        if (mode == "scenario")
        {
            Button("native-scenario", "Start package", async () => await Start(nativeScenario: true));
            Button("scenario", "Start classic scenario", async () => await Start(scenario: true));
        }
        else if (mode == "map")
        {
            Button("premade", "Use map", async () => await Start(premade: true));
        }
        else
        {
            Button("load", "Load game", async () => await Start(load: true));
        }

        if (replacing)
        {
            Button("home", "Return to game", back!);
            message.Text = feedback;
            FocusLater(loadPath);
        }
        else
        {
            Button("home", "Back", seats ? HotseatPage : Home);
            FocusLater(controls["browse-save"]);
        }
    }

    private void ToolsPage()
    {
        Reset("Tools", "Prepare and inspect local content.");
        if (packageWorkspace is not null)
        {
            Button("package-editor", "Edit scenario package…", OpenPackageEditor);
        }

        Button("advanced", "Advanced launch…", Advanced);
        Button("home", "Back", Home);
        FocusLater(controls.Values.First());
    }

    private void SettingsPage()
    {
        Reset("Settings", "Choose content for new games. Saved games retain their captured resources.");
        if (SeamApp.GraphicsPreferences is { } graphics)
        {
            Button("game-content", "Game content…", () => ArtworkPage(graphics));
            Button("graphics", fullGraphics ? "Full graphics · Change folders…" : "Preview graphics · Set up full graphics…", () => GraphicsPage(graphics));
        }

        Add("gameplay-path", "Optional gameplay.json rules bundle", gameplayPath);
        Button("browse-gameplay", "Browse rules…", async () => await BrowseGameplay());
        Add("seed", "World seed", seed);
        message.Text = "";
        body.Children.Add(message);
        Button("home", "Done", Home);
        FocusLater(controls.GetValueOrDefault("game-content") ?? gameplayPath);
    }
}
