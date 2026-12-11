using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

public sealed record NewGameRequest(string Directory, ulong Seed, bool Customize, string? LoadPath = null, string? MapPath = null,
    string? GameplayPath = null, string? ScenarioPath = null, string? NativeScenarioPath = null, bool Hotseat = false)
{
    public bool SeedValid { get; init; } = true;
}
public sealed record SetupOption(int Id, string Label);
public sealed record SetupField(string Id, string Label, string Value, int? MaximumLength = null, bool Secret = false);
public sealed record SetupCheck(string Id, string Label, bool Value, bool Enabled = true);
public sealed record SetupPrompt(string Id, string Title, string Description, SetupOption[] Options,
    int Selected = 0, SetupField[]? Fields = null, SetupCheck[]? Checks = null,
    string CancelLabel = "Back", SetupOption[]? Actions = null, string AcceptLabel = "Continue",
    PowerHistoryReport? PowerHistory = null, CityManagementReport? CityReport = null, bool AcceptEnabled = true);
public sealed record SetupReply(int Choice, Dictionary<string, string> Fields, Dictionary<string, bool> Checks);
public delegate Task<IDesktopGame?> NewGameFactory(NewGameRequest request,
    SinglePlayerDesktopPresentation presentation, Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation);

/// <summary>Desktop setup presentation. The host owns the serialized candidate game;
/// each question carries values only and awaits a real user reply.</summary>
internal sealed class NewGameView : UserControl
{
    private readonly TextBox directory = new() { PlaceholderText = "Leave empty to use bundled English content" };
    private readonly TextBox seed = new() { Text = unchecked((ulong)DateTime.UtcNow.Ticks).ToString(CultureInfo.InvariantCulture) };
    private readonly CheckBox customize = new() { Content = "Customize world parameters" };
    private readonly CheckBox hotseat = new() { Content = "Hotseat: several people on this computer" };
    private readonly TextBox loadPath = new() { PlaceholderText = "Path to a saved game, scenario, map, or content package" };
    private readonly TextBox gameplayPath = new() { PlaceholderText = "Optional gameplay.json; leave empty for classic rules" };
    private readonly TextBlock message = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel body = new() { Spacing = 12 };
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
        Action<IDesktopGame, SinglePlayerDesktopPresentation> install, Action? back = null, IScenarioPackageWorkspace? packageWorkspace = null)
    {
        this.factory = factory;
        this.packageWorkspace = packageWorkspace;
        this.install = install;
        this.back = back;
        Content = new ScrollViewer
        {
            Content = new Border
            {
                Padding = new(28),
                MaxWidth = 760,
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = body
            }
        };
        Home();
    }

    private void Reset(string title, string description)
    {
        ClearSecrets();
        body.Children.Clear();
        controls.Clear();
        body.Children.Add(new TextBlock { Text = title, FontSize = 28, FontWeight = FontWeight.Bold });
        if (description.Length != 0)
        { body.Children.Add(new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap }); }
    }
    private void Add(string id, string label, Control control)
    {
        controls.Add(id, control);
        AutomationProperties.SetAutomationId(control, "setup." + id);
        if (label.Length != 0)
        { body.Children.Add(new TextBlock { Text = label }); }
        body.Children.Add(control);
    }
    private void Button(string id, string label, Action action)
    {
        var button = new Button { Content = label };
        button.Click += (_, _) => action();
        Add(id, "", button);
    }
    private void Home()
    {
        prompt = null;
        Reset("Local game", "Start a new game with bundled English content, or choose a Civilization II content folder. Full native saves restore their captured content; classic saves and maps require a content folder.");
        Add("directory", "Classic content folder (optional for new games)", directory);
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
        var fileActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        foreach (var (id, label, action) in new (string, string, Action)[] {
            ("load", "Load game", async () => await Start(load: true)),
            ("premade", "Set up from map", async () => await Start(premade: true)),
            ("scenario", "Start scenario", async () => await Start(scenario: true)),
            ("native-scenario", "Start package", async () => await Start(nativeScenario: true)) })
        {
            var button = new Button { Content = label };
            AutomationProperties.SetAutomationId(button, "setup." + id);
            controls.Add(id, button);
            button.Click += (_, _) => action();
            fileActions.Children.Add(button);
        }
        body.Children.Add(fileActions);
        if (packageWorkspace is not null)
        { Button("package-editor", "Edit scenario package…", OpenPackageEditor); }
        if (back is not null)
        { Button("return", "Return to game", back); }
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

    private async Task BrowseSave()
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null || !storage.CanOpen)
        { return; }
        try
        {
            var files = await storage.OpenFilePickerAsync(new()
            {
                Title = "Choose a saved game, scenario, classic map, or content package",
                AllowMultiple = false,
                FileTypeFilter = [new("Game files and packages") { Patterns = ["*.oc2save", "*.OC2SAVE", "*.sav", "*.SAV", "*.hot", "*.HOT", "*.scn", "*.SCN", "*.oc2pack", "*.OC2PACK", "*.mp", "*.MP", "*.json"] }]
            });
            if (!closed && files.Count > 0)
            { loadPath.Text = files[0].TryGetLocalPath(); }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { message.Text = error.Message; }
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
    private async Task Start(bool load = false, bool premade = false, bool scenario = false, bool nativeScenario = false)
    {
        if (closed || cancellation is not null || packageEditor is not null)
        { return; }
        bool nativeSave = load
            && string.Equals(Path.GetExtension(loadPath.Text), ".oc2save", StringComparison.OrdinalIgnoreCase);
        bool validSeed = ulong.TryParse(seed.Text, NumberStyles.None, CultureInfo.InvariantCulture, out ulong number);
        if (!nativeSave && ((premade || scenario) && string.IsNullOrWhiteSpace(directory.Text)
            || !validSeed))
        { message.Text = "Enter a whole-number seed from 0 to 18446744073709551615. Classic games also need a content folder."; return; }
        if ((load || premade || scenario || nativeScenario) && string.IsNullOrWhiteSpace(loadPath.Text))
        { message.Text = "Choose a saved game, scenario, classic map, or content package."; return; }
        var request = new NewGameRequest(directory.Text ?? "", number, customize.IsChecked == true,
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
            { install(candidate, presentation); candidate = null; installed = true; return; }
            feedback = "Setup cancelled.";
        }
        catch (OperationCanceledException) when (attempt.IsCancellationRequested) { feedback = "Setup cancelled."; }
        catch (Exception error) { feedback = "Could not start the game: " + error.Message; }
        finally
        {
            candidate?.Dispose();
            answer?.TrySetCanceled();
            answer = null;
            cancellation = null;
            if (!closed && !installed)
            { Home(); }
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
        prompt = question;
        Reset(question.Title, question.Description);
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
            Add(field.Id, field.Label, input);
        }
        foreach (var check in question.Checks ?? [])
        {
            var toggle = new CheckBox { Content = check.Label, IsChecked = check.Value, IsEnabled = check.Enabled };
            checks.Add(check.Id, toggle);
            Add(check.Id, "", toggle);
        }
        ComboBox? options = null;
        if (question.Options.Length > 0)
        {
            options = new ComboBox
            {
                ItemsSource = question.Options.Select(option => option.Label).ToArray(),
                SelectedIndex = Math.Max(0, Array.FindIndex(question.Options, option => option.Id == question.Selected)),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            Add("options", "", options);
        }
        message.Text = "";
        body.Children.Add(message);
        void Reply(int choice)
        {
            if (answer is not { } source)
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
        Button("accept", question.AcceptLabel, () => Reply(options is null ? 0 : question.Options[options.SelectedIndex].Id));
        controls["accept"].IsEnabled = question.AcceptEnabled;
        foreach (var action in question.Actions ?? [])
        { Button("action." + action.Id, action.Label, () => Reply(action.Id)); }
        if (question.CancelLabel.Length > 0)
        { Button("back", question.CancelLabel, () => Reply(-1)); }
        Button("cancel-setup", "Cancel setup", () => cancellation?.Cancel());
        var focus = fields.Values.FirstOrDefault() as Control ?? options ?? controls[question.AcceptEnabled ? "accept" : "cancel-setup"];
        Dispatcher.UIThread.Post(() => { if (!closed && ReferenceEquals(prompt, question)) { focus.Focus(); } });
    }
    private void ClearSecrets()
    {
        foreach (var field in controls.Values.OfType<TextBox>())
        { if (field.PasswordChar != '\0') { field.Clear(); } }
    }
    public void Close() { packageEditor?.Clear(); closed = true; ClearSecrets(); cancellation?.Cancel(); }
    public void ReturnFromCandidate(string text) { feedback = text; Home(); }
    public string Snapshot() => JsonSerializer.Serialize(new
    {
        kind = "new-game-setup",
        prompt,
        busy = cancellation is not null,
        message = message.Text,
        controls = controls.ToDictionary(item => item.Key, item => Box(item.Value))
    });
    private object? Box(Control control)
    {
        if (!control.IsEffectivelyVisible || control.TranslatePoint(new(0, 0), this) is not { } point)
        { return null; }
        return new { x = point.X, y = point.Y, width = control.Bounds.Width, height = control.Bounds.Height, enabled = control.IsEffectivelyEnabled };
    }
}
