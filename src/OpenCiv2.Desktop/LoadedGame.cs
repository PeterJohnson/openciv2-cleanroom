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

/// <summary>Native F06 candidate loading with selected classic resources. Graphical
/// private decisions finish on the UI lane before replacing the active game.</summary>
internal static class LoadedGame
{
    public static SinglePlayerDesktopGame Start(string contentDirectory, string selectedPath, string saveDirectory,
        ulong seed, SinglePlayerDesktopPresentation presentation, CancellationToken cancellation,
        DesktopGameStorage? suppliedStorage = null, bool ordinaryReplay = false, GameplayBundle? selectedRules = null, IRuleHookCompiler? ruleHooks = null)
    {
        cancellation.ThrowIfCancellationRequested();
        var data = new ClassicStorage(contentDirectory);
        var storage = suppliedStorage ?? DesktopGameStorage.Native(saveDirectory);
        var preferences = new ProcessContext();
        if (PreferenceFiles.Load(preferences, new(1024, true), storage.Files) == PreferenceLoadStatus.Input)
        { throw new IOException("Could not read gameplay preferences"); }
        var workspace = new TextWorkspace();
        var text = new TextFiles(new ClassicTextFiles(data).Open);
        ClassicFileState? files = null;
        ClassicReader Reader() => new(workspace, files!.Text, text, TextCase.Ascii);
        byte[]? capsule = DesktopRuleSelection.IsContinuation(selectedPath) ? DesktopRuleSelection.ReadContinuation(selectedPath) : null;
        var bundle = capsule is null ? selectedRules ?? GameplayContent.Builtin : DesktopRuleSelection.SelectContinuation(capsule, selectedRules);
        var values = bundle.Values;
        ClassicGameMedia? media = null;
        SinglePlayerGame? game = null;
        try
        {
            var services = new LoadedSinglePlayerServices(ClassicStorage.ClassicPath(contentDirectory), (runtime, selected) =>
            {
                files = selected;
                var core = new CoreLoadServices(data, () => { }, data.ChangeDirectory, data.Exists, ClassicStorage.PathEqual, () =>
                {
                    using var rules = new ClassicRuleContext(selected, workspace, text, data.Exists, TextCase.Ascii);
                    return rules.Load();
                });
                return new(core, TextCase.Ascii.UppercasePath, _ => { }, (directory, _) => new(
                    Directory.EnumerateFiles(directory.Replace('\\', Path.DirectorySeparatorChar))
                        .Where(path => Path.GetExtension(path).Equals(".ALT", StringComparison.OrdinalIgnoreCase))
                        .Select(path => Path.GetFileName(path))), () =>
                {
                    using var reader = Reader();
                    return new ClassicEventParser(reader,
                        civ => CivilizationText.Plural(runtime.World, runtime.Process.Rules, civ),
                        unit => RuleText.Display(runtime.Process.Rules.Definitions.Units[unit].Identity.Name),
                        (a, b) => TextCase.Ascii.Equal(ClassicText.EncodeWindows1252(a), ClassicText.EncodeWindows1252(b))).ReadCatalog();
                }, null!, () => { }, null, _ => { }, _ => { }, null!);
            }, values, (runtime, selected) =>
            {
                cancellation.ThrowIfCancellationRequested();
                if (ordinaryReplay && (runtime.World.Globals.Status.Scenario || runtime.World.Events.Loaded || runtime.World.Events.Collection.Count != 0))
                { throw new InvalidDataException("Loaded replay currently requires an ordinary save without scenario events."); }
                selected.Text.Search = selected.ScenarioDirectory;
                media = new(data, selected.ScenarioDirectory, selected.Text.Home);
                presentation.Cursor = selected.Cursor;
                return new ClassicGameplayContent(workspace, selected.Text, text, TextCase.Ascii).Load(runtime.Process.Rules,
                    new(), selected.Starts, values, selected.RecordBytes!.Map!, media, lines => lines,
                    "Food", " (Spy)", selected.GameStem);
            }, new(new(false), 0, 0, "", "Diplomat", ""), new DeferredRansom(Reader), presentation.Create,
                new ClassicPreferenceWriter(storage.Files), new(storage.Files),
                new(storage.Working, new(storage.Files, storage.Rename, storage.ChangeDirectory, () => "Auto")))
            { Bundle = bundle, RuleHooks = ruleHooks };
            var identity = GeneratedGameOptions.NextRuntime();
            var seeds = new Seeds(seed, seed ^ 0x9e3779b97f4a7c15UL);
            var loaded = capsule is null
                ? SinglePlayerGame.LoadClassic(identity, seeds, PreferenceFiles.Capture(preferences), ClassicStorage.ClassicPath(selectedPath), services)
                : SinglePlayerGame.LoadContinuation(identity, seeds, PreferenceFiles.Capture(preferences), ClassicStorage.ClassicPath(selectedPath), capsule, services);
            game = loaded.Game;
            if (game is null)
            { throw new InvalidDataException("Classic save could not be read: " + loaded.Status); }
            cancellation.ThrowIfCancellationRequested();
            string path = Path.Combine(storage.Working, bundle.CustomMode || capsule is not null ? "Loaded.oc2save" : "Loaded.SAV");
            var candidate = game;
            return new(candidate, () => bundle.CustomMode || capsule is not null ? candidate.SaveContinuation(path, storage.Files)
                : candidate.SaveClassic(path, storage.Files), path, presentation, () => media?.Dispose());
        }
        catch { game?.Dispose(); media?.Dispose(); throw; }
    }

    private sealed class DeferredRansom(Func<ClassicReader> reader) : IBarbarianRansomText
    {
        public BarbarianRansomText Read(MapPoint city) => new ClassicRansomText(reader()).Read(city);
    }
}
