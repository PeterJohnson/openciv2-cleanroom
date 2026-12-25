using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Avalonia;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

internal static class DesktopEntryPoint
{
    [STAThread]
    public static int Main(string[] args) => DesktopHost.Run(args);
}

/// <summary>Common native launcher used by the ordinary desktop and optional automation entry points.</summary>
public static class DesktopHost
{
    public static int Run(string[] args, Func<LocalGame, SessionPanel, IDesktopAutomation>? automation = null,
        LocalReplayRecorder? replay = null,
        Func<SinglePlayerGame, SessionPanel, IDesktopAutomation>? singlePlayerAutomation = null,
        DesktopReplayRecording? singlePlayerReplay = null, IRuleHookCompiler? ruleHooks = null,
        Func<SinglePlayerGame, SessionPanel, IDesktopAutomation>? scenarioAutomation = null,
        IDesktopScenarioPersistence? scenarioPersistence = null,
        Func<HotseatGame, SessionPanel, IHotseatDesktopAutomation>? hotseatAutomation = null, IDesktopHotseatPersistence? hotseatPersistence = null,
        Func<INetworkPlayerTasks, SessionPanel, IDesktopAutomation>? networkAutomation = null, params Assembly[] optionalAssemblies)
    {
        try
        {
            DesktopBases.Sound = DesktopBases.Articles = DesktopBases.Music = null;
            string? storageDirectory = null;
            bool localGame = false;
            bool generatedGame = false, loadedGame = false, seedOption = false;
            string? selectedSave = null;
            string? gameMode = null;
            string? classicContent = null;
            string? gameplayPath = null;
            var generated = new GeneratedGameOptions(unchecked((ulong)DateTime.UtcNow.Ticks));
            bool generatedOptions = false;
            string? assets = null,
                checkoutContent = null,
                fonts = null,
                observation = null,
                native = null,
                scenario = null,
                installation = null,
                artOnly = null,
                showcase = null,
                coldView = null;
            string? mediaRoot = null;
            string? renderer = null, gpuCache = null, rendererSettings = null;
            (int Width, int Height)? size = null;
            for (int i = 0; i < args.Length; i += 2)
            {
                if (i + 1 == args.Length)
                {
                    throw Usage();
                }

                switch (args[i])
                {
                    case "--checkout-content" when checkoutContent is null:
                        checkoutContent = args[i + 1];
                        break;
                    case "--assets" when assets is null:
                        assets = args[i + 1];
                        break;
                    case "--media" when mediaRoot is null:
                        mediaRoot = args[i + 1];
                        break;
                    case "--fonts" when fonts is null:
                        fonts = args[i + 1];
                        break;
                    case "--observe" when observation is null:
                        observation = args[i + 1];
                        break;
                    case "--map-art" when native is null:
                        native = args[i + 1];
                        break;
                    case "--scenario-art" when scenario is null:
                        scenario = args[i + 1];
                        break;
                    case "--sounds" when DesktopBases.Sound is null:
                        DesktopBases.Sound = DesktopBase.Parse(args[i + 1]);
                        break;
                    case "--music" when DesktopBases.Music is null:
                        DesktopBases.Music = DesktopBase.Parse(args[i + 1]);
                        break;
                    case "--civilopedia" when DesktopBases.Articles is null:
                        DesktopBases.Articles = DesktopBase.Parse(args[i + 1]);
                        break;
                    case "--classic-art" when artOnly is null && installation is null:
                        artOnly = args[i + 1];
                        break;
                    case "--installation-art" when installation is null && artOnly is null:
                        installation = args[i + 1];
                        break;
                    case "--game" when gameMode is null && args[i + 1] is "new" or "riverbend" or "alder-valley" or "generated" or "loaded":
                        gameMode = args[i + 1];
                        localGame = gameMode == "alder-valley";
                        generatedGame = gameMode == "generated";
                        loadedGame = gameMode == "loaded";
                        break;
                    case "--classic-content" when classicContent is null:
                        classicContent = args[i + 1];
                        break;
                    case "--gameplay" when gameplayPath is null:
                        gameplayPath = args[i + 1];
                        ArgumentException.ThrowIfNullOrWhiteSpace(gameplayPath);
                        break;
                    case "--load-save" when selectedSave is null:
                        selectedSave = args[i + 1];
                        break;
                    case "--seed":
                        generated = generated with { Seed = ulong.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture) };
                        seedOption = true;
                        break;
                    case "--world-size":
                        generated = generated with { Size = int.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture) };
                        generatedOptions = true;
                        break;
                    case "--difficulty":
                        generated = generated with { Difficulty = int.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture) };
                        generatedOptions = true;
                        break;
                    case "--opponents":
                        generated = generated with { Opponents = int.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture) };
                        generatedOptions = true;
                        break;
                    case "--barbarians":
                        generated = generated with { Barbarians = int.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture) };
                        generatedOptions = true;
                        break;
                    case "--tribe":
                        generated = generated with { Tribe = int.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture) };
                        generatedOptions = true;
                        break;
                    case "--leader":
                        generated = generated with { Leader = args[i + 1] };
                        generatedOptions = true;
                        break;
                    case "--topology" when args[i + 1] is "flat" or "cylindrical":
                        generated = generated with { Flat = args[i + 1] == "flat" };
                        generatedOptions = true;
                        break;
                    case "--showcase" when showcase is null:
                        showcase = args[i + 1];
                        break;
                    case "--cold-view" when coldView is null:
                        coldView = args[i + 1];
                        break;
                    case "--map-renderer" when renderer is null:
                        renderer = args[i + 1];
                        break;
                    case "--map-gpu-cache-mib" when gpuCache is null:
                        gpuCache = args[i + 1];
                        break;
                    case "--storage-directory" when storageDirectory is null:
                        storageDirectory = args[i + 1];
                        break;
                    case "--renderer-settings" when rendererSettings is null:
                        rendererSettings = args[i + 1];
                        break;
                    case "--window" when size is null:
                        string[] parts = args[i + 1].Split('x');
                        if (parts.Length != 2 || !int.TryParse(parts[0], out int width)
                            || !int.TryParse(parts[1], out int height)
                            ||
                            width is < 600 or > 5500 || height is < 500 or > 3200)
                        {
                            throw Usage();
                        }

                        size = (width, height);
                        break;
                    default:
                        throw Usage();
                }
            }

            if (Environment.GetEnvironmentVariable("OPENCIV2_MAP_EXPERIMENT") == "1")
            {
                renderer ??= Environment.GetEnvironmentVariable("OPENCIV2_MAP_COMPOSITION");
                gpuCache ??= Environment.GetEnvironmentVariable("OPENCIV2_MAP_GPU_CACHE_MIB");
            }
            foreach (var source in new[] { DesktopBases.Sound, DesktopBases.Articles, DesktopBases.Music })
            {
                if (source is { Mode: ContentMode.Classic } && !GraphicsPreferences.IsInstallation(source.Directory))
                { throw new ArgumentException("Choose the original game folder containing RULES.TXT for Classic content."); }
            }
            if ((artOnly ?? installation) is { } artworkRoot && !GraphicsPreferences.IsInstallation(artworkRoot))
            { throw new ArgumentException("Classic artwork requires the original game folder containing RULES.TXT."); }
            string videoRoot = Path.Combine(AppContext.BaseDirectory, "video");
            bool videoAvailable = OperatingSystem.IsLinux() || WindowsVideo.Installed(videoRoot);
            var mediaDecoder = new NativeVideoDecoder(Path.Combine(videoRoot, WindowsVideo.Tool("ffmpeg")),
                Path.Combine(videoRoot, WindowsVideo.Tool("ffprobe")));
            mediaRoot ??= Path.Combine(AppContext.BaseDirectory, "content", "media");
            DesktopStockMedia.Configure(Path.GetFullPath(mediaRoot), videoAvailable ? mediaDecoder : null);
            SeamApp.ConfigureStockMedia(DesktopStockMedia.Catalog!, mediaDecoder.DecodeAudioAsync);
            SeamApp.ConfigureServicesAsync(new NativeByteStore(storageDirectory ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenCiv2", "storage")), media: new NativeAudio(),
                video: new WebpVideoPlayer(new NativeAudio(), videoAvailable ? new NativeVideoPlayer(mediaDecoder, new NativeAudio()) : null))
                .GetAwaiter().GetResult();
            SeamApp.ConfigureMapRenderer(RendererPreferences.Load(rendererSettings, renderer, gpuCache));
            bool overrides = native is not null || scenario is not null || installation is not null || artOnly is not null;
            if (assets is not null && fonts is null)
            {
                throw Usage();
            }

            bool optionalFolder = loadedGame && selectedSave is not null
                && (DesktopRuleSelection.IsContinuation(selectedSave) || DesktopRuleSelection.IsClassicSave(selectedSave));
            if (gameMode is not null && showcase is not null || generatedGame && classicContent is null
                || loadedGame && classicContent is null && !optionalFolder || !generatedGame && !loadedGame && classicContent is not null
                || loadedGame != (selectedSave is not null) || seedOption && !generatedGame && !loadedGame
                || gameplayPath is not null && !generatedGame && !loadedGame
                || generatedOptions && !generatedGame || !localGame && replay is not null
                || singlePlayerReplay is not null && !generatedGame && !loadedGame && gameMode != "new"
                || size is not null && showcase is null || coldView is not null &&
                (coldView is not ("full" or "half" or "overview") || showcase != "Mixed" || size is null
                    || observation is null
                    || assets is null))
            {
                throw Usage();
            }

            DesktopStockMedia.ScenarioArt = scenario;
            DesktopStockMedia.InstallationArt = artOnly ?? installation;
            (AssetAtlas Atlas, PinnedFonts Fonts)? savedGraphics = null;
            long admissionStart = 0, admissionEnd = 0;
            if (!localGame && showcase is null && gameMode != "riverbend")
            {
                var graphics = new GraphicsPreferences(storageDirectory ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenCiv2", "storage"));
                graphics.LoadArtwork();
                SeamApp.GraphicsPreferences = graphics;
                if (assets is null && fonts is null && graphics.Load(checkoutContent) is { } remembered)
                {
                    savedGraphics = remembered;
                    if (native is null)
                    { SeamApp.ConfigureGraphics(remembered.Atlas, remembered.Fonts); }
                }
            }
            bool directArt = localGame || showcase is not null || gameMode == "riverbend";
            if (fonts is not null || native is not null || overrides && directArt)
            {
                admissionStart = Stopwatch.GetTimestamp();
                var atlas = assets is null ? savedGraphics?.Atlas : PinnedGraphics.LoadAtlas(new ContentDirectory(assets).OpenRead);
                var fontBytes = fonts is null ? savedGraphics?.Fonts : PinnedGraphics.LoadFonts(new ContentDirectory(fonts).OpenRead);
                var selected = overrides && directArt ? MapArtSelection.Load(
                    native is not null ? new ContentDirectory(native).OpenRead : null,
                    scenario is not null ? new ContentDirectory(scenario).OpenClassicLeaf : null,
                    (artOnly ?? installation) is { } artRoot ? new ContentDirectory(artRoot).OpenClassicLeaf : null) : null;
                if (selected is not null)
                {
                    foreach (string warning in selected.Diagnostics)
                    {
                        System.Console.Error.WriteLine(warning);
                    }
                }

                SeamApp.ConfigureGraphics(atlas, fontBytes, directArt ? selected :
                    native is not null ? MapArtSelection.Load(new ContentDirectory(native).OpenRead) : null);
                admissionEnd = Stopwatch.GetTimestamp();
            }

            if (localGame)
            {
                string preferenceDirectory = storageDirectory ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenCiv2", "storage");
                Directory.CreateDirectory(preferenceDirectory);
                var preferenceStorage = new ClassicStorage(preferenceDirectory);
                var preferenceState = new ProcessContext();
                if (PreferenceFiles.Load(preferenceState, new(1024, true), preferenceStorage) == PreferenceLoadStatus.Input)
                {
                    throw new IOException("Could not read gameplay preferences");
                }
                SeamApp.ConfigureLocalGame(automation, replay, new ClassicPreferenceWriter(preferenceStorage),
                    PreferenceFiles.Capture(preferenceState), preferenceStorage,
                    new(preferenceStorage.Working, new(preferenceStorage, preferenceStorage.Rename,
                        preferenceStorage.ChangeDirectory, () => "Auto")));
            }

            SeamApp.ConfigurePackageWorkspace(new DesktopPackageWorkspace());

            SeamApp.ConfigureMapExport((game, path) => game.ExportMap(path,
                new ClassicStorage(Path.GetDirectoryName(Path.GetFullPath(path))!)));

            SeamApp.ConfigureScenarioExport((game, path) => game.ExportScenario(path,
                new ClassicStorage(Path.GetDirectoryName(Path.GetFullPath(path))!)));

            if (generatedGame)
            {
                generated = generated with { SelectedRules = DesktopRuleSelection.Load(gameplayPath), RuleHooks = ruleHooks, Persistence = scenarioPersistence };
                generated.Validate();
                string dataDirectory = Path.GetFullPath(classicContent!);
                string saveDirectory = Path.GetFullPath(storageDirectory ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenCiv2", "storage"));
                SeamApp.ConfigureSinglePlayer(presentation => singlePlayerReplay is null
                    ? generated.Start(dataDirectory, saveDirectory, presentation)
                    : singlePlayerReplay.Start(generated, dataDirectory, saveDirectory, presentation));
            }

            if (loadedGame && scenarioPersistence is null)
            {
                var selectedRules = DesktopRuleSelection.Load(gameplayPath);
                string dataDirectory = classicContent is null ? "" : Path.GetFullPath(classicContent);
                string path = Path.GetFullPath(selectedSave!);
                string saveDirectory = Path.GetFullPath(storageDirectory ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenCiv2", "storage"));
                SeamApp.ConfigureSinglePlayer(presentation => singlePlayerReplay is null
                    ? LoadedGame.Start(dataDirectory, path, saveDirectory, generated.Seed, presentation, CancellationToken.None, selectedRules: selectedRules, ruleHooks: ruleHooks)
                    : singlePlayerReplay.StartLoaded(dataDirectory, path, saveDirectory, generated.Seed, presentation, selectedRules));
            }

            if (!localGame && showcase is null && gameMode != "riverbend")
            {
                string saveDirectory = Path.GetFullPath(storageDirectory ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenCiv2", "storage"));
                SeamApp.ConfigureSinglePlayerAutomation(singlePlayerAutomation is null && scenarioAutomation is null ? null
                    : (game, panel) => game.ScenarioScriptsEnabled
                        ? scenarioAutomation?.Invoke(game, panel) ?? throw new InvalidOperationException("Scenario interpreter unavailable")
                        : singlePlayerAutomation?.Invoke(game, panel));
                SeamApp.ConfigureHotseatAutomation(hotseatAutomation);
                if (installation is not null && !generatedGame && !loadedGame && singlePlayerReplay is null)
                {
                    var source = new ClassicStorage(installation);
                    const string opening = @"VIDEO\OPENING.AVI";
                    if (source.Exists(source.Working, opening))
                    {
                        SeamApp.Opening = async (frame, token) =>
                        {
                            if (!videoAvailable)
                            { return new(OpenCiv2.Base.MediaResult.Unavailable, "AVI playback requires the bundled decoder."); }
                            using var input = source.OpenReadStream(source.Working, opening, out _)
                                ?? throw new FileNotFoundException("The selected opening movie has moved.");
                            if (input.Length is <= 0 or > NativeVideoDecoder.MaximumEncodedBytes)
                            { throw new InvalidDataException("The opening movie is empty or exceeds 128 MiB."); }
                            byte[] bytes = new byte[(int)input.Length];
                            await input.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
                            token.ThrowIfCancellationRequested();
                            var preferences = new ProcessContext();
                            bool audible = !Directory.Exists(saveDirectory) ||
                                PreferenceFiles.Load(preferences, new(1024, true), new ClassicStorage(saveDirectory)) != PreferenceLoadStatus.Input
                                && preferences.OrdinaryPreferences.GameOptions.Sound;
                            var player = new NativeVideoPlayer(mediaDecoder, audible ? new NativeAudio() : new OpenCiv2.Base.SilentMedia());
                            return await player.PlayAsync(new(opening, "Opening", bytes, 0, null), frame, token).ConfigureAwait(false);
                        };
                    }
                }
                var chatProfiles = new HashSet<string>(StringComparer.Ordinal);
                SeamApp.ConfigureNetwork((address, name, game, remote, now, lan, save) =>
                {
                    if (singlePlayerReplay != null)
                    { throw new ArgumentException("Local replay recording cannot capture TCP/IP sessions. Restart without --record."); }
                    return new DesktopNetworkSession(address, name, game, remote, now, lan, saveDirectory, save, chatProfiles, networkAutomation);
                },
                    (address, now) => new OpenCiv2.Platform.Native.DesktopDiscovery(address, now,
                        captureDirectory: Environment.GetEnvironmentVariable("OPENCIV2_NETWORK_CAPTURE")),
                    DesktopDiscovery.LocalAddresses);
                SeamApp.ConfigureSavePicker(path => new ClassicStorage(Path.GetDirectoryName(path)!).Exists("", path));
                SeamApp.ConfigureNewGames((request, presentation, ask, cancellation) => Task.Run<IDesktopGame?>(() =>
                {
                    if (request.Hotseat)
                    {
                        if (singlePlayerAutomation is not null && hotseatAutomation is null && hotseatPersistence is null)
                        { throw new NotSupportedException("Hotseat requires its per-seat script host."); }
                        if (singlePlayerReplay is not null)
                        { return singlePlayerReplay.StartHotseat(request, saveDirectory, presentation, ask, cancellation, hotseatPersistence); }
                        if (DesktopNativeScenario.UsesBundledContent(request))
                        {
                            return LoadedHotseatGame.Start(request, saveDirectory, presentation, cancellation,
                                DesktopRuleSelection.Load(request.GameplayPath), ruleHooks, ask, hotseatPersistence, DesktopNativeScenario.Bundled());
                        }
                        if (request.NativeScenarioPath is { } hotseatPackage)
                        {
                            var selected = DesktopNativeScenario.Select(hotseatPackage, ask, cancellation, hotseatPersistence?.SupportsScenarioTasks == true);
                            return selected is null ? null : LoadedHotseatGame.Start(request, saveDirectory, presentation, cancellation,
                                DesktopRuleSelection.Load(request.GameplayPath), ruleHooks, ask, hotseatPersistence, selected);
                        }
                        if (request.LoadPath is not null || request.ScenarioPath is not null)
                        {
                            return LoadedHotseatGame.Start(request, saveDirectory, presentation, cancellation,
                            DesktopRuleSelection.Load(request.GameplayPath), ruleHooks, ask, hotseatPersistence);
                        }
                        return GeneratedHotseatGame.Start(request, saveDirectory, presentation, ask, cancellation,
                            DesktopRuleSelection.Load(request.GameplayPath) ?? GameplayContent.Builtin, ruleHooks, hotseatPersistence);
                    }
                    if (singlePlayerReplay is not null)
                    { return singlePlayerReplay.StartSetup(request, saveDirectory, presentation, ask, cancellation, scenarioAutomation is not null, scenarioPersistence); }
                    if (DesktopNativeScenario.UsesBundledContent(request))
                    {
                        return LoadedGame.StartNativeScenario("", saveDirectory, request.Seed, presentation, ask, cancellation,
                            DesktopNativeScenario.Bundled(), DesktopRuleSelection.Load(request.GameplayPath), ruleHooks, scenarioPersistence, customize: request.Customize);
                    }
                    if (request.NativeScenarioPath is { } package)
                    {
                        var selected = DesktopNativeScenario.Select(package, ask, cancellation, scenarioAutomation is not null);
                        return selected is null ? null : LoadedGame.StartNativeScenario(request.Directory, saveDirectory,
                            request.Seed, presentation, ask, cancellation, selected, DesktopRuleSelection.Load(request.GameplayPath), ruleHooks, scenarioPersistence, customize: request.Customize);
                    }
                    if (request.ScenarioPath is { } scenario)
                    {
                        return LoadedGame.StartScenario(Path.GetFullPath(request.Directory), Path.GetFullPath(scenario), saveDirectory,
                            request.Seed, presentation, ask, cancellation, DesktopRuleSelection.Load(request.GameplayPath), ruleHooks, scenarioPersistence);
                    }
                    if (request.LoadPath is { } path)
                    {
                        return LoadedGame.StartSelected(request.Directory, Path.GetFullPath(path), saveDirectory,
                            request.Seed, presentation, ask, cancellation, DesktopRuleSelection.Load(request.GameplayPath), ruleHooks, scenarioPersistence, seedValid: request.SeedValid);
                    }
                    var choices = new GeneratedGameSetup(ask, cancellation);
                    return new GeneratedGameOptions(request.Seed) { SelectedRules = DesktopRuleSelection.Load(request.GameplayPath), RuleHooks = ruleHooks, Persistence = scenarioPersistence }.Start(Path.GetFullPath(request.Directory), saveDirectory,
                        presentation, choices, choices, choices.Parameter,
                        request.MapPath is not null ? NewWorldChoice.Premade : request.Customize ? NewWorldChoice.Customize : NewWorldChoice.Random,
                        choices.Introduce, cancellation, request.MapPath is { } map ? Path.GetFullPath(map) : null, choices.MapChoices);
                }, cancellation), initially: !generatedGame && (!loadedGame || scenarioPersistence is not null),
                    initial: loadedGame && scenarioPersistence is not null
                        ? new(classicContent is null ? "" : Path.GetFullPath(classicContent), generated.Seed, false, Path.GetFullPath(selectedSave!), GameplayPath: gameplayPath) : null);
            }

            if (showcase is not null)
            {
                SeamApp.ConfigureShowcase(
                    showcase,
                    size,
                    coldView is null ? null : (coldView, admissionStart, admissionEnd));
            }

            // Explicit read-only test observation; ordinary launches perform no report-file writes.
            if (observation is not null)
            {
                // Setup and single-player snapshots serialize anonymous diagnostic objects.
                if (!System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported
                    && !localGame && showcase is null && gameMode != "riverbend")
                { throw new ArgumentException("Setup and single-player observation require the managed desktop."); }
                string path = Path.GetFullPath(observation);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                void WriteIdentity() =>
                    File.WriteAllText(
                        path + ".identity.json",
                        ApplicationIdentity.Read(typeof(DesktopHost).Assembly,
                            [typeof(ContentDirectory).Assembly, typeof(NativeAudio).Assembly, .. optionalAssemblies]));
                if (coldView is null)
                {
                    WriteIdentity();
                }

                string? previous = null;
                bool warned = false;
                SeamApp.Observe = value =>
                {
                    if (value == previous)
                    {
                        return;
                    }

                    if (previous is null && coldView is not null)
                    {
                        WriteIdentity();
                    }

                    if (TryPublishObservation(path, value))
                    {
                        previous = value;
                        warned = false;
                    }
                    else if (!warned)
                    {
                        System.Console.Error.WriteLine($"Cannot publish observation {path}. Retrying on the next update.");
                        warned = true;
                    }
                };
            }
            SeamApp.BeginDesktopMapPreparation();
            try
            {
                return AppBuilder.Configure<SeamApp>().UsePlatformDetect().WithInterFont()
                    .StartWithClassicDesktopLifetime(
                        []);
            }
            finally
            {
                SeamApp.ReleasePendingDesktopMapPreparation();
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException
            or UnauthorizedAccessException
            or ContentException or RuleHookException
            or JsonException
            or FormatException or OverflowException)
        {
            System.Console.Error.WriteLine(e.Message);
            return 2;
        }
    }

    internal static bool TryPublishObservation(string path, string value)
    {
        string temporary = path + ".tmp";
        try
        {
            File.WriteAllText(temporary, value);
            File.Move(temporary, path, true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException &&
            File.Exists(path) && File.Exists(temporary))
        {
            // A reader can block either the rename or the next write to the
            // leftover staging file. Keep the last complete snapshot and let
            // the game dispatcher continue. Initial setup errors still surface.
            return false;
        }
    }

    private static ArgumentException Usage() =>
        new(
            "Usage: OpenCiv2.Desktop [--assets ROOT --fonts ROOT] [--media ROOT] [--sounds modern|default|ROOT] [--music modern|ROOT] [--civilopedia modern|default|ROOT] [--map-art ROOT] [--scenario-art ROOT] [--installation-art ROOT|--classic-art ROOT] [--game new|riverbend|alder-valley|generated|loaded] [--load-save PATH] [--gameplay PATH] [--classic-content ROOT --seed N --world-size 0..2 --difficulty 0..5 --opponents 2..6 --barbarians 0..3 --tribe 0..20 --leader NAME --topology flat|cylindrical] [--showcase CASE [--window WIDTHxHEIGHT]] [--observe PATH] [--cold-view full|half|overview] [--map-renderer cpu|gpu] [--map-gpu-cache-mib 128..1024] [--renderer-settings PATH] [--storage-directory PATH]");
}
