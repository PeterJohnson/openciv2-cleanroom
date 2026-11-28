using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

/// <summary>Selected classic resources for a separate F06/N04 desktop load candidate.</summary>
internal static class LoadedHotseatGame
{
    public static HotseatDesktopGame? Start(NewGameRequest request, string saveDirectory,
        SinglePlayerDesktopPresentation presentation, CancellationToken cancellation,
        GameplayBundle? selectedRules, IRuleHookCompiler? hooks, Func<SetupPrompt, Task<SetupReply>> ask, IDesktopHotseatPersistence? persistence = null)
    {
        cancellation.ThrowIfCancellationRequested();
        string selectedPath = request.ScenarioPath ?? request.LoadPath ?? throw new ArgumentException("Select a classic game file");
        byte[]? capsule = null;
        if (request.LoadPath is not null && DesktopRuleSelection.IsContinuation(selectedPath))
        {
            capsule = DesktopRuleSelection.ReadContinuation(selectedPath, DesktopHotseatSaveCodec.MaximumBytes);
            if (DesktopHotseatSaveCodec.Recognizes(capsule))
            { return DesktopHotseatPersistence.Load(selectedPath, saveDirectory, presentation, selectedRules, hooks, cancellation, capsule, persistence, ask); }
            if (string.IsNullOrWhiteSpace(request.Directory) || !request.SeedValid)
            { throw new ArgumentException("Choose a classic content folder and a valid whole-number seed to load a custom-rule autosave."); }
        }
        var bundle = capsule is null ? selectedRules ?? GameplayContent.Builtin
            : DesktopRuleSelection.Match(RuleContinuationCodec.Decode(capsule).Bundle, selectedRules);
        if (request.ScenarioPath is not null && (bundle.CustomMode || DesktopRuleSelection.IsContinuation(selectedPath)))
        { throw new NotSupportedException("Custom-rule hotseat scenarios and native scenario packages are not available yet."); }
        var scenario = request.ScenarioPath is null ? null : new DesktopScenarioSetup(Path.GetFullPath(selectedPath), ask, cancellation);
        var data = new ClassicStorage(Path.GetFullPath(request.Directory));
        var storage = DesktopGameStorage.Native(saveDirectory);
        var preferences = new ProcessContext();
        if (PreferenceFiles.Load(preferences, new(1024, true), storage.Files) == PreferenceLoadStatus.Input)
        { throw new IOException("Could not read gameplay preferences"); }
        var workspace = new TextWorkspace();
        var text = new TextFiles(new ClassicTextFiles(data).Open);
        ClassicFileState? files = null;
        ClassicReader Reader() => new(workspace, files!.Text, text, TextCase.Ascii);
        DesktopClassicGameplayContent? gameplay = null;
        var services = new LoadedSinglePlayerServices(ClassicStorage.ClassicPath(data.Working), (runtime, selected) =>
        {
            files = selected;
            scenario?.Bind(runtime, Reader);
            return new(new(data, () => { }, data.ChangeDirectory, data.Exists, ClassicStorage.PathEqual, () =>
            {
                using var rules = new ClassicRuleContext(selected, workspace, text, data.Exists, TextCase.Ascii);
                return rules.Load();
            }), TextCase.Ascii.UppercasePath, _ => { }, (directory, _) => new(
                Directory.EnumerateFiles(directory.Replace('\\', Path.DirectorySeparatorChar))
                    .Where(path => Path.GetExtension(path).Equals(".ALT", StringComparison.OrdinalIgnoreCase))
                    .Select(Path.GetFileName).Select(name => name!)), () =>
            {
                using var reader = Reader();
                return new ClassicEventParser(reader,
                    civ => CivilizationText.Plural(runtime.World, runtime.Process.Rules, civ),
                    unit => RuleText.Display(runtime.Process.Rules.Definitions.Units[unit].Identity.Name),
                    (a, b) => TextCase.Ascii.Equal(ClassicText.EncodeWindows1252(a), ClassicText.EncodeWindows1252(b))).ReadCatalog();
            }, null!, () => { }, () => { }, _ => { }, _ => { }, null!);
        }, bundle.Values, (runtime, selected) =>
        {
            cancellation.ThrowIfCancellationRequested();
            files = selected;
            selected.Text.Search = selected.ScenarioDirectory;
            gameplay?.Dispose();
            gameplay = null;
            gameplay = new(ClassicGameplayResources.Capture(data, selected.Text, selected.GameStem,
                runtime.World.Events.Collection, selected.ScenarioDirectory, selected.Text.Home));
            presentation.ClearPrivateView();
            presentation.Restore(presentation.Capture() with { Cursor = selected.Cursor });
            var loaded = gameplay.Load(runtime, selected.Starts, bundle, selected.RecordBytes!.Map!, true);
            selected.Text.Working = selected.Text.Home; // Retain C01's post-name-load scratch effect.
            return loaded;
        }, new(new(false), 0, 0, "", "Diplomat", ""), new DesktopClassicRansom(() => gameplay!), presentation.Create,
            new ClassicPreferenceWriter(storage.Files), new(storage.Files),
            new(storage.Working, new(storage.Files, storage.Rename, storage.ChangeDirectory, () => "Auto")))
        { Bundle = bundle, RuleHooks = hooks };
        string path = Path.Combine(storage.Working, scenario is null ? "Loaded.HOT" : "Scenario.HOT");
        // The wrapper takes media ownership before invoking the load factory and
        // releases it even when core reading or gameplay composition fails.
        var identity = GeneratedGameOptions.NextRuntime();
        var seeds = new Seeds(request.Seed, request.Seed ^ 0x9e3779b97f4a7c15UL);
        HotseatDesktopGame? owner;
        if (scenario is not null)
        {
            var options = new GeneratedGameSetup(ask, cancellation);
            // The desktop wrapper replaces these effects before constructing the owner.
            var setup = new ScenarioHotseatServices(new(services, new(() => { }, _ => { }, () => { }, () => { }, () => { }, () => { })),
                scenario.ChooseFile, scenario.LoadAccess,
                scenario.LoadDecision, scenario.LocalPreparation(options), scenario.LocalHumans, options.ChoosePlayerCount,
                () => presentation.Restore(presentation.Capture() with { SuppressWonders = false }), () => presentation.SuppressWonders);
            owner = HotseatDesktopGame.StartScenario(identity, seeds, PreferenceFiles.Capture(preferences), setup,
                presentation, path, game => game.SaveClassic(path, storage.Files), () => gameplay?.Dispose(), cancellation);
        }
        else
        {
            owner = HotseatDesktopGame.Load(identity, seeds,
                PreferenceFiles.Capture(preferences), ClassicStorage.ClassicPath(Path.GetFullPath(selectedPath)),
                services, presentation, path, game => game.SaveClassic(path, storage.Files), () => gameplay?.Dispose(), capsule);
        }
        if (owner is not null)
        {
            try
            { DesktopHotseatPersistence.Attach(owner, gameplay!.Resources, true, Path.ChangeExtension(path, ".oc2save"), storage.Files, primary: bundle.CustomMode, persistence: persistence); }
            catch { owner.Dispose(); throw; }
        }
        return owner;
    }
}
