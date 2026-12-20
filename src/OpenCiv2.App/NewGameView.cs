using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

public sealed record NewGameRequest(string Directory, ulong Seed, bool Customize, string? LoadPath = null, string? MapPath = null,
    string? GameplayPath = null, string? ScenarioPath = null, string? NativeScenarioPath = null, bool Hotseat = false)
{
    public bool SeedValid { get; init; } = true;
}
public sealed record SetupOption(int Id, string Label, string? Leader = null, string? DisplayLabel = null, int? Portrait = null);
public sealed record SetupField(string Id, string Label, string Value, int? MaximumLength = null, bool Secret = false);
public sealed record SetupCheck(string Id, string Label, bool Value, bool Enabled = true);
public sealed record SetupPrompt(string Id, string Title, string Description, SetupOption[] Options,
    int Selected = 0, SetupField[]? Fields = null, SetupCheck[]? Checks = null,
    string CancelLabel = "Back", SetupOption[]? Actions = null, string AcceptLabel = "Continue",
    PowerHistoryReport? PowerHistory = null, CityManagementReport? CityReport = null, bool AcceptEnabled = true,
    int? BriefingUnit = null, string? Dates = null, int? CityStyle = null,
    string? DisplayTitle = null, string? DisplayDescription = null,
    string? ScenarioSummary = null, SetupOption[]? Claimed = null, int? Portrait = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public MapArtSelection? Artwork { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ContentSummary { get; init; }
}
public sealed record SetupReply(int Choice, Dictionary<string, string> Fields, Dictionary<string, bool> Checks);
public delegate Task<IDesktopGame?> NewGameFactory(NewGameRequest request,
    SinglePlayerDesktopPresentation presentation, Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation);

/// <summary>Desktop setup presentation. The host owns the serialized candidate game;
/// each question carries values only and awaits a real user reply.</summary>
internal sealed partial class NewGameView : UserControl
{
    private readonly TextBox directory = new();
    private readonly TextBox seed = new() { Text = unchecked((ulong)DateTime.UtcNow.Ticks).ToString(CultureInfo.InvariantCulture) };
    private readonly CheckBox customize = new() { Content = "Customize world parameters" };
    private readonly CheckBox hotseat = new() { Content = "Hotseat: several people on this computer" };
    private readonly TextBox loadPath = new() { PlaceholderText = "Path to a saved game, scenario, map, or content package" };
    private readonly TextBox gameplayPath = new() { PlaceholderText = "Leave empty to use the selected game’s rules" };
    private readonly TextBlock message = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brush.Parse("#862E1B") };
    private readonly StackPanel body = new() { Spacing = 8 };
    private readonly TextBlock heading = new()
    {
        FontSize = 26,
        FontWeight = FontWeight.Bold,
        Foreground = DesktopTheme.Ink,
        HorizontalAlignment = HorizontalAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
        FontFamily = DesktopTheme.Display
    };
    private readonly Border questionFrame;
    private readonly ScrollViewer questionScroll;
    private readonly Dictionary<string, Control> controls = [];
    private readonly NewGameFactory factory;
    private readonly IScenarioPackageWorkspace? packageWorkspace;
    private ScenarioPackageEditorView? packageEditor;
    private readonly Action<IDesktopGame, SinglePlayerDesktopPresentation> install;
    private readonly Action? back;
    private CancellationTokenSource? cancellation;
    private TaskCompletionSource<SetupReply>? answer;
    private SetupPrompt? prompt;
    private string feedback = "";
    private bool closed, loading;

    public NewGameView(NewGameFactory factory,
        Action<IDesktopGame, SinglePlayerDesktopPresentation> install, Action? back = null, IScenarioPackageWorkspace? packageWorkspace = null, bool fullGraphics = false,
        AssetAtlas? atlas = null, MapArtSelection? art = null)
    {
        this.factory = factory;
        this.packageWorkspace = packageWorkspace;
        this.install = install;
        this.back = back;
        this.fullGraphics = fullGraphics;
        icons = new(atlas);
        setupArt = art;
        icons.Select(art);
        loadPath.TextChanging += (_, _) =>
        {
            if (sourceHint.Parent == body)
            {
                message.Text = "";
                DescribeFile();
            }
        };
        questionScroll = new ScrollViewer { Content = body, Padding = new(3, 0, 12, 0) };
        var page = new Grid { RowDefinitions = new("Auto,*,Auto"), RowSpacing = 12 };
        Grid.SetRow(questionScroll, 1);
        Grid.SetRow(footer, 2);
        Grid.SetColumn(heading, 1);
        page.Children.Add(new Grid { ColumnDefinitions = new("Auto,*"), Children = { questionArt, heading } });
        page.Children.Add(questionScroll);
        page.Children.Add(footer);
        questionFrame = DesktopTheme.Frame(page);
        questionFrame.VerticalAlignment = VerticalAlignment.Center;
        questionFrame.HorizontalAlignment = HorizontalAlignment.Center;
        questionFrame.Width = 670;
        Content = new Grid { Children = { new TitleLandscape { IsHitTestVisible = false }, backdrop, stage } };
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Escape || e.Handled || packageEditor is not null || closed)
            {
                return;
            }

            if (controls.GetValueOrDefault("back") is Button button && button.IsEnabled)
            {
                button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
            }
            else if (controls.GetValueOrDefault("home") is Button home)
            {
                home.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
            }
            else if (controls.GetValueOrDefault("cancel-setup") is Button cancel)
            {
                cancel.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
            }
            else
            {
                return;
            }

            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Home();
    }

    private readonly MapArtSelection? setupArt;

    private void ResetPage()
    {
        icons.Select(prompt?.Artwork?.Over(setupArt) ?? setupArt);
        onTitle = false;
        ClearSecrets();
        foreach (var grid in body.Children.OfType<Grid>())
        {
            // Release reusable launch fields before detaching the grouped row.
            foreach (var child in grid.Children.ToArray())
            {
                if (controls.ContainsValue(child))
                { grid.Children.Remove(child); Grid.SetColumn(child, 0); }
            }
        }
        controls.Clear();
        body.Children.Clear();
        body.Spacing = 8;
        footer.Children.Clear();
        backdrop.IsVisible = false;
        backdrop.Child = null;
        stage.Children.Clear();
        questionScroll.Offset = default;
    }

    private void Reset(string title, string description)
    {
        ResetPage();
        heading.Text = title;
        var illustration = SetupImage(prompt?.Id);
        questionArt.Show(illustration, title);
        if (illustration is not null)
        { questionArt.Width = Math.Min(120, 46.0 * illustration.Width / illustration.Height); }
        stage.Children.Add(questionFrame);
        if (prompt?.Id == "introduction")
        {
            var panorama = new Grid { Height = 180, ClipToBounds = true, Children = { new TitleLandscape() } };
            if (icons.Leader(prompt.Portrait) is { } portrait)
            {
                var bust = RuleIconControl.Picture(portrait, title, 137, 168);
                bust.VerticalAlignment = VerticalAlignment.Bottom;
                bust.Margin = new(20, 0, 0, 0);
                panorama.Children.Add(bust);
            }
            if (prompt.CityStyle is int style && icons.City(style) is { } city)
            {
                var icon = new RuleIconControl { Width = 126, Height = 95 };
                icon.Show(city, $"City style {style + 1}");
                panorama.Children.Add(new Border
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    BorderBrush = DesktopTheme.Gold,
                    BorderThickness = new(2),
                    Background = DesktopTheme.Ink,
                    CornerRadius = new(6),
                    Margin = new(12),
                    Child = icon
                });
            }
            body.Children.Add(panorama);
        }

        if (prompt?.Dates is { } dates)
        {
            var banner = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center };
            if (prompt.BriefingUnit is { } type && icons.Unit(type) is { } image)
            {
                var unit = new RuleIconControl { Width = 90, Height = 64 };
                unit.Show(image, "Active unit");
                banner.Children.Add(unit);
            }
            banner.Children.Add(new TextBlock
            {
                Text = dates,
                FontFamily = DesktopTheme.Display,
                FontSize = 18,
                Foreground = DesktopTheme.Gold,
                MaxWidth = 380,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            });
            if (prompt.ScenarioSummary is { } summary)
            {
                body.Children.Add(new TextBlock
                {
                    Text = summary,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    FontWeight = FontWeight.Bold
                });
            }
            body.Children.Add(new Border
            {
                Background = DesktopTheme.Gradient("#122036", "#324D65"),
                BorderBrush = DesktopTheme.Gold,
                BorderThickness = new(2),
                Padding = new(8, 6),
                Child = banner
            });
        }
        if (prompt is { Id: "scenario-briefing", Artwork: { } artwork })
        {
            body.Children.Add(new TextBlock { Text = DesktopArtwork.Summary(artwork, fullGraphics), TextWrapping = TextWrapping.Wrap });
        }
        if (prompt is { Id: "scenario-briefing", ContentSummary: { } mediaSummary })
        { body.Children.Add(new TextBlock { Text = mediaSummary, TextWrapping = TextWrapping.Wrap }); }
        if (description.Length != 0)
        { body.Children.Add(new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap }); }
    }
    private void Register(string id, Control control)
    {
        controls.Add(id, control);
        AutomationProperties.SetAutomationId(control, "setup." + id);
    }
    private void Add(string id, string label, Control control)
    {
        Register(id, control);
        if (label.Length != 0)
        { body.Children.Add(new TextBlock { Text = label }); }
        body.Children.Add(control);
    }
    private void Button(string id, string label, Action action)
    {
        bool primary = id is "accept" or "start" or "load" or "premade" or "native-scenario";
        var button = new Button
        {
            Content = label,
            MinHeight = 34,
            FontSize = 15,
            CornerRadius = new(2),
            Padding = new(13, 5),
            BorderThickness = new(1),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Background = primary ? DesktopTheme.Highlight : Brush.Parse("#EADAB5"),
            BorderBrush = Brush.Parse("#846436"),
            Foreground = primary ? DesktopTheme.Cream : DesktopTheme.Ink
        };
        button.Click += (_, _) =>
        {
            if (controls.GetValueOrDefault(id) == button && button.IsEffectivelyEnabled && !closed && packageEditor is null)
            {
                action();
            }
        };
        controls.Add(id, button);
        AutomationProperties.SetAutomationId(button, "setup." + id);
        if (id is "accept" or "home" or "back" or "cancel-setup")
        {
            footer.Children.Add(button);
        }
        else
        {
            body.Children.Add(button);
        }
    }
    private void Advanced()
    {
        prompt = null;
        directory.Text = SeamApp.GraphicsPreferences?.Artwork.NewWorldDirectory ?? "";
        Reset("Advanced launch", "Leave the first two paths blank for Modern content. Classic maps and scenario setup need a data folder.");
        body.Spacing = 5;
        directory.PlaceholderText = "Leave empty to use bundled English content";
        Add("directory", "Classic data folder (optional for new games and classic saves)", directory);
        Button("browse", "Browse…", async () => await Browse());
        Add("gameplay-path", "Rules bundle (optional; custom saves retain their own rules)", gameplayPath);
        Button("browse-gameplay", "Browse rules…", async () => await BrowseGameplay());
        Add("seed", "Random seed (new worlds and classic loads)", seed);
        Add("customize", "", customize);
        Add("hotseat", "", hotseat);
        message.Text = feedback;
        body.Children.Add(message);
        Button("start", "Set up game", async () => await Start());
        Add("load-path", "Saved game, scenario, classic map, or content package", loadPath);
        Button("browse-save", "Browse game files…", async () => await BrowseSave());
        Button("load", "Load game", async () => await Start(load: true));
        Button("premade", "From map", async () => await Start(premade: true));
        Button("scenario", "Start scenario", async () => await Start(scenario: true));
        Button("native-scenario", "Start package", async () => await Start(nativeScenario: true));
        Join("directory", "browse");
        Join("gameplay-path", "browse-gameplay");
        Join("customize", "hotseat");
        Join("load-path", "browse-save");
        Join("load", "premade", "scenario", "native-scenario");
        FocusLater(directory);

        Button("home", "Back to title", Home);
    }
    private void Join(params string[] keys)
    {
        int row = body.Children.IndexOf(controls[keys[0]]);
        var grid = new Grid { ColumnSpacing = 6 };
        foreach (var key in keys)
        {
            var control = controls[key];
            body.Children.Remove(control);
            Grid.SetColumn(control, grid.Children.Count);
            grid.ColumnDefinitions.Add(new ColumnDefinition(control is TextBox ? GridLength.Star : GridLength.Auto));
            grid.Children.Add(control);
        }
        body.Children.Insert(row, grid);
    }
    private void OpenPackageEditor()
    {
        if (closed || cancellation is not null || packageEditor is not null || packageWorkspace is null)
        { return; }
        var home = Content;
        packageEditor = new(packageWorkspace, () => { packageEditor = null; Content = home; });
        Content = packageEditor;
    }
    private async Task BrowseGameplay()
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null || !storage.CanOpen)
        {
            return;
        }

        try
        {
            var files = await storage.OpenFilePickerAsync(new()
            {
                Title = "Choose a rules bundle",
                AllowMultiple = false,
                FileTypeFilter = [new("Gameplay bundle") { Patterns = ["*.json"] }]
            });
            if (files.Count != 0 && files[0].TryGetLocalPath() is { } path)
            {
                gameplayPath.Text = path;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { message.Text = error.Message; }
    }

    private bool picking;
    private async Task BrowseSave()
    {
        if (picking)
        { return; }
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null || !storage.CanOpen)
        { message.Text = "File selection is unavailable. Enter the path in Game file."; return; }
        picking = true;
        var button = controls["browse-save"];
        button.IsEnabled = false;
        try
        {
            var files = await storage.OpenFilePickerAsync(new()
            {
                Title = "Choose a saved game, scenario, classic map, or content package",
                AllowMultiple = false,
                FileTypeFilter = [new("Game files and packages") { Patterns = ["*.oc2save", "*.OC2SAVE", "*.sav", "*.SAV", "*.hot", "*.HOT", "*.scn", "*.SCN", "*.oc2pack", "*.OC2PACK", "*.mp", "*.MP", "*.json"] }]
            });
            try
            {
                if (!closed && files.Count > 0 && controls.GetValueOrDefault("browse-save") == button)
                {
                    if (files[0].TryGetLocalPath() is { } path)
                    { loadPath.Text = path; }
                    else
                    { message.Text = "Choose a local file or enter its path."; }
                }
            }
            finally
            {
                foreach (var item in files)
                { item.Dispose(); }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        { message.Text = "Enter the file path. " + error.Message; }
        finally
        {
            picking = false;
            button.IsEnabled = true;
            if (!closed && controls.GetValueOrDefault("browse-save") == button)
            { FocusLater(loadPath); }
        }
    }
    private async Task Browse()
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null || !storage.CanPickFolder)
        { return; }
        controls["browse"].IsEnabled = false;
        try
        {
            var folders = await storage.OpenFolderPickerAsync(new() { Title = "Choose classic game content", AllowMultiple = false });
            if (folders.Count > 0)
            { directory.Text = folders[0].TryGetLocalPath(); }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { message.Text = error.Message; }
        finally { if (controls.TryGetValue("browse", out var button)) { button.IsEnabled = true; } }
    }
    private string FileDirectory(bool savedGame)
    {
        if (savedGame || !string.IsNullOrWhiteSpace(directory.Text))
        { return directory.Text ?? ""; }
        return SeamApp.GraphicsPreferences?.Artwork.Installation ?? "";
    }

    private async Task Start(bool load = false, bool premade = false, bool scenario = false, bool nativeScenario = false)
    {
        if (closed || cancellation is not null || packageEditor is not null)
        { return; }
        bool nativeSave = load
            && string.Equals(Path.GetExtension(loadPath.Text), ".oc2save", StringComparison.OrdinalIgnoreCase);
        bool validSeed = ulong.TryParse(seed.Text, NumberStyles.None, CultureInfo.InvariantCulture, out ulong number);
        string home = premade || scenario || load && !nativeSave ? FileDirectory(load) : directory.Text ?? "";
        if (!nativeSave && ((premade || scenario) && string.IsNullOrWhiteSpace(home)
            || !validSeed))
        {
            if (onTitle || controls.ContainsKey("hotseat-new"))
            {
                SettingsPage();
            }

            message.Text = !validSeed ? "Enter a whole-number seed from 0 to 18446744073709551615." : "Choose the classic data folder for this file.";
            return;
        }
        if ((load || premade || scenario || nativeScenario) && string.IsNullOrWhiteSpace(loadPath.Text))
        { message.Text = "Choose a saved game, scenario, classic map, or content package."; return; }
        var request = new NewGameRequest(home, number, customize.IsChecked == true,
            load ? loadPath.Text : null, premade ? loadPath.Text : null,
            string.IsNullOrWhiteSpace(gameplayPath.Text) ? null : gameplayPath.Text, scenario ? loadPath.Text : null, nativeScenario ? loadPath.Text : null,
            hotseat.IsChecked == true)
        { SeedValid = validSeed };
        await StartRequest(request);
    }
    internal async Task StartRequest(NewGameRequest request)
    {
        if (closed || cancellation is not null || packageEditor is not null)
        { return; }
        directory.Text = request.Directory;
        seed.Text = request.Seed.ToString(CultureInfo.InvariantCulture);
        loadPath.Text = request.LoadPath ?? request.ScenarioPath ?? request.NativeScenarioPath ?? request.MapPath;
        gameplayPath.Text = request.GameplayPath;
        customize.IsChecked = request.Customize;
        hotseat.IsChecked = request.Hotseat;
        loading = request.LoadPath is not null || request.ScenarioPath is not null || request.NativeScenarioPath is not null;
        using var attempt = new CancellationTokenSource();
        cancellation = attempt;
        var presentation = new SinglePlayerDesktopPresentation();
        IDesktopGame? candidate = null;
        bool installed = false;
        try
        {
            Working();
            candidate = await factory(request, presentation, question => Ask(question, attempt), attempt.Token);
            if (!closed && !attempt.IsCancellationRequested && candidate is not null)
            { install(candidate, presentation); SeamApp.GraphicsPreferences?.Installed(); candidate = null; installed = true; return; }
            feedback = "Setup cancelled.";
        }
        catch (OperationCanceledException) when (attempt.IsCancellationRequested) { feedback = "Setup cancelled."; }
        catch (Exception error) { feedback = (replacing ? "Could not load the game. " : "Could not start the game: ") + error.Message; }
        finally
        {
            candidate?.Dispose();
            answer?.TrySetCanceled();
            answer = null;
            cancellation = null;
            if (!closed && !installed)
            { ReturnFromCandidate(feedback); }
        }
    }
    private void Working()
    {
        prompt = null;
        Reset("Preparing your game", loading ? "Reading the saved game and its content…" : "Loading content and creating the world…");
        Button("cancel-setup", "Cancel setup", () => cancellation?.Cancel());
    }
    private async Task<SetupReply> Ask(SetupPrompt question, CancellationTokenSource attempt)
    {
        var token = attempt.Token;
        Task<SetupReply>? pending = null;
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            token.ThrowIfCancellationRequested();
            if (closed || !ReferenceEquals(cancellation, attempt))
            { throw new OperationCanceledException(token); }
            answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
            pending = answer.Task;
            Show(question);
        });
        return await pending!.WaitAsync(token);
    }
    private void Show(SetupPrompt question)
    {
        // DesktopSetupReplay fingerprints the original prompt. Presentation
        // additions belong to the displayed copy, never the recorded question.
        question = question with
        {
            Title = question.DisplayTitle ?? question.Title,
            Description = question.DisplayDescription ?? question.Description,
            Options = question.Options.Select(option => option.DisplayLabel is { } label ? option with { Label = label } : option).ToArray()
        };
        prompt = question;
        bool secret = question.Fields?.Any(f => f.Secret) == true;
        string title = hotseat.IsChecked == true && !secret && !question.Title.StartsWith("Hotseat", StringComparison.Ordinal)
            ? "Hotseat · " + question.Title : question.Title;
        Reset(title, question.Description);
        if (question.PowerHistory is { } power)
        { var history = new PowerHistoryView(); history.Show(power); body.Children.Add(history); }
        if (question.CityReport is { } report)
        { var city = new CityReportView(); city.Show(report); body.Children.Add(city); }
        var fields = new Dictionary<string, TextBox>();
        var checks = new Dictionary<string, CheckBox>();
        foreach (var field in question.Fields ?? [])
        {
            var input = new TextBox
            {
                Text = field.Value,
                IsUndoEnabled = !field.Secret,
                PasswordChar = field.Secret ? '●' : '\0'
            };
            if (field.Secret && field.MaximumLength is { } passwordLength)
            { input.MaxLength = passwordLength; }
            fields.Add(field.Id, input);
            AutomationProperties.SetName(input, field.Label);
            if (question.Id == "titles")
            {
                controls.Add(field.Id, input);
                AutomationProperties.SetAutomationId(input, "setup." + field.Id);
                var row = new Grid { ColumnDefinitions = new("170,*"), ColumnSpacing = 12 };
                row.Children.Add(new TextBlock { Text = field.Label, VerticalAlignment = VerticalAlignment.Center });
                Grid.SetColumn(input, 1);
                row.Children.Add(input);
                body.Children.Add(row);
            }
            else
            { Add(field.Id, field.Label, input); }
        }
        if (question.Id == "custom-size")
        {
            var preview = new TextBlock { FontFamily = DesktopTheme.Display, FontSize = 17, Foreground = DesktopTheme.Highlight };
            void MeasureWorld()
            {
                int width = OpenCiv2.Session.WorldSetupOperations.ParseDimension(fields["width"].Text ?? "");
                int height = OpenCiv2.Session.WorldSetupOperations.ParseDimension(fields["height"].Text ?? "");
                preview.Text = $"{width} × {height}   ·   {width * height:N0} tiles";
            }
            foreach (var field in fields.Values)
            { field.TextChanged += (_, _) => MeasureWorld(); }
            MeasureWorld();
            body.Children.Add(preview);
        }
        foreach (var check in question.Checks ?? [])
        {
            var toggle = new CheckBox { Content = check.Label, IsChecked = check.Value, IsEnabled = check.Enabled };
            checks.Add(check.Id, toggle);
            Add(check.Id, "", toggle);
        }
        if (question.Claimed is { Length: > 0 } claimed)
        {
            foreach (var seat in claimed)
            {
                var label = "Taken  ·  " + (seat.DisplayLabel ?? seat.Label);
                var item = new Button
                {
                    Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap },
                    IsEnabled = false,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Background = Brush.Parse("#CFC3A9"),
                    Foreground = DesktopTheme.Ink
                };
                AutomationProperties.SetName(item, label);
                Add("claimed-" + seat.Id, "", item);
            }
        }
        ListBox? options = null;
        // A single acknowledgment belongs in the footer. Focusing a
        // duplicate list entry would scroll past the start of long dispatches.
        bool dispatch = question is { Id: "scenario-load-decision", Fields: null, Options: [{ Id: 0 }] };
        if (!dispatch && question.Options.Length > 0)
        {
            options = new ListBox
            {
                ItemsSource = question.Options.Select(option => option.Label).ToArray(),
                SelectedIndex = Math.Max(0, Array.FindIndex(question.Options, option => option.Id == question.Selected)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MaxHeight = 276,
                FontSize = 16,
                SelectionMode = SelectionMode.AlwaysSelected,
                Background = Brush.Parse("#FFF9E9"),
                BorderBrush = Brush.Parse("#A68549"),
                BorderThickness = new(1)
            };
            Illustrate(options, question);
            Add("options", "", options);
        }
        message.Text = "";
        body.Children.Add(message);
        void Reply(int choice)
        {
            if (!ReferenceEquals(prompt, question) || answer is not { } source)
            { return; }
            if (choice >= 0)
            {
                foreach (var field in question.Fields ?? [])
                {
                    string value = fields[field.Id].Text ?? "";
                    if (value.Contains('\0') || field.MaximumLength is { } maximum && value.EnumerateRunes().Count() > maximum)
                    { message.Text = $"{field.Label} must contain at most {field.MaximumLength} characters without NUL."; return; }
                }
            }
            var reply = new SetupReply(choice, fields.ToDictionary(item => item.Key, item => item.Value.Text ?? ""),
                checks.ToDictionary(item => item.Key, item => item.Value.IsChecked == true));
            foreach (var field in question.Fields ?? [])
            { if (field.Secret) { fields[field.Id].Clear(); } }
            answer = null;
            Working();
            source.SetResult(reply);
        }
        Button("accept", dispatch ? question.Options[0].Label : question.AcceptLabel, () => Reply(options is null ? 0 : question.Options[options.SelectedIndex].Id));
        controls["accept"].IsEnabled = question.AcceptEnabled;
        foreach (var action in question.Actions ?? [])
        { Button("action." + action.Id, action.Label, () => Reply(action.Id)); }
        // N04 returns to world selection when its F05 attempt ends.
        bool endsSetup = hotseat.IsChecked != true && (question.Id == "size" || question.CancelLabel == "Cancel" &&
            (question.Id is "difficulty" or "rules" || question.Id.StartsWith("parameter.", StringComparison.Ordinal)));
        if (question.CancelLabel.Length > 0 && !endsSetup)
        { Button("back", question.CancelLabel == "Cancel" ? "Go back" : question.CancelLabel, () => Reply(-1)); }
        Button("cancel-setup", "Cancel setup", () =>
        {
            if (endsSetup)
            {
                Reply(-1);
            }
            else
            {
                cancellation?.Cancel();
            }
        });
        var focus = fields.Values.FirstOrDefault() as Control ?? options ?? controls[question.AcceptEnabled ? "accept" : "cancel-setup"];
        if (options is ListBox list)
        {
            list.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter && question.AcceptEnabled && ReferenceEquals(prompt, question) && list.SelectedIndex >= 0)
                { e.Handled = true; Reply(question.Options[list.SelectedIndex].Id); }
            };
            Dispatcher.UIThread.Post(() =>
            {
                if (ReferenceEquals(prompt, question))
                {
                    list.ScrollIntoView(list.SelectedIndex);
                }
            });
        }
        if (focus is ListBox choices)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (ReferenceEquals(prompt, question) && choices.SelectedIndex >= 0)
                {
                    (choices.ContainerFromIndex(choices.SelectedIndex) ?? choices).Focus(NavigationMethod.Tab);
                }
            }, DispatcherPriority.Loaded);
        }
        else
        {
            FocusLater(focus);
        }
    }
    private void ClearSecrets()
    {
        foreach (var field in controls.Values.OfType<TextBox>())
        { if (field.PasswordChar != '\0') { field.Clear(); } }
    }
    public void Close() { CloseLobby(); packageEditor?.Clear(); closed = true; ClearSecrets(); cancellation?.Cancel(); }
    public void ReturnFromCandidate(string text)
    {
        feedback = text;
        prompt = null;
        if (replacing)
        {
            FilePage("save");
        }
        else
        {
            Home();
        }
    }
    public string Snapshot() => JsonSerializer.Serialize(new
    {
        kind = "new-game-setup",
        opening,
        openingFrames,
        picking,
        fileSummary = sourceHint.IsEffectivelyVisible && sourceHint.Parent == body ? sourceHint.Text : null,
        openingResult,
        dispatchScroll = prompt?.Id == "scenario-load-decision" ? new
        {
            area = Box(questionScroll),
            offset = questionScroll.Offset.Y,
            maximum = questionScroll.Extent.Height - questionScroll.Viewport.Height
        } : null,
        selectedRow = (controls.GetValueOrDefault("options") as ListBox)?.SelectedIndex,
        prompt,
        busy = cancellation is not null,
        message = message.Text,
        controls = controls.ToDictionary(item => item.Key, item => Box(item.Value))
    });
    private object? Box(Control control)
    {
        if (!control.IsEffectivelyVisible || control.TranslatePoint(new(0, 0), this) is not { } point)
        { return null; }
        if (control.TranslatePoint(new(control.Bounds.Width, control.Bounds.Height), this) is not { } end)
        {
            return null;
        }

        return new { x = point.X, y = point.Y, width = end.X - point.X, height = end.Y - point.Y, enabled = control.IsEffectivelyEnabled };
    }
}
