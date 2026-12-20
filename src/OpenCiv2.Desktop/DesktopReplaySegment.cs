using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

/// <summary>Native generated-preset and ordinary loaded-game replay capsule. Only declared classic data is captured;
/// replay uses isolated content and memory storage, never recorded filesystem paths.</summary>
internal sealed class DesktopReplaySegment(string scriptSha256, IRuleHookCompiler? ruleHooks = null) : IDisposable
{
    public const int MaximumBytes = 144 * 1024 * 1024 + OpenCiv2.Platform.Native.ClassicCouncilVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicWonderVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicHeraldVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicEndingVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicLaunchVideos.MaximumBytes + 20;
    private const string GeneratedProfile = "desktop-generated/1", LoadedProfile = "desktop-loaded/1", SetupProfile = "desktop-setup/1";
    private const string GeneratedRulesProfile = "desktop-generated/2", LoadedRulesProfile = "desktop-loaded/2", SetupRulesProfile = "desktop-setup/2";
    private const string GeneratedMediaProfile = "desktop-generated/3", LoadedMediaProfile = "desktop-loaded/3", SetupMediaProfile = "desktop-setup/3";
    private const int MaximumInputBytes = 64 * 1024 * 1024 + OpenCiv2.Platform.Native.ClassicCouncilVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicWonderVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicHeraldVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicEndingVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicLaunchVideos.MaximumBytes + 20;
    private static readonly string[] ContentNames = ["RULES.TXT", "LABELS.TXT", "CITY.TXT", "CITYPREF.TXT", "GAME.TXT"];
    private readonly Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal);
    private SinglePlayerReplayDocument? completed;
    private string? failure;
    private string? temporary;
    private bool started, disposed, ownerDisposed;
    private long inputBytes;
    private DesktopNativeReplay? native;
    private DesktopReplayStartup? startup;

    internal SinglePlayerDesktopGame Start(GeneratedGameOptions options, string contentDirectory,
        string saveDirectory, SinglePlayerDesktopPresentation presentation)
    {
        options = options with { RuleHooks = ruleHooks };
        options.Validate();
        var (storage, parameters) = Initialize(contentDirectory, saveDirectory, options.Seed);
        AddRuleSources(options.SelectedRules, parameters);
        parameters.AddRange([
            new("size", new CommandValue.Integer(options.Size)), new("difficulty", new CommandValue.Integer(options.Difficulty)),
            new("opponents", new CommandValue.Integer(options.Opponents)), new("barbarians", new CommandValue.Integer(options.Barbarians)),
            new("tribe", new CommandValue.Integer(options.Tribe)), new("flat", new CommandValue.Boolean(options.Flat))]);
        if (options.Leader is { } leader)
        { parameters.Add(new("leader", new CommandValue.Text(leader))); }
        PrepareStartup(contentDirectory, contentDirectory, null, parameters);
        return Attach(options.Start(startup!.Home, storage.Root, presentation, storage.Ports, startup),
            GeneratedMediaProfile, parameters, storage);
    }

    internal SinglePlayerDesktopGame StartLoaded(string contentDirectory, string selectedPath, string saveDirectory,
        ulong seed, SinglePlayerDesktopPresentation presentation, GameplayBundle? selectedRules = null)
    {
        if (IsNative(selectedPath))
        { throw new NotSupportedException("Use the native scenario recording workflow; ordinary native checkpoints cannot be recorded yet."); }
        // F06's alternative selection tests the whole path for .SCN, even with a .SAV leaf.
        // Scenario alternatives and event/media inputs need a separate complete profile.
        string name = Path.GetFileName(selectedPath);
        LoadName(name);
        if (!DesktopRuleSelection.IsContinuation(selectedPath) && selectedPath.Contains(".SCN", StringComparison.OrdinalIgnoreCase))
        { throw new ArgumentException("Loaded replay does not capture scenario-alternative selection."); }
        var sources = DesktopRuleSelection.SaveSources(contentDirectory, selectedPath);
        var home = new ClassicStorage(sources.Directory);
        var source = new ClassicStorage(Path.GetDirectoryName(Path.GetFullPath(selectedPath))!);
        string relative = Path.GetRelativePath(home.Working, source.Working).Replace(Path.DirectorySeparatorChar, '/');
        string location = ClassicStorage.PathEqual(home.Working, source.Working) ? "home"
            : relative != ".." && !relative.StartsWith("../", StringComparison.Ordinal) && !Path.IsPathRooted(relative)
                ? "home/" + relative : "outside";
        LoadLocation(location);
        bool skipRules = (DesktopBases.SaveExclusions(selectedPath) & ClassicSaveExclusions.Rules) != 0;
        var (storage, parameters) = Initialize(home.Working, saveDirectory, seed, skipRules && sources.Base is not null);
        if (location != "home")
        { SnapshotText(source, "scenario/", skipRules); }
        using (var stream = source.OpenReadStream(source.Working, name, out _)
            ?? throw new IOException("Could not snapshot the selected replay save."))
        { AddInput("save/source", Read(stream, ReplayGameStorage.MaximumFileBytes)); }
        if (DesktopRuleSelection.IsContinuation(selectedPath))
        {
            selectedRules = DesktopRuleSelection.SelectContinuation(inputs["save/source"], selectedRules);
        }

        AddRuleSources(selectedRules, parameters);
        parameters.Add(new("load-name", new CommandValue.Text(name)));
        parameters.Add(new("load-location", new CommandValue.Text(location)));
        PrepareStartup(home.Working, source.Working, name, parameters, sources.Base);
        return Attach(LoadedGame.Start(startup!.Home, startup.SelectedPath!, storage.Root, seed, presentation,
            CancellationToken.None, storage.Ports, ordinaryReplay: true, selectedRules: selectedRules, ruleHooks: ruleHooks, replayStartup: startup),
            LoadedMediaProfile, parameters, storage);
    }

    internal SinglePlayerDesktopGame? StartSetup(NewGameRequest request, string saveDirectory,
        SinglePlayerDesktopPresentation presentation, Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation,
        bool scriptsAvailable = false, IDesktopScenarioPersistence? persistence = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (DesktopNativeScenario.UsesBundledContent(request) || request.NativeScenarioPath is not null || request.LoadPath is { } selectedLoad && IsNative(selectedLoad))
        {
            native = new(EngineIdentity(DesktopNativeReplay.Profile), scriptSha256);
            var rules = DesktopRuleSelection.Load(request.GameplayPath);
            if (DesktopNativeScenario.UsesBundledContent(request))
            {
                return LoadedGame.StartNativeScenario("", saveDirectory, request.Seed, presentation, ask, cancellation,
                    DesktopNativeScenario.Bundled(), rules, ruleHooks, persistence, native, request.Customize);
            }
            if (request.NativeScenarioPath is { } package)
            {
                var scenario = DesktopNativeScenario.Select(package, ask, cancellation, scriptsAvailable);
                return scenario is null ? null : LoadedGame.StartNativeScenario(request.Directory, saveDirectory,
                    request.Seed, presentation, ask, cancellation, scenario, rules, ruleHooks, persistence, native, request.Customize);
            }
            return LoadedGame.StartSelected(request.Directory, Path.GetFullPath(request.LoadPath!), saveDirectory,
                request.Seed, presentation, ask, cancellation, rules, ruleHooks, persistence, native, request.SeedValid);
        }
        if (request.ScenarioPath is not null)
        { throw new NotSupportedException("Recording scenario setup is not available yet."); }
        if (started)
        {
            if (!ownerDisposed)
            { throw new InvalidOperationException("This recording already owns a game."); }
            ResetAttempt();
        }
        SinglePlayerDesktopGame? owner = null;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var selectedRules = DesktopRuleSelection.Load(request.GameplayPath);
            if (request.LoadPath is { } load)
            {
                owner = StartLoaded(request.Directory, Path.GetFullPath(load), saveDirectory, request.Seed, presentation, selectedRules);
                return owner;
            }
            var (storage, parameters) = Initialize(Path.GetFullPath(request.Directory), saveDirectory, request.Seed);
            AddRuleSources(selectedRules, parameters);
            string kind = request.MapPath is not null ? "premade" : request.Customize ? "custom" : "random";
            parameters.Add(new("setup-kind", new CommandValue.Text(kind)));
            PrepareStartup(request.Directory, request.Directory, null, parameters);
            temporary = Directory.CreateTempSubdirectory("oc2-replay-map-").FullName;
            string? mapPath = null;
            if (request.MapPath is { } map)
            {
                string selected = Path.GetFullPath(map);
                var source = new ClassicStorage(Path.GetDirectoryName(selected)!);
                using var stream = source.OpenReadStream(source.Working, Path.GetFileName(selected), out _)
                    ?? throw new IOException("Could not snapshot the selected replay map.");
                AddInput("map/source", Read(stream, ReplayGameStorage.MaximumFileBytes));
                mapPath = Path.Combine(temporary, "selected.MP");
                File.WriteAllBytes(mapPath, inputs["map/source"]);
            }
            var transcript = new DesktopSetupReplay();
            var choices = new GeneratedGameSetup(prompt => transcript.Record(prompt, ask), cancellation, transcript.RecordSeed);
            owner = new GeneratedGameOptions(request.Seed) { SelectedRules = selectedRules, RuleHooks = ruleHooks }.Start(startup!.Home, storage.Root, presentation,
                choices, choices, choices.Parameter, SetupChoice(kind), choices.Introduce, cancellation,
                mapPath, choices.MapChoices, storage.Ports, startup);
            if (owner is null)
            { return null; }
            // Setup may already have committed ordinary preference/world effects. An exhausted
            // recording must not discard that successful game or fabricate a partial transcript.
            try
            { AddInput("setup/choices", transcript.Encode()); }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                failure = error.Message;
                owner.Disposing += () => ownerDisposed = true;
                return owner;
            }
            return Attach(owner, SetupMediaProfile, parameters, storage);
        }
        catch
        {
            owner?.Dispose();
            owner = null;
            throw;
        }
        finally
        {
            if (owner is null)
            { ResetAttempt(); }
        }
    }

    private static NewWorldChoice SetupChoice(string kind) => kind switch
    {
        "random" => NewWorldChoice.Random,
        "custom" => NewWorldChoice.Customize,
        "premade" => NewWorldChoice.Premade,
        _ => throw new InvalidDataException("Unknown replay setup kind.")
    };

    private void ResetAttempt()
    {
        if (temporary is not null)
        { Directory.Delete(temporary, recursive: true); temporary = null; }
        inputs.Clear();
        inputBytes = 0;
        completed = null;
        failure = null;
        started = ownerDisposed = false;
        startup = null;
    }

    private void PrepareStartup(string home, string source, string? name, List<NamedValue> parameters, ContentArchive? modern = null)
    {
        startup = new(new ClassicStorage(home).Working, new ClassicStorage(source).Working, name, inputs)
        { ModernBase = modern };
        parameters.Add(new("startup-home", new CommandValue.Text(startup.Home)));
        parameters.Add(new("startup-source", new CommandValue.Text(startup.Source)));
        parameters.Add(new("captured-rules", new CommandValue.Boolean(inputs.ContainsKey("gameplay/manifest"))));
    }

    private (ReplayGameStorage Storage, List<NamedValue> Parameters) Initialize(string contentDirectory, string saveDirectory, ulong seed, bool skipRules = false)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (started)
        { throw new InvalidOperationException("This recording already owns a game."); }
        started = true;
        SnapshotText(new ClassicStorage(contentDirectory), "content/", skipRules);
        Directory.CreateDirectory(saveDirectory);
        var native = new ClassicStorage(saveDirectory);
        var initialStorage = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var parameters = new List<NamedValue>
        {
            new("seed", new CommandValue.Text(seed.ToString(CultureInfo.InvariantCulture))),
            new("storage-root", new CommandValue.Text(native.Working))
        };
        foreach (string path in Directory.EnumerateFiles(native.Working).Where(path => ReplayGameStorage.Selected(Path.GetFileName(path)))
            .Take(ReplayGameStorage.MaximumFiles + 1).Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileName(path);
            ReplayGameStorage.Leaf(name);
            using var stream = native.OpenReadStream(native.Working, name, out _)
                ?? throw new IOException("Could not snapshot replay storage input.");
            byte[] bytes = Read(stream, ReplayGameStorage.MaximumFileBytes);
            string id = "storage/" + initialStorage.Count.ToString("D4", CultureInfo.InvariantCulture);
            AddInput(id, bytes);
            initialStorage.Add(name, bytes);
            parameters.Add(new("storage-name/" + id[8..], new CommandValue.Text(name)));
        }
        return (new ReplayGameStorage(native.Working, initialStorage, native), parameters);
    }

    private static string RuleSourceKey(string path) => ContentIdentity.Sha256(new UTF8Encoding(false, true).GetBytes(path));

    private void AddRuleSources(GameplayBundle? bundle, List<NamedValue> parameters)
    {
        if (bundle is null)
        {
            return;
        }

        var archive = bundle.Archive ?? throw new InvalidDataException("Selected rules have no captured sources");
        AddInput("gameplay/manifest", archive.Manifest.ToArray());
        foreach (var resource in archive.Resources)
        {
            string key = RuleSourceKey(resource.Path);
            AddInput("gameplay/" + key, resource.Bytes.ToArray());
            parameters.Add(new("gameplay-source/" + key, new CommandValue.Text(resource.Identity)));
        }
    }

    private void SnapshotText(ClassicStorage content, string prefix, bool skipRules)
    {
        foreach (string name in ContentNames)
        {
            if (skipRules && name == "RULES.TXT")
            { continue; }
            using var stream = content.OpenReadStream(content.Working, name, out _);
            if (stream is not null)
            { AddInput(prefix + name, Read(stream, 4 * 1024 * 1024)); }
        }
    }

    private void AddInput(string name, byte[] bytes)
    {
        inputBytes += bytes.Length;
        if (inputBytes > MaximumInputBytes || inputs.Count == ReplayGameStorage.MaximumFiles)
        { throw new ArgumentException("Replay initialization exceeds its file or byte budget."); }
        inputs.Add(name, bytes);
    }

    private SinglePlayerDesktopGame Attach(SinglePlayerDesktopGame owner, string profile, List<NamedValue> parameters, ReplayGameStorage storage)
    {
        try
        {
            var initialization = new SinglePlayerReplayInitialization(profile, EngineIdentity(profile), new(inputs.Select(p =>
                new ReplayFileIdentity(p.Key, p.Value.Length, ContentIdentity.Sha256(p.Value)))), new(parameters));
            var recorder = owner.BeginReplayRecording(SinglePlayerReplayCodec.InitializationSha256(initialization), scriptSha256);
            owner.Disposing += () =>
            {
                ownerDisposed = true;
                try
                {
                    if (!storage.Valid)
                    { throw new InvalidOperationException("Storage changed, failed or exceeded replay limits during recording."); }
                    var tape = recorder.Capture();
                    if (startup is not null)
                    {
                        AddInput("media/ordinary", startup.CaptureMedia(tape));
                        initialization = initialization with { Files = new(inputs.Select(p => new ReplayFileIdentity(p.Key, p.Value.Length, ContentIdentity.Sha256(p.Value)))) };
                        tape = tape with { InitializationSha256 = SinglePlayerReplayCodec.InitializationSha256(initialization) };
                    }
                    completed = new(initialization, tape);
                }
                catch (Exception error) when (error is not OutOfMemoryException) { failure = error.Message; }
            };
            return owner;
        }
        catch { owner.Dispose(); throw; }
    }

    /// <summary>Call after the desktop owner has been disposed. A busy/failed capture is an
    /// explicit export failure; no accepted inputs are silently dropped.</summary>
    public byte[] Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (native is not null)
        { return native.Capture(); }
        if (completed is null)
        {
            throw new InvalidOperationException("Replay recording was not completed: " + (failure ?? "no settled owner capture"));
        }

        return Encode(completed, inputs);
    }

    public static byte[] Replay(ReadOnlySpan<byte> bytes, IRuleHookCompiler? ruleHooks = null,
        Action<ClassicAssetArchive>? graphicsCompleted = null)
    {
        if (DesktopNativeReplayCodec.Recognizes(bytes))
        { return DesktopNativeReplay.Replay(bytes, EngineIdentity(DesktopNativeReplay.Profile), ruleHooks, graphicsCompleted); }
        var (document, inputs) = Decode(bytes);
        string declaredProfile = document.Initialization.Profile;
        if (declaredProfile is not (GeneratedProfile or LoadedProfile or SetupProfile or GeneratedRulesProfile or LoadedRulesProfile or SetupRulesProfile
                or GeneratedMediaProfile or LoadedMediaProfile or SetupMediaProfile)
            || document.Initialization.EngineSha256 != EngineIdentity(declaredProfile))
        {
            throw new InvalidDataException("Replay profile or engine identity does not match this desktop build.");
        }
        bool hasMedia = declaredProfile is GeneratedMediaProfile or LoadedMediaProfile or SetupMediaProfile;
        if (!hasMedia && document.Tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.UnitAssetImport or SinglePlayerReplayInput.RuleAssetImport))
        { throw new InvalidDataException("Asset replay requires captured desktop resources"); }
        string profile = declaredProfile switch
        {
            GeneratedRulesProfile or GeneratedMediaProfile => GeneratedProfile,
            LoadedRulesProfile or LoadedMediaProfile => LoadedProfile,
            SetupRulesProfile or SetupMediaProfile => SetupProfile,
            _ => declaredProfile
        };

        var parameters = document.Initialization.Parameters.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
        CommandValue Take(string name) => parameters.Remove(name, out var value) ? value : throw new InvalidDataException("Missing replay parameter: " + name);
        string Text(string name) => Take(name) is CommandValue.Text text ? text.Value : throw new InvalidDataException("Invalid replay text parameter.");
        int Number(string name) => Take(name) is CommandValue.Integer number ? number.Value : throw new InvalidDataException("Invalid replay integer parameter.");
        bool hasRules = hasMedia
            ? Take("captured-rules") is CommandValue.Boolean captured ? captured.Value : throw new InvalidDataException("Invalid captured rules selection")
            : declaredProfile is GeneratedRulesProfile or LoadedRulesProfile or SetupRulesProfile;
        string? mediaHome = hasMedia ? Text("startup-home") : null, mediaSource = hasMedia ? Text("startup-source") : null;
        DesktopOrdinaryMedia? media = hasMedia
            ? DesktopOrdinaryMediaCodec.Decode(inputs.TryGetValue("media/ordinary", out var capturedMedia) ? capturedMedia : throw new InvalidDataException("Missing replay media")) : null;
        GameplayBundle? selectedRules = null;
        var ruleSources = new HashSet<string>(StringComparer.Ordinal);
        if (hasRules)
        {
            if (!inputs.TryGetValue("gameplay/manifest", out var manifest))
            {
                throw new InvalidDataException("Missing captured gameplay manifest");
            }

            ruleSources.Add("gameplay/manifest");
            selectedRules = GameplayContent.Load(manifest, path =>
            {
                string key = RuleSourceKey(path), resource = "gameplay/" + key;
                if (!inputs.TryGetValue(resource, out var data))
                {
                    throw new InvalidDataException("Missing captured gameplay source");
                }

                ruleSources.Add(resource);
                return new(Text("gameplay-source/" + key), new(data));
            });
        }
        string seedText = Text("seed");
        if (!ulong.TryParse(seedText, NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed)
            || seed.ToString(CultureInfo.InvariantCulture) != seedText)
        {
            throw new InvalidDataException("Invalid replay seed.");
        }

        string root = Text("storage-root");
        if (!Path.IsPathFullyQualified(root))
        { throw new InvalidDataException("Replay storage identity must be absolute."); }
        GeneratedGameOptions? options = null;
        string? location = null, loadedName = null, setupKind = null;
        DesktopSetupReplay? setup = null;
        if (profile == GeneratedProfile)
        {
            int size = Number("size"), difficulty = Number("difficulty"), opponents = Number("opponents"), barbarians = Number("barbarians"), tribe = Number("tribe");
            bool flat = Take("flat") is CommandValue.Boolean value ? value.Value : throw new InvalidDataException("Invalid replay topology.");
            string? leader = parameters.ContainsKey("leader") ? Text("leader") : null;
            options = new(seed, size, difficulty, opponents, barbarians, tribe, flat, leader) { SelectedRules = selectedRules, RuleHooks = ruleHooks };
            options.Validate();
        }
        else if (profile == SetupProfile)
        {
            setupKind = Text("setup-kind");
            _ = SetupChoice(setupKind);
            if (!inputs.TryGetValue("setup/choices", out var transcript) || setupKind == "premade" && !inputs.ContainsKey("map/source"))
            { throw new InvalidDataException("Missing setup replay inputs."); }
            setup = DesktopSetupReplay.Decode(transcript);
        }
        else
        {
            location = Text("load-location");
            loadedName = Text("load-name");
            if (!hasRules && DesktopRuleSelection.IsContinuation(loadedName))
            {
                throw new InvalidDataException("Rule continuation replay requires the explicit rules profile");
            }

            LoadLocation(location);
            LoadName(loadedName);
            if (!inputs.ContainsKey("save/source"))
            { throw new InvalidDataException("Missing selected replay save."); }
        }
        var initial = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (resource, data) in inputs)
        {
            if (resource.StartsWith("storage/", StringComparison.Ordinal))
            {
                string index = resource[8..];
                if (index.Length != 4 || index.Any(c => c is < '0' or > '9'))
                {
                    throw new InvalidDataException("Invalid replay storage identity.");
                }

                string leaf = Text("storage-name/" + index);
                ReplayGameStorage.Leaf(leaf);
                if (!initial.TryAdd(leaf, data))
                {
                    throw new InvalidDataException("Duplicate replay storage leaf.");
                }
            }
            else if (!(hasMedia && resource == "media/ordinary") && !ruleSources.Contains(resource) && !ContentNames.Any(leaf => resource == "content/" + leaf)
                && !(profile == LoadedProfile && (resource == "save/source" || location != "home" && ContentNames.Any(leaf => resource == "scenario/" + leaf)))
                && !(profile == SetupProfile && (resource == "setup/choices" || setupKind == "premade" && resource == "map/source")))
            {
                throw new InvalidDataException("Unknown replay input resource.");
            }
        }
        if (parameters.Count != 0)
        {
            throw new InvalidDataException("Unknown replay initialization parameters.");
        }

        var storage = new ReplayGameStorage(root, initial);
        var startup = hasMedia ? new DesktopReplayStartup(mediaHome!, mediaSource!, profile == LoadedProfile ? loadedName : null, inputs, media) : null;
        if (startup is not null)
        {
            string relative = Path.GetRelativePath(startup.Home, startup.Source).Replace(Path.DirectorySeparatorChar, '/');
            string capturedLocation = ClassicStorage.PathEqual(startup.Home, startup.Source) ? "home"
                : relative != ".." && !relative.StartsWith("../", StringComparison.Ordinal) && !Path.IsPathRooted(relative) ? "home/" + relative : "outside";
            if (capturedLocation != (profile == LoadedProfile ? location : "home"))
            { throw new InvalidDataException("Replay startup directories do not match the captured load location"); }
        }
        var materialized = profile == LoadedProfile ? MaterializeLoaded(inputs, location!, loadedName!) : default;
        string temporary = profile == LoadedProfile ? materialized.Root : MaterializeContent(inputs);
        try
        {
            SinglePlayerDesktopGame Setup()
            {
                string? map = null;
                if (setupKind == "premade")
                {
                    map = Path.Combine(temporary, "selected.MP");
                    File.WriteAllBytes(map, inputs["map/source"]);
                }
                var transcript = setup ?? throw new InvalidDataException("Missing setup replay transcript.");
                var choices = new GeneratedGameSetup(transcript.Reply, CancellationToken.None, transcript.Seed);
                return new GeneratedGameOptions(seed) { SelectedRules = selectedRules, RuleHooks = ruleHooks }.Start(temporary, root, new(), choices, choices, choices.Parameter,
                    SetupChoice(setupKind!), choices.Introduce, mapPath: map, mapChoices: choices.MapChoices, suppliedStorage: storage.Ports, replayStartup: startup)
                    ?? throw new InvalidDataException("Replay setup was cancelled.");
            }
            using var owner = profile == GeneratedProfile ? options!.Start(temporary, root, new(), storage.Ports, startup)
                : profile == SetupProfile ? Setup()
                : LoadedGame.Start(materialized.Home, startup?.SelectedPath ?? materialized.Selected, root, seed, new(), CancellationToken.None,
                    storage.Ports, ordinaryReplay: true, selectedRules: selectedRules, ruleHooks: ruleHooks, replayStartup: startup);
            setup?.Complete();
            SinglePlayerReplay.Run(document.Tape, owner.Game, SinglePlayerReplayCodec.InitializationSha256(document.Initialization),
                new DesktopReplaySaves(document.Tape, storage).Next, owner.ReplayViewHost, startup is null ? null : startup.PublishSound,
                startup is null ? null : startup.PublishGraphics, startup is null ? null : startup.PublishGraphics);
            startup?.CompleteReplay(document.Tape);
            var export = new ReplayGameStorage(root, new Dictionary<string, byte[]>());
            bool continuation = DesktopRuleSelection.IsContinuation(owner.SavePath);
            string output = continuation ? "Replay.oc2save" : "Replay.SAV";
            if (!storage.Valid || (continuation ? owner.Game.SaveContinuation(output, export) : owner.Game.SaveClassic(output, export)) != CoreSaveStatus.Success || !export.Valid)
            {
                throw new InvalidDataException("Replay output could not be produced within its storage bounds.");
            }

            graphicsCompleted?.Invoke(owner.Graphics ?? ClassicAssetArchive.Empty);
            return export.Get(output);
        }
        finally { Directory.Delete(temporary, recursive: true); }
    }

    private static void LoadName(string name)
    {
        if (name.Length is < 1 or > 255 || name.IndexOfAny(['/', '\\', ':', '\0']) >= 0
            || !(ClassicStorage.PathEqual(Path.GetExtension(name), ".SAV") || DesktopRuleSelection.IsContinuation(name))
            || !DesktopRuleSelection.IsContinuation(name) && name.Contains(".SCN", StringComparison.OrdinalIgnoreCase))
        { throw new InvalidDataException("Loaded replay requires an ordinary .SAV or .oc2save filename."); }
    }

    private static void LoadLocation(string location)
    {
        if (location is "home" or "outside")
        { return; }
        if (!location.StartsWith("home/", StringComparison.Ordinal) || location.Length > 1024 || location.IndexOfAny(['\\', ':', '\0']) >= 0
            || location.Split('/').Any(part => part is "" or "." or "..") || location.Split('/').Length > 32
            || location.Contains(".SCN", StringComparison.OrdinalIgnoreCase))
        { throw new InvalidDataException("Invalid loaded replay resource location."); }
    }

    private static (string Root, string Home, string Selected) MaterializeLoaded(IReadOnlyDictionary<string, byte[]> inputs, string location, string name)
    {
        string temporary = Directory.CreateTempSubdirectory("oc2-replay-content-").FullName;
        try
        {
            string home = Path.Combine(temporary, "home");
            string scenario = location == "home" ? home : Path.Combine(temporary, location.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(home);
            Directory.CreateDirectory(scenario);
            foreach (string leaf in ContentNames)
            {
                if (inputs.TryGetValue("content/" + leaf, out var main))
                { File.WriteAllBytes(Path.Combine(home, leaf), main); }
                if (inputs.TryGetValue("scenario/" + leaf, out var selected))
                { File.WriteAllBytes(Path.Combine(scenario, leaf), selected); }
            }
            string path = Path.Combine(scenario, name);
            File.WriteAllBytes(path, inputs["save/source"]);
            return (temporary, home, path);
        }
        catch { Directory.Delete(temporary, recursive: true); throw; }
    }

    private static string MaterializeContent(IReadOnlyDictionary<string, byte[]> inputs)
    {
        string temporary = Directory.CreateTempSubdirectory("oc2-replay-content-").FullName;
        try
        {
            foreach (string name in ContentNames)
            {
                if (inputs.TryGetValue("content/" + name, out var bytes))
                {
                    File.WriteAllBytes(Path.Combine(temporary, name), bytes);
                }
            }

            return temporary;
        }
        catch { Directory.Delete(temporary, recursive: true); throw; }
    }

    private static byte[] Read(Stream input, int limit)
    {
        if (input.Length > limit)
        {
            throw new InvalidDataException("Replay input exceeds its byte limit.");
        }

        var bytes = new byte[checked((int)input.Length)];
        input.ReadExactly(bytes);
        if (input.ReadByte() != -1)
        {
            throw new IOException("Replay input changed while reading.");
        }

        return bytes;
    }

    private static byte[] Encode(SinglePlayerReplayDocument document, IReadOnlyDictionary<string, byte[]> inputs)
    {
        byte[] encoded = SinglePlayerReplayCodec.Encode(document);
        long length = 12L + encoded.Length + document.Initialization.Files.Sum(file => file.Length) + 32;
        if (length > MaximumBytes)
        {
            throw new InvalidDataException("Replay capsule exceeds its byte limit.");
        }

        var output = new ByteWriter();
        output.Append("OC2CAPS1"u8);
        output.I32(encoded.Length);
        output.Append(encoded);
        foreach (var file in document.Initialization.Files.OrderBy(file => file.Name, StringComparer.Ordinal))
        {
            output.Append(inputs[file.Name]);
        }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    private static (SinglePlayerReplayDocument Document, Dictionary<string, byte[]> Inputs) Decode(ReadOnlySpan<byte> bytes)
    {
        try
        { return DecodeCore(bytes); }
        catch (DecodeException error) { throw new InvalidDataException("Truncated replay capsule.", error); }
    }

    private static (SinglePlayerReplayDocument Document, Dictionary<string, byte[]> Inputs) DecodeCore(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 44 or > MaximumBytes)
        {
            throw new InvalidDataException("Replay capsule length is invalid.");
        }

        var payload = bytes[..^32];
        if (!SHA256.HashData(payload).AsSpan().SequenceEqual(bytes[^32..]))
        {
            throw new InvalidDataException("Replay capsule integrity failure.");
        }

        var reader = new ByteReader(payload);
        if (!reader.Take(8).SequenceEqual("OC2CAPS1"u8))
        {
            throw new InvalidDataException("Unsupported replay capsule format.");
        }

        int length = reader.I32();
        if (length is < 0 or > SinglePlayerReplayCodec.MaximumBytes)
        {
            throw new InvalidDataException("Replay document exceeds its byte limit.");
        }

        var document = SinglePlayerReplayCodec.Decode(reader.Take(length));
        if (document.Initialization.Files.Count > ReplayGameStorage.MaximumFiles)
        {
            throw new InvalidDataException("Replay capsule file count is invalid.");
        }

        long total = 0;
        foreach (var resource in document.Initialization.Files)
        {
            int limit = resource.Name == "media/ordinary" ? DesktopOrdinaryMediaCodec.MaximumBytes : resource.Name == "setup/choices" ? DesktopSetupReplay.MaximumBytes : (resource.Name.StartsWith("content/", StringComparison.Ordinal) || resource.Name.StartsWith("scenario/", StringComparison.Ordinal)) ? 4 * 1024 * 1024 : ReplayGameStorage.MaximumFileBytes;
            if (resource.Length < 0 || resource.Length > limit)
            {
                throw new InvalidDataException("Replay resource exceeds its byte limit.");
            }

            total += resource.Length;
            if (total > MaximumInputBytes)
            {
                throw new InvalidDataException("Replay input resource budget exceeded.");
            }
        }
        if (total != reader.Remaining.Length)
        {
            throw new InvalidDataException("Replay resource payload length does not match its manifest.");
        }

        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        // The document codec has already verified canonical ordinal resource order.
        foreach (var resource in document.Initialization.Files)
        {
            var data = reader.Take((int)resource.Length);
            if (ContentIdentity.Sha256(data) != resource.Sha256)
            {
                throw new InvalidDataException("Replay input resource integrity failure.");
            }

            files.Add(resource.Name, data.ToArray());
        }
        return (document, files);
    }

    internal static string EngineIdentity(string profile)
    {
        Assembly[] assemblies = [typeof(Arithmetic).Assembly, typeof(OpenCiv2.IO.CoreFile).Assembly,
            typeof(CommandRequest).Assembly, typeof(Geometry).Assembly, typeof(StoredSave).Assembly,
            typeof(OpenCiv2.Query.StoredSnapshot).Assembly, typeof(OpenCiv2.Network.Messages).Assembly,
            typeof(SessionRuntime).Assembly, typeof(OpenCiv2.ViewModels.SessionPanel).Assembly,
            typeof(OpenCiv2.Console.CommandText).Assembly, typeof(SeamApp).Assembly,
            typeof(ClassicStorage).Assembly, typeof(OpenCiv2.Platform.Native.NativeAudio).Assembly, typeof(DesktopHost).Assembly];
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Add(string text)
        { digest.AppendData(Encoding.UTF8.GetBytes(text)); digest.AppendData([0]); }
        Add(profile);
        Add(RuntimeInformation.FrameworkDescription);
        Add(RuntimeInformation.RuntimeIdentifier);
        Add(CultureInfo.CurrentCulture.Name);
        Add(CultureInfo.CurrentUICulture.Name);
        foreach (var assembly in assemblies.OrderBy(a => a.GetName().Name, StringComparer.Ordinal))
        {
            var identity = BuildIdentity.Read(assembly);
            Add(identity.Assembly);
            Add(assembly.ManifestModule.ModuleVersionId.ToString("N"));
            Add(identity.Sdk);
            Add(identity.Runtime);
            Add(identity.Target);
            Add(identity.Configuration);
            foreach (var source in identity.Sources.OrderBy(p => p.Key, StringComparer.Ordinal))
            { Add(source.Key); Add(source.Value); }
        }
        return Convert.ToHexStringLower(digest.GetHashAndReset());
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        native?.Dispose();
        inputs.Clear();
        completed = null;
        if (temporary is not null)
        {
            Directory.Delete(temporary, recursive: true);
        }
    }

    private static bool IsNative(string path)
    {
        if (!DesktopRuleSelection.IsContinuation(path))
        { return false; }
        using var file = File.OpenRead(path);
        Span<byte> magic = stackalloc byte[8];
        return file.Read(magic) == 8 && (ScenarioContinuationCodec.Recognizes(magic) || magic.SequenceEqual("OC2DSK01"u8) || magic.SequenceEqual("OC2DSK02"u8)
            || DesktopScenarioResourcesCodec.Recognizes(magic) || DesktopNativeContentSaveCodec.Recognizes(magic) || magic.SequenceEqual("OC2DSP01"u8));
    }
}
