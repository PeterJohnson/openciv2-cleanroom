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
        GameplayBundle bundle, IRuleHookCompiler? hooks, Func<SetupPrompt, Task<SetupReply>> ask)
    {
        cancellation.ThrowIfCancellationRequested();
        string selectedPath = request.ScenarioPath ?? request.LoadPath ?? throw new ArgumentException("Select a classic game file");
        if (bundle.CustomMode || DesktopRuleSelection.IsContinuation(selectedPath))
        { throw new NotSupportedException("Hotseat native saves and custom-rule continuation are not supported yet."); }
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
        ClassicGameMedia? media = null;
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
            media?.Dispose();
            media = new(data, selected.ScenarioDirectory, selected.Text.Home);
            presentation.ClearPrivateView();
            presentation.Restore(presentation.Capture() with { Cursor = selected.Cursor });
            return new ClassicGameplayContent(workspace, selected.Text, text, TextCase.Ascii).Load(runtime.Process.Rules,
                new(), selected.Starts, bundle.Values, selected.RecordBytes!.Map!, media, new ClassicScenarioText(runtime.Process).Prepare,
                "Food", " (Spy)", selected.GameStem);
        }, new(new(false), 0, 0, "", "Diplomat", ""), new DeferredRansom(Reader), presentation.Create,
            new ClassicPreferenceWriter(storage.Files), new(storage.Files),
            new(storage.Working, new(storage.Files, storage.Rename, storage.ChangeDirectory, () => "Auto")))
        { Bundle = bundle, RuleHooks = hooks };
        string path = Path.Combine(storage.Working, scenario is null ? "Loaded.HOT" : "Scenario.HOT");
        // The wrapper takes media ownership before invoking the load factory and
        // releases it even when core reading or gameplay composition fails.
        var identity = GeneratedGameOptions.NextRuntime();
        var seeds = new Seeds(request.Seed, request.Seed ^ 0x9e3779b97f4a7c15UL);
        if (scenario is not null)
        {
            var options = new GeneratedGameSetup(ask, cancellation);
            // The desktop wrapper replaces these effects before constructing the owner.
            var setup = new ScenarioHotseatServices(new(services, new(() => { }, _ => { }, () => { }, () => { }, () => { }, () => { })),
                scenario.ChooseFile, scenario.LoadAccess,
                scenario.LoadDecision, scenario.LocalPreparation(options), scenario.LocalHumans, options.ChoosePlayerCount,
                () => presentation.Restore(presentation.Capture() with { SuppressWonders = false }), () => presentation.SuppressWonders);
            return HotseatDesktopGame.StartScenario(identity, seeds, PreferenceFiles.Capture(preferences), setup,
                presentation, path, game => game.SaveClassic(path, storage.Files), () => media?.Dispose(), cancellation);
        }
        return HotseatDesktopGame.Load(identity, seeds,
            PreferenceFiles.Capture(preferences), ClassicStorage.ClassicPath(Path.GetFullPath(selectedPath)),
            services, presentation, path, game => game.SaveClassic(path, storage.Files), () => media?.Dispose());
    }

    private sealed class DeferredRansom(Func<ClassicReader> reader) : IBarbarianRansomText
    {
        public BarbarianRansomText Read(MapPoint city) => new ClassicRansomText(reader()).Read(city);
    }
}
