using System.Text;
using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.App;

/// <summary>Offline authoring draft. Validation captures exact inputs; editing or
/// closing revokes that candidate. Export never runs or authorizes its scripts.</summary>
internal sealed class ScenarioPackageEditorView : UserControl
{
    private readonly IScenarioPackageWorkspace workspace;
    private readonly Func<Task<string?>> chooseExport;
    private readonly TextBox path = new(), parents = new() { AcceptsReturn = true, MinHeight = 60 }, locale = new();
    private readonly TextBox globalRules = new() { AcceptsReturn = true, MaxHeight = 140, MaxLength = 8192 };
    private readonly TextBox variables = new() { AcceptsReturn = true, MaxHeight = 160, MaxLength = 256 * 1024 };
    private readonly TextBox manifest = new() { AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, MinHeight = 280, MaxHeight = 480, MaxLength = 16 * 1024 * 1024 };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap }, summary = new() { TextWrapping = TextWrapping.Wrap };
    private CancellationTokenSource? pending;
    private ScenarioPackageCandidate? candidate;
    private long revision;
    private bool closed;
    internal Dictionary<string, Control> Controls { get; } = [];
    internal ScenarioPackageCandidate? Candidate => candidate;
    internal ScenarioPackageEditorView(IScenarioPackageWorkspace workspace, Action close, Func<Task<string?>>? chooseExport = null)
    {
        this.workspace = workspace;
        this.chooseExport = chooseExport ?? ChooseExportPath;
        Background = Brushes.White;
        var body = new StackPanel { Spacing = 10, Margin = new(24), MaxWidth = 1000 };
        body.Children.Add(new TextBlock { Text = "Scenario package editor", FontSize = 26 });
        body.Children.Add(new TextBlock { Text = "Edit a content manifest to select its gameplay bundle, behavior documents and declared scenario scripts. Validation checks referenced files and hashes. Export captures those inputs in one package; scripts are enabled separately when starting a game.", TextWrapping = TextWrapping.Wrap });
        Field("path", "Source manifest or captured package", path);
        body.Children.Add(new WrapPanel { Children = { Button("browse", "Browse…", Browse), Button("read", "Read manifest", Read) } });
        Field("parents", "Base package manifests (one path per line)", parents);
        Field("locale", "Language override (optional)", locale);
        Field("global-rules", "Global rule changes (optional JSON object). Validate to see keys and limits. Values are clamped to the displayed ranges.", globalRules);
        Field("variables", "Starting variables (optional JSON object). Validate first to see declared IDs and values.", variables);
        Field("manifest", "Content manifest draft", manifest);
        body.Children.Add(new WrapPanel
        {
            Children = { Button("format", "Format draft", Format), Button("validate", "Validate draft", Validate), Button("export", "Export captured package…", Export),
            Button("close", "Close editor", () => { if (!closed) { Clear(); close(); } return Task.CompletedTask; }) }
        });
        Controls.Add("status", status);
        Controls.Add("summary", summary);
        AutomationProperties.SetAutomationId(status, "package-editor.status");
        AutomationProperties.SetAutomationId(summary, "package-editor.summary");
        body.Children.Add(status);
        body.Children.Add(summary);
        Content = new ScrollViewer { Content = body };
        foreach (var input in new[] { path, parents, locale, globalRules, variables, manifest })
        {
            input.PropertyChanged += (_, change) => { if (change.Property == TextBox.TextProperty) { Changed(); } };
        }

        DetachedFromVisualTree += (_, _) => Clear();
        Refresh();
        void Field(string id, string label, TextBox input)
        {
            Controls.Add(id, input);
            AutomationProperties.SetAutomationId(input, "package-editor." + id);
            AutomationProperties.SetName(input, label);
            body.Children.Add(new TextBlock { Text = label });
            body.Children.Add(input);
        }
    }
    private Button Button(string id, string text, Func<Task> action)
    {
        var button = new Button { Content = text, Margin = new(0, 0, 8, 0) };
        Controls.Add(id, button);
        AutomationProperties.SetAutomationId(button, "package-editor." + id);
        button.Click += async (_, _) => await action();
        return button;
    }
    private void Changed()
    {
        ++revision;
        pending?.Cancel();
        candidate = null;
        summary.Text = "";
        status.Text = "Draft changed. Validate before exporting.";
        Refresh();
    }
    internal void Clear()
    {
        closed = true;
        ++revision;
        pending?.Cancel();
        candidate = null;
        summary.Text = "";
        manifest.Clear();
        globalRules.Clear();
        variables.Clear();
    }
    private void Refresh()
    {
        Controls["format"].IsEnabled = !closed && pending is null && !string.IsNullOrWhiteSpace(manifest.Text);
        Controls["read"].IsEnabled = Controls["browse"].IsEnabled = !closed && pending is null;
        Controls["validate"].IsEnabled = !closed && pending is null && !string.IsNullOrWhiteSpace(path.Text) && !string.IsNullOrWhiteSpace(manifest.Text);
        Controls["export"].IsEnabled = !closed && pending is null && candidate is not null;
    }
    private Task Format()
    {
        if (closed || pending is not null)
        { return Task.CompletedTask; }
        try
        {
            manifest.Text = ContentJson.Parse(new UTF8Encoding(false, true).GetBytes(manifest.Text ?? ""), "package draft")
                ?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? "null";
        }
        catch (Exception error) when (Expected(error)) { status.Text = "Cannot format draft: " + error.Message; }
        return Task.CompletedTask;
    }
    private async Task Browse()
    {
        if (closed || pending is not null)
        { return; }
        var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (provider is null || !provider.CanOpen)
        { status.Text = "File selection is unavailable."; return; }
        using var cancel = new CancellationTokenSource();
        pending = cancel;
        long epoch = revision;
        Refresh();
        string? selected = null;
        try
        {
            var files = await provider.OpenFilePickerAsync(new()
            {
                Title = "Select a package manifest or archive",
                AllowMultiple = false,
                FileTypeFilter = [new("Content packages") { Patterns = ["*.json", "*.oc2pack"] }]
            });
            try
            {
                if (!closed && !cancel.IsCancellationRequested && epoch == revision && files.Count != 0)
                { selected = files[0].TryGetLocalPath() ?? throw new IOException("Select a local package."); }
            }
            finally
            {
                foreach (var file in files)
                {
                    file.Dispose();
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (Expected(error))
        {
            if (!closed && epoch == revision)
            {
                status.Text = error.Message;
            }
        }
        finally { pending = null; Refresh(); }
        if (selected is not null)
        { path.Text = selected; await Read(); }
    }
    internal async Task Read()
    {
        if (closed || pending is not null || string.IsNullOrWhiteSpace(path.Text))
        { return; }
        string selected = path.Text;
        using var cancel = new CancellationTokenSource();
        pending = cancel;
        long epoch = revision;
        Refresh();
        try
        {
            string text = await workspace.ReadManifestAsync(selected, cancel.Token);
            if (!closed && !cancel.IsCancellationRequested && epoch == revision)
            { manifest.Text = text; globalRules.Clear(); variables.Clear(); status.Text = "Manifest loaded. Edit the draft, then validate its selected resources."; }
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (Expected(error))
        {
            if (!closed && epoch == revision)
            {
                status.Text = "Cannot read package: " + error.Message;
            }
        }
        finally { pending = null; Refresh(); }
    }
    internal async Task Validate()
    {
        if (closed || pending is not null)
        { return; }
        var draft = new ScenarioPackageDraft(path.Text ?? "", manifest.Text ?? "",
            new((parents.Text ?? "").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)), locale.Text?.Trim() ?? "", variables.Text ?? "", globalRules.Text ?? "");
        using var cancel = new CancellationTokenSource();
        pending = cancel;
        long epoch = revision;
        candidate = null;
        summary.Text = "";
        status.Text = "Validating selected resources…";
        Refresh();
        try
        {
            var result = await workspace.ValidateAsync(draft, cancel.Token);
            if (!closed && !cancel.IsCancellationRequested && epoch == revision)
            { summary.Text = Describe(result); candidate = result; status.Text = "Valid package. Export uses these captured bytes, even if the source files later change."; }
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (Expected(error))
        {
            if (!closed && epoch == revision)
            {
                status.Text = "Validation failed: " + error.Message;
            }
        }
        finally { pending = null; Refresh(); }
    }
    private async Task<string?> ChooseExportPath()
    {
        var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (provider is null || !provider.CanSave)
        { throw new IOException("File selection is unavailable."); }
        using var file = await provider.SaveFilePickerAsync(new()
        {
            Title = "Export validated package",
            SuggestedFileName = "Scenario.oc2pack",
            DefaultExtension = "oc2pack",
            ShowOverwritePrompt = true,
            FileTypeChoices = [new("Captured content package") { Patterns = ["*.oc2pack"] }]
        });
        return file is null ? null : file.TryGetLocalPath() ?? throw new IOException("Select a local output file.");
    }
    private async Task Export()
    {
        if (closed || pending is not null || candidate is null)
        { return; }
        using var cancel = new CancellationTokenSource();
        pending = cancel;
        long epoch = revision;
        Refresh();
        string? selected = null;
        try
        {
            var path = await chooseExport();
            if (!closed && !cancel.IsCancellationRequested && epoch == revision)
            { selected = path; }
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (Expected(error))
        {
            if (!closed && epoch == revision)
            {
                status.Text = error.Message;
            }
        }
        finally { pending = null; Refresh(); }
        if (selected is not null)
        { await ExportTo(selected); }
    }
    internal async Task ExportTo(string destination)
    {
        if (closed || pending is not null || candidate is not { } selected)
        { return; }
        using var cancel = new CancellationTokenSource();
        pending = cancel;
        long epoch = revision;
        Refresh();
        try
        {
            await workspace.ExportAsync(selected, destination, cancel.Token);
            if (!closed && epoch == revision)
            {
                status.Text = "Package exported. Use Start package to open it; declared scripts still require fresh consent.";
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (Expected(error))
        {
            if (!closed && epoch == revision)
            {
                status.Text = "Export failed: " + error.Message;
            }
        }
        finally { pending = null; Refresh(); }
    }
    internal static bool Expected(Exception error) => error is InvalidDataException or IOException or UnauthorizedAccessException
        or ArgumentException or ContentException or JsonException or FormatException or OverflowException or NotSupportedException
        or InvalidOperationException or OpenCiv2.IO.DecodeException;
    private static string Describe(ScenarioPackageCandidate resultCandidate)
    {
        var pack = resultCandidate.Pack;
        var result = new StringBuilder();
        result.AppendLine($"{pack.Manifests[^1].Pack.Id} · Language: {pack.SelectedLocale}");
        result.AppendLine($"Behavior fingerprint: {pack.Gameplay.Bundle.BehaviorSha256}");
        if (pack.Gameplay.Bundle.Behaviors.Scenario is { } schema)
        { result.AppendLine("Starting variables: " + ScenarioPackageDefaults.Values(schema).ToJsonString()); }
        foreach (var scenario in pack.Scenarios)
        {
            result.AppendLine($"{scenario.Id}: {(scenario.World is null ? "generated world" : "stored world")}, {scenario.RuleSource} rules");
            foreach (var script in scenario.Scripts)
            {
                result.AppendLine($"  Task {script.Id} · {script.Execution} · API {script.ApiVersion} · SHA-256 {script.File.Receipt.Sha256}");
                result.AppendLine($"  Reads: {script.Read}; operations: {string.Join(", ", script.Operations)}; recipients: {string.Join(", ", script.RecipientCivilizations.Select(c => c.Value))}");
            }
        }
        foreach (var row in resultCandidate.GlobalRules)
        {
            result.AppendLine($"{row.Name} = {row.Value} ({row.Minimum}–{row.Maximum}) {row.Help}");
        }
        return result.ToString();
    }
}
