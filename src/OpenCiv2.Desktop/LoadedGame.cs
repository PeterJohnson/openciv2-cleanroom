using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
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
        DesktopGameStorage? suppliedStorage = null, bool ordinaryReplay = false, GameplayBundle? selectedRules = null, IRuleHookCompiler? ruleHooks = null,
        DesktopReplayStartup? replayStartup = null)
        => StartCore(contentDirectory, selectedPath, saveDirectory, seed, presentation, cancellation, suppliedStorage,
            ordinaryReplay, selectedRules, ruleHooks, null, replayStartup: replayStartup)!;

    public static SinglePlayerDesktopGame? StartSelected(string contentDirectory, string selectedPath, string saveDirectory,
        ulong seed, SinglePlayerDesktopPresentation presentation, Func<SetupPrompt, Task<SetupReply>> ask,
        CancellationToken cancellation, GameplayBundle? selectedRules, IRuleHookCompiler? ruleHooks, IDesktopScenarioPersistence? persistence,
        DesktopNativeReplay? recording = null, bool seedValid = true)
        => StartCore(contentDirectory, selectedPath, saveDirectory, seed, presentation, cancellation, null,
            false, selectedRules, ruleHooks, null, persistence: persistence, approve: ask, recording: recording, seedValid: seedValid);

    public static SinglePlayerDesktopGame? StartScenario(string contentDirectory, string selectedPath, string saveDirectory,
        ulong seed, SinglePlayerDesktopPresentation presentation, Func<SetupPrompt, Task<SetupReply>> ask,
        CancellationToken cancellation, GameplayBundle? selectedRules = null, IRuleHookCompiler? ruleHooks = null, IDesktopScenarioPersistence? persistence = null)
        => StartCore(contentDirectory, selectedPath, saveDirectory, seed, presentation, cancellation, null,
            false, selectedRules, ruleHooks, new(selectedPath, ask, cancellation), persistence: persistence);

    public static SinglePlayerDesktopGame? StartNativeScenario(string contentDirectory, string saveDirectory,
        ulong seed, SinglePlayerDesktopPresentation presentation, Func<SetupPrompt, Task<SetupReply>> ask,
        CancellationToken cancellation, DesktopNativeScenario native, GameplayBundle? selectedRules = null, IRuleHookCompiler? ruleHooks = null,
        IDesktopScenarioPersistence? persistence = null, DesktopNativeReplay? recording = null, bool customize = false)
    {
        if (native.Generated)
        {
            var choices = new GeneratedGameSetup(ask, cancellation);
            return new GeneratedGameOptions(seed) { NativePackage = native, NativeRecording = recording, SelectedRules = selectedRules, RuleHooks = ruleHooks, Persistence = persistence }
                .Start(contentDirectory, saveDirectory, presentation, choices, choices, choices.Parameter, customize ? NewWorldChoice.Customize : NewWorldChoice.Random, choices.Introduce, cancellation);
        }
        return StartCore(contentDirectory, Path.Combine(contentDirectory, "native.scn"), saveDirectory, seed, presentation, cancellation,
            null, false, selectedRules, ruleHooks, new("", ask, cancellation, native.Briefing), native, persistence, recording: recording);
    }

    private static SinglePlayerDesktopGame? StartCore(string contentDirectory, string selectedPath, string saveDirectory,
        ulong seed, SinglePlayerDesktopPresentation presentation, CancellationToken cancellation,
        DesktopGameStorage? suppliedStorage, bool ordinaryReplay, GameplayBundle? selectedRules, IRuleHookCompiler? ruleHooks,
        DesktopScenarioSetup? scenario, DesktopNativeScenario? native = null, IDesktopScenarioPersistence? persistence = null,
        Func<SetupPrompt, Task<SetupReply>>? approve = null, DesktopNativeReplay? recording = null, bool seedValid = true, DesktopReplayStartup? replayStartup = null)
    {
        cancellation.ThrowIfCancellationRequested();
        byte[]? capsule = DesktopRuleSelection.IsContinuation(selectedPath)
            ? replayStartup?.SelectedBytes ?? DesktopRuleSelection.ReadContinuation(selectedPath, Math.Max(Math.Max(DesktopSinglePlayerSaveCodec.MaximumBytes, DesktopNativeContentSaveCodec.MaximumBytes),
                DesktopScenarioResourcesCodec.MaximumBytes(persistence?.MaximumBytes ?? ScenarioContinuationCodec.MaximumBytes))) : null;
        if (scenario is not null && capsule is not null)
        { throw new NotSupportedException("Choose a classic .SCN or .SAV file to start a scenario."); }
        if (capsule is not null)
        {
            DesktopRuleSelection.CheckDesktopFormat(capsule, hotseat: false);
        }

        if (capsule is not null && DesktopNativeContentSaveCodec.Recognizes(capsule))
        {
            if (ordinaryReplay || suppliedStorage is not null)
            { throw new NotSupportedException("Use native scenario recording for this checkpoint."); }
            return DesktopNativeContentPersistence.Load(capsule, saveDirectory, presentation, selectedRules, ruleHooks, cancellation, persistence, recording);
        }
        if (capsule is not null && DesktopScenarioResourcesCodec.Recognizes(capsule))
        {
            if (ordinaryReplay || suppliedStorage is not null)
            { throw new NotSupportedException("Use native scenario recording for this checkpoint."); }
            return DesktopScenarioResources.Load(capsule, saveDirectory, presentation, selectedRules, ruleHooks, cancellation, persistence, approve, recording);
        }
        if (capsule is not null && DesktopSinglePlayerSaveCodec.Recognizes(capsule))
        {
            if (recording is not null || ordinaryReplay || suppliedStorage is not null)
            { throw new NotSupportedException("Recording native ordinary checkpoints is not supported yet."); }
            return DesktopSinglePlayerPersistence.Load(capsule, saveDirectory, presentation, selectedRules, ruleHooks, cancellation, persistence, approve);
        }
        var artwork = native is not null && capsule is null ? DesktopStockMedia.SelectArtwork() : null;
        var modern = replayStartup?.ModernBase;
        var exclusions = replayStartup?.Exclusions ?? (capsule is null && native is null && scenario is null
            ? DesktopBases.SaveExclusions(selectedPath) : ClassicSaveExclusions.None);
        if (capsule is null && native is null && scenario is null && replayStartup is null)
        { (contentDirectory, modern) = DesktopRuleSelection.SaveSources(contentDirectory, selectedPath); }
        bool standalone = string.IsNullOrWhiteSpace(contentDirectory) && DesktopRuleSelection.HasPackageRules(native, capsule);
        if (string.IsNullOrWhiteSpace(contentDirectory) && !standalone || !seedValid)
        { throw new ArgumentException("Choose a classic content folder and a valid whole-number seed for this save format."); }
        if (standalone)
        { Directory.CreateDirectory(saveDirectory); contentDirectory = Path.GetFullPath(saveDirectory); }
        var data = new ClassicStorage(contentDirectory);
        Func<string, string, bool> exists = standalone ? (_, _) => false : replayStartup is null ? data.Exists : replayStartup.Exists;
        Action<string> changeDirectory = standalone ? _ => { }
        : replayStartup is null ? data.ChangeDirectory : replayStartup.ChangeDirectory;
        var storage = recording?.Initialize(data, saveDirectory) ?? suppliedStorage ?? DesktopGameStorage.Native(saveDirectory);
        var preferences = new ProcessContext();
        if (PreferenceFiles.Load(preferences, new(1024, true), storage.Files) == PreferenceLoadStatus.Input)
        { throw new IOException("Could not read gameplay preferences"); }
        var workspace = new TextWorkspace();
        var text = new TextFiles(standalone ? (_, _) => new() : replayStartup is not null ? replayStartup.Open : recording is null ? new ClassicTextFiles(data).Open : recording.Open);
        ClassicFileState? files = null;
        ClassicReader Reader() => new(workspace, files!.Text, text, TextCase.Ascii);
        var resume = capsule is null ? null : persistence?.Read(capsule);
        if (recording is not null && resume is { SupportsReplay: false })
        { throw new InvalidOperationException("Player step recording is not supported yet"); }
        if (scenario is not null && capsule is not null)
        { throw new NotSupportedException("Choose a classic .SCN or .SAV file to start a scenario."); }
        if (resume is not null && (approve is null || !resume.Approve(approve, cancellation)))
        { return null; }
        bool nativeResume = capsule is not null && DesktopRuleSelection.IsScenarioContinuation(capsule);
        if (ordinaryReplay && nativeResume)
        { throw new NotSupportedException("Native scenario replay is not yet supported."); }
        var bundle = resume is not null ? DesktopRuleSelection.Match(resume.Owner.ReadContent().Load().Gameplay.Bundle, selectedRules)
            : native is not null ? DesktopRuleSelection.Match(native.Pack.Gameplay.Bundle, selectedRules)
            : capsule is null ? selectedRules ?? GameplayContent.Builtin : DesktopRuleSelection.SelectContinuation(capsule, selectedRules);
        var values = bundle.Values;
        ClassicGameMedia? media = null;
        DesktopClassicGameplayContent? captured = null;
        bool captureOrdinary = replayStartup is not null || native is null && resume is null && !nativeResume && !ordinaryReplay && recording is null && suppliedStorage is null;
        SinglePlayerGame? game = null;
        try
        {
            var services = new LoadedSinglePlayerServices(ClassicStorage.ClassicPath(replayStartup?.Home ?? contentDirectory), (runtime, selected) =>
            {
                files = selected;
                scenario?.Bind(runtime, Reader);
                var core = new CoreLoadServices((IFileStorage?)replayStartup ?? data, () => { }, changeDirectory, exists, ClassicStorage.PathEqual, () =>
                {
                    using var rules = new ClassicRuleContext(selected, workspace, text, exists, TextCase.Ascii);
                    return rules.Load(modern is null ? null : NativeRules.Load(modern.Load()).Input,
                        (exclusions & ClassicSaveExclusions.Rules) == 0);
                });
                return new(core, TextCase.Ascii.UppercasePath, _ => { }, (directory, _) => replayStartup is not null
                    ? throw new InvalidDataException("Ordinary replay does not capture scenario alternatives") : new(
                    Directory.EnumerateFiles(directory.Replace('\\', Path.DirectorySeparatorChar))
                        .Where(path => Path.GetExtension(path).Equals(".ALT", StringComparison.OrdinalIgnoreCase))
                        .Select(path => Path.GetFileName(path))), () =>
                {
                    using var reader = Reader();
                    var catalog = new ClassicEventParser(reader,
                        civ => CivilizationText.Plural(runtime.World, runtime.Process.Rules, civ),
                        unit => RuleText.Display(runtime.Process.Rules.Definitions.Units[unit].Identity.Name),
                        (a, b) => TextCase.Ascii.Equal(ClassicText.EncodeWindows1252(a), ClassicText.EncodeWindows1252(b))).ReadCatalog();
                    if (capsule is null)
                    { captured?.CaptureEventWaves(catalog); }
                    return catalog;
                }, null!, () => { }, () => { }, _ =>
            {
                // ConfigureSound runs after F06 has installed the final event catalog, before dispatch.
                if (capsule is null && native is null && replayStartup is null && captured is { } content)
                {
                    content.PublishResources(content.Resources.CaptureOrdinaryEffects(data));
                    if (scenario is not null)
                    { scenario.ContentSummary = DesktopBases.Summary(content.Resources) + content.EventSummary; }
                }
            }, _ => { }, null!);
            }, values, (runtime, selected) =>
            {
                cancellation.ThrowIfCancellationRequested();
                files = selected;
                recording?.Bind(runtime, data.Working);
                if (ordinaryReplay && (runtime.World.Globals.Status.Scenario || runtime.World.Events.Loaded || runtime.World.Events.Collection.Count != 0))
                { throw new InvalidDataException("Loaded replay currently requires an ordinary save without scenario events."); }
                if (resume is null)
                { selected.Text.Search = selected.ScenarioDirectory; }
                if (captureOrdinary || native is not null || resume is not null || nativeResume)
                {
                    captured?.Dispose();
                    captured = null;
                    captured = replayStartup?.CreateContent(data, selected.Text, selected.GameStem, runtime.World.Events.Collection,
                        selected.ScenarioDirectory, selected.Text.Home, () => selected.ScenarioDirectory)
                        ?? new(standalone ? DesktopPackageMedia.Install(DesktopStockMedia.Standalone(ClassicGameplayResources.WithoutClassicFiles(
                            data.Working, selected.Text, selected.GameStem, selected.ScenarioDirectory, selected.Text.Home), native?.Pack, fresh: capsule is null), native?.Pack ?? (capsule is not null && DesktopRuleSelection.IsScenarioContinuation(capsule) ? ScenarioContinuationCodec.Decode(capsule).Pack : null), artwork)
                            : DesktopPackageMedia.Install(DesktopStockMedia.Capture(data, selected.Text, selected.GameStem,
                            runtime.World.Events.Collection, selected.ScenarioDirectory, selected.Text.Home, selectedFile: capsule is null && native is null, scenarioEntry: scenario is not null, fresh: capsule is null, package: native?.Pack,
                            deferEffects: capsule is null && native is null && replayStartup is null, modernBase: modern, exclusions: exclusions), native?.Pack, artwork), restored: capsule is not null);
                    if (scenario is not null)
                    {
                        scenario.Artwork = captured.Resources.Artwork?.Selection;
                        scenario.ContentSummary = DesktopBases.Summary(captured.Resources);
                    }
                    if (resume is null)
                    { presentation.Cursor = selected.Cursor; }
                    recording?.UseResources(captured.Resources);
                    if (recording is not null)
                    { captured.ResourcesChanged += recording.UseResources; captured.SoundPublished += recording.SoundPublished; captured.GraphicsPublished += recording.GraphicsPublished; }
                    var loaded = captured.Load(runtime, selected.Starts, bundle, selected.RecordBytes!.Map!, true,
                        nativeEvents: !captureOrdinary);
                    if (captureOrdinary)
                    { selected.Text.Working = selected.Text.Home; }
                    return loaded;
                }
                media?.Dispose();
                media = new(data, selected.ScenarioDirectory, selected.Text.Home,
                    recording is null ? null : recording.Waves!.Exists, recording is null ? null : recording.Waves!.TryRead, () => selected.ScenarioDirectory);
                media.Music.BindPreference(() => runtime.World.Globals.GameOptions.Music);
                if (resume is null)
                { presentation.Cursor = selected.Cursor; }
                var directories = (selected.Text.Working, selected.Text.Search, selected.Text.Home, selected.Text.Extension);
                try
                {
                    return new ClassicGameplayContent(workspace, selected.Text, text, TextCase.Ascii).Load(runtime.Process.Rules,
                    new(), selected.Starts, values, selected.RecordBytes!.Map!, media, new ClassicScenarioText(runtime.Process).Prepare,
                    "Food", " (Spy)", selected.GameStem, loadCityContent: native is null && resume is null && !nativeResume);
                }
                finally
                {
                    if (resume is not null)
                    { (selected.Text.Working, selected.Text.Search, selected.Text.Home, selected.Text.Extension) = directories; }
                }
            }, new(new(false), 0, 0, "", "Diplomat", ""), new DeferredRansom(Reader, () => captured), presentation.Create,
                new ClassicPreferenceWriter(storage.Files), new(storage.Files),
                new(storage.Working, new(storage.Files, storage.Rename, storage.ChangeDirectory, () => "Auto")))
            { Bundle = bundle, RuleHooks = ruleHooks };
            var identity = GeneratedGameOptions.NextRuntime();
            var seeds = new Seeds(seed, seed ^ 0x9e3779b97f4a7c15UL);
            NativeScenarioOwnerRestoration? restored = null;
            if (resume is not null)
            {
                restored = SinglePlayerGame.RestoreNativeScenarioOwner(resume.Owner, services,
                    PlayNativeWave, PlayNativeTrack,
                    resume.Owner.Authorizations, new SystemPlatformClock(), authorizedPlayers: resume.PlayerAuthorizations);
                game = restored.Game;
            }
            else if (scenario is not null)
            {
                var started = native is null ? SinglePlayerGame.StartScenario(identity, seeds, PreferenceFiles.Capture(preferences),
                    new(services, scenario.ChooseFile, scenario.LoadDecision, scenario.Services), cancellation)
                    : SinglePlayerGame.StartNativeScenario(identity, seeds, PreferenceFiles.Capture(preferences),
                        new(native.Content, native.Id, PlayNativeWave, PlayNativeTrack, native.EnableScripts),
                        new(services, scenario.LoadDecision, scenario.Services, scenario.RetryNative), cancellation);
                game = started.Game;
                if (game is null)
                {
                    if (started.Status is null)
                    { media?.Dispose(); captured?.Dispose(); return null; }
                    throw new InvalidDataException("Scenario could not be read: " + started.Status);
                }
            }
            else
            {
                var loaded = capsule is null
                    ? SinglePlayerGame.LoadClassic(identity, seeds, PreferenceFiles.Capture(preferences), ClassicStorage.ClassicPath(selectedPath), services)
                    : nativeResume ? SinglePlayerGame.LoadScenarioContinuation(identity, seeds, PreferenceFiles.Capture(preferences),
                        ClassicStorage.ClassicPath(selectedPath), capsule, services, PlayNativeWave, PlayNativeTrack)
                    : SinglePlayerGame.LoadContinuation(identity, seeds, PreferenceFiles.Capture(preferences), ClassicStorage.ClassicPath(selectedPath), capsule, services);
                game = loaded.Game;
                if (game is null)
                { throw new InvalidDataException("Classic save could not be read: " + loaded.Status); }
            }
            cancellation.ThrowIfCancellationRequested();
            bool continuation = native is not null || bundle.CustomMode || capsule is not null;
            string path = Path.Combine(storage.Working, scenario is not null || native is not null
                ? continuation ? "Single-Scenario.oc2save" : "Scenario.SAV"
                : continuation ? "Single-Loaded.oc2save" : "Loaded.SAV");
            var candidate = game;
            SinglePlayerDesktopGame? owner = null;
            owner = new SinglePlayerDesktopGame(candidate, () => continuation ? candidate.SaveContinuation(owner!.ManualSave.Resolve(path), storage.Files)
                : candidate.SaveClassic(owner!.ManualSave.Resolve(path), storage.Files), path, presentation, () => { media?.Dispose(); captured?.Dispose(); })
            { Music = captured?.Music ?? media?.Music, CosmicRuleEditor = DesktopCosmicRuleEditor.Bind(candidate), TribeRuleEditor = DesktopTribeRuleEditor.Bind(candidate), TerrainRuleEditor = DesktopTerrainRuleEditor.Bind(candidate), UnitRuleEditor = DesktopUnitRuleEditor.Bind(candidate, captured), UnitSoundEditor = DesktopUnitSoundEditor.Bind(candidate, captured), UnitAssetImporter = DesktopUnitAssetImporter.Bind(candidate, captured), RuleAssetImporter = DesktopRuleAssetImporter.Bind(candidate, captured), ImprovementEditor = DesktopImprovementRuleEditor.Bind(candidate), RuleEditor = DesktopAdvanceRuleEditor.Bind(candidate), EventEditor = DesktopEventEditor.Bind(candidate, captured), ScenarioModeEditor = DesktopScenarioFolders.Bind(candidate, captured) };
            try
            {
                if (resume is not null)
                { resume.Attach(owner, restored!, presentation, Archive); }
                else if (candidate.NativeScenarioId is not null)
                {
                    if (captured is not null)
                    { DesktopNativeContentPersistence.Attach(owner, presentation, captured, path, storage.Files); }
                    persistence?.Prepare(owner, presentation, Archive);
                }
                if (captured is not null && captureOrdinary && replayStartup is null)
                {
                    var save = DesktopSinglePlayerPersistence.Attach(owner, presentation, captured, true,
                        continuation ? path : Path.Combine(storage.Working, scenario is null ? "Single-Loaded.oc2save" : "Single-Scenario.oc2save"), storage.Files, primary: bundle.CustomMode || capsule is not null);
                    persistence?.PreparePlayer(owner, save);
                }
                if (standalone && captured is not null && resume is null)
                { DesktopPackageWorkspace.AttachWorldExport(owner, captured); }
                recording?.Attach(owner, presentation);
                if (captured is not null && (!captureOrdinary || replayStartup is not null))
                {
                    owner.ConfigureGraphics(() => captured.Resources.Graphics, captured.Resources.Artwork?.Selection);
                    DesktopEncyclopedia.Attach(owner, () => captured.Resources);
                }
                if (captured is not null)
                { captured.AttachEffects(owner); }
                return owner;
            }
            catch
            {
                try
                { owner.Dispose(); }
                finally { game = null; media = null; captured = null; }
                throw;
            }
        }
        catch { game?.Dispose(); media?.Dispose(); captured?.Dispose(); throw; }
        byte[] Archive(byte[] bytes) => DesktopScenarioResourcesCodec.Encode(bytes, captured!.Resources, persistence!.MaximumBytes);
        void PlayNativeWave(ResolvedResource resource)
        {
            if (captured is not null)
            { captured.PlayNativeWave(resource); }
            else
            { media!.PlayNativeWave(resource); }
        }
        void PlayNativeTrack(int track)
        {
            if (captured is not null)
            { captured.PlayNativeTrack(track); }
            else
            { media!.PlayNativeTrack(track); }
        }
    }

    private sealed class DeferredRansom(Func<ClassicReader> reader, Func<DesktopClassicGameplayContent?> captured) : IBarbarianRansomText
    {
        public BarbarianRansomText Read(MapPoint city) => captured()?.Read(city) ?? new ClassicRansomText(reader()).Read(city);
    }
}
