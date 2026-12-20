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
        GameplayBundle? selectedRules, IRuleHookCompiler? hooks, Func<SetupPrompt, Task<SetupReply>> ask, IDesktopHotseatPersistence? persistence = null, DesktopNativeScenario? native = null)
    {
        cancellation.ThrowIfCancellationRequested();
        if (native?.Generated == true)
        {
            return GeneratedHotseatGame.Start(request, saveDirectory, presentation, ask, cancellation,
                DesktopRuleSelection.Match(native.Pack.Gameplay.Bundle, selectedRules), hooks, persistence, native);
        }

        string selectedPath = request.ScenarioPath ?? request.LoadPath ?? (native is not null ? Path.Combine(request.Directory, "native.scn") : throw new ArgumentException("Select a game file"));
        byte[]? capsule = null;
        if (request.LoadPath is not null && DesktopRuleSelection.IsContinuation(selectedPath))
        {
            capsule = DesktopRuleSelection.ReadContinuation(selectedPath, DesktopHotseatSaveCodec.MaximumBytes);
            DesktopRuleSelection.CheckDesktopFormat(capsule, hotseat: true);
            if (DesktopHotseatSaveCodec.Recognizes(capsule))
            { return DesktopHotseatPersistence.Load(selectedPath, saveDirectory, presentation, selectedRules, hooks, cancellation, capsule, persistence, ask); }
        }
        bool nativeEvents = native is not null || capsule is not null && DesktopRuleSelection.IsScenarioContinuation(capsule);
        var artwork = native is not null && capsule is null ? DesktopStockMedia.SelectArtwork() : null;
        ContentArchive? modern = null;
        var exclusions = ClassicSaveExclusions.None;
        if (capsule is null && native is null && request.ScenarioPath is null)
        {
            exclusions = DesktopBases.SaveExclusions(selectedPath);
            var sources = DesktopRuleSelection.SaveSources(request.Directory, selectedPath);
            modern = sources.Base;
            request = request with { Directory = sources.Directory };
        }
        bool standalone = string.IsNullOrWhiteSpace(request.Directory) && DesktopRuleSelection.HasPackageRules(native, capsule);
        if (string.IsNullOrWhiteSpace(request.Directory) && !standalone || !request.SeedValid)
        { throw new ArgumentException("Choose a classic content folder and a valid whole-number seed for this save format."); }
        if (standalone)
        {
            Directory.CreateDirectory(saveDirectory);
            request = request with { Directory = Path.GetFullPath(saveDirectory) };
            if (native is not null)
            {
                selectedPath = Path.Combine(request.Directory, "native.scn");
            }
        }
        var bundle = native is not null ? DesktopRuleSelection.Match(native.Pack.Gameplay.Bundle, selectedRules)
            : capsule is null ? selectedRules ?? GameplayContent.Builtin : DesktopRuleSelection.SelectContinuation(capsule, selectedRules);
        if (request.ScenarioPath is not null && DesktopRuleSelection.IsContinuation(selectedPath))
        { throw new NotSupportedException("Choose a classic .SCN or .SAV file to start a hotseat scenario."); }
        var scenario = request.ScenarioPath is null && native is null ? null : new DesktopScenarioSetup(Path.GetFullPath(selectedPath), ask, cancellation, native?.Briefing);
        var data = new ClassicStorage(Path.GetFullPath(request.Directory));
        var storage = DesktopGameStorage.Native(saveDirectory);
        var preferences = new ProcessContext();
        if (PreferenceFiles.Load(preferences, new(1024, true), storage.Files) == PreferenceLoadStatus.Input)
        { throw new IOException("Could not read gameplay preferences"); }
        var workspace = new TextWorkspace();
        var text = new TextFiles(standalone ? (_, _) => new() : new ClassicTextFiles(data).Open);
        ClassicFileState? files = null;
        ClassicReader Reader() => new(workspace, files!.Text, text, TextCase.Ascii);
        DesktopClassicGameplayContent? gameplay = null;
        var services = new LoadedSinglePlayerServices(ClassicStorage.ClassicPath(data.Working), (runtime, selected) =>
        {
            files = selected;
            scenario?.Bind(runtime, Reader);
            return new(new(data, () => { }, standalone ? _ => { }
            : data.ChangeDirectory,
                standalone ? (_, _) => false : data.Exists, ClassicStorage.PathEqual, () =>
            {
                using var rules = new ClassicRuleContext(selected, workspace, text, data.Exists, TextCase.Ascii);
                return rules.Load(modern is null ? null : NativeRules.Load(modern.Load()).Input,
                    (exclusions & ClassicSaveExclusions.Rules) == 0);
            }), TextCase.Ascii.UppercasePath, _ => { }, (directory, _) => new(
                Directory.EnumerateFiles(directory.Replace('\\', Path.DirectorySeparatorChar))
                    .Where(path => Path.GetExtension(path).Equals(".ALT", StringComparison.OrdinalIgnoreCase))
                    .Select(Path.GetFileName).Select(name => name!)), () =>
            {
                using var reader = Reader();
                var catalog = new ClassicEventParser(reader,
                    civ => CivilizationText.Plural(runtime.World, runtime.Process.Rules, civ),
                    unit => RuleText.Display(runtime.Process.Rules.Definitions.Units[unit].Identity.Name),
                    (a, b) => TextCase.Ascii.Equal(ClassicText.EncodeWindows1252(a), ClassicText.EncodeWindows1252(b))).ReadCatalog();
                if (capsule is null)
                { gameplay?.CaptureEventWaves(catalog); }
                return catalog;
            }, null!, () => { }, () => { }, _ =>
            {
                // ConfigureSound runs after F06 has installed the final event catalog, before dispatch.
                if (capsule is null && native is null && gameplay is { } content)
                {
                    content.PublishResources(content.Resources.CaptureOrdinaryEffects(data));
                    if (scenario is not null)
                    { scenario.ContentSummary = DesktopBases.Summary(content.Resources) + content.EventSummary; }
                }
            }, _ => { }, null!);
        }, bundle.Values, (runtime, selected) =>
        {
            cancellation.ThrowIfCancellationRequested();
            files = selected;
            selected.Text.Search = selected.ScenarioDirectory;
            gameplay?.Dispose();
            gameplay = null;
            gameplay = new(standalone ? DesktopPackageMedia.Install(DesktopStockMedia.Standalone(ClassicGameplayResources.WithoutClassicFiles(
                data.Working, selected.Text, selected.GameStem, selected.ScenarioDirectory, selected.Text.Home), native?.Pack, fresh: capsule is null), native?.Pack ?? (capsule is not null && DesktopRuleSelection.IsScenarioContinuation(capsule) ? ScenarioContinuationCodec.Decode(capsule).Pack : null), artwork)
                : DesktopPackageMedia.Install(DesktopStockMedia.Capture(data, selected.Text, selected.GameStem,
                nativeEvents ? new EventCollection() : runtime.World.Events.Collection, selected.ScenarioDirectory, selected.Text.Home, selectedFile: capsule is null && native is null, scenarioEntry: scenario is not null, fresh: capsule is null, package: native?.Pack,
                deferEffects: capsule is null && native is null, modernBase: modern, exclusions: exclusions), native?.Pack, artwork));
            if (scenario is not null)
            {
                scenario.Artwork = gameplay.Resources.Artwork?.Selection;
                scenario.ContentSummary = DesktopBases.Summary(gameplay.Resources);
            }
            presentation.ClearPrivateView();
            presentation.Restore(presentation.Capture() with { Cursor = selected.Cursor });
            var loaded = gameplay.Load(runtime, selected.Starts, bundle, selected.RecordBytes!.Map!, !nativeEvents, nativeEvents);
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
        HotseatDesktopGame? owner = null;
        if (scenario is not null)
        {
            var options = new GeneratedGameSetup(ask, cancellation);
            // The desktop wrapper replaces these effects before constructing the owner.
            var setup = new ScenarioHotseatServices(new(services, new(() => { }, _ => { }, () => { }, () => { }, () => { }, () => { })),
                scenario.ChooseFile, scenario.LoadAccess,
                scenario.LoadDecision, scenario.LocalPreparation(options), scenario.LocalHumans, options.ChoosePlayerCount,
                () => presentation.Restore(presentation.Capture() with { SuppressWonders = false }), () => presentation.SuppressWonders);
            owner = HotseatDesktopGame.StartScenario(identity, seeds, PreferenceFiles.Capture(preferences), setup,
                presentation, path, game => game.SaveClassic(owner!.ManualSave.Resolve(path), storage.Files), () => gameplay?.Dispose(), cancellation,
                native is null ? null : new(native.Content, native.Id, resource => gameplay!.PlayNativeWave(resource), track => gameplay!.PlayNativeTrack(track), native.EnableScripts),
                native is null ? null : scenario.RetryNative);
        }
        else
        {
            owner = HotseatDesktopGame.Load(identity, seeds,
                PreferenceFiles.Capture(preferences), ClassicStorage.ClassicPath(Path.GetFullPath(selectedPath)),
                services, presentation, path, game => game.SaveClassic(owner!.ManualSave.Resolve(path), storage.Files), () => gameplay?.Dispose(), capsule, nativeEvents, resource => gameplay!.PlayNativeWave(resource), track => gameplay!.PlayNativeTrack(track));
        }
        if (owner is not null)
        {
            owner.Music = gameplay!.Music;
            gameplay!.AttachEffects(owner);
            try
            { DesktopHotseatPersistence.Attach(owner, gameplay!.Resources, !nativeEvents, Path.Combine(storage.Working, scenario is null ? "Hotseat-Loaded.oc2save" : "Hotseat-Scenario.oc2save"), storage.Files, primary: bundle.CustomMode || nativeEvents, persistence: persistence); }
            catch { owner.Dispose(); throw; }
        }
        return owner;
    }
}
