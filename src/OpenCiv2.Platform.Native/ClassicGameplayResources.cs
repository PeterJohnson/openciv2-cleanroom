using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Platform.Native;

[Flags]
public enum ClassicSaveExclusions
{
    None = 0,
    Artwork = 1,
    Sound = 2,
    Articles = 4,
    Rules = 8
}

public sealed record ClassicGameplayTextContext(string Working, string Search, string Home,
    string Extension, string MissionFilename)
{
    /// <summary>Stock data layered under a classic save. Never grants scenario or script authority.</summary>
    public ContentArchive? ModernBase { get; init; }
    public ClassicSaveExclusions Exclusions { get; init; }
    public bool UsesLocal(ClassicSaveExclusions category) => (Exclusions & category) == 0;
    public TextDirectories Directories() => new(Working, Search, Home, Extension);
}
public sealed record ClassicGameplayWave(string Path, OwnedList<byte>? Bytes)
{
    // Acquisition detail only. Existing envelopes retain a silent empty override for failed reads.
    public string? ReadFailure { get; init; }
}
public sealed record ClassicGameplayWaveReplacement(ClassicGameplayResources Resources, OwnedList<string> Paths);

/// <summary>Complete external inputs for the classic local gameplay content adapter:
/// city names/preferences, future mission/revolt/ransom, Civilopedia, production advice and council text, and declared S02 waves.
/// This is a continuation resource set, not a record of lookups already executed.</summary>
public sealed class ClassicGameplayResources
{
    public string Working { get; }
    public ClassicGameplayTextContext Context { get; }
    public string ScenarioDirectory { get; }
    public string MediaHome { get; }
    public ClassicTextSnapshot Text { get; }
    public OwnedList<ClassicGameplayWave> Waves { get; }
    public ClassicBases? Bases { get; }
    public ClassicArtwork? Artwork { get; }
    public ClassicAssetArchive Graphics { get; }
    public ClassicEncyclopediaResources Encyclopedia { get; }
    public ClassicCouncilResources Council { get; }
    public ClassicCreditsResources Credits { get; }
    public ClassicMenuResources Menus { get; }
    public ClassicCouncilVideos CouncilVideos { get; }
    public ClassicWonderVideos WonderVideos { get; }
    public ClassicHeraldVideos HeraldVideos { get; }
    public ClassicEndingVideos EndingVideos { get; }
    public ClassicLaunchVideos LaunchVideos { get; }
    private readonly Dictionary<string, OwnedList<byte>?> waves;

    public ClassicGameplayResources(string working, ClassicGameplayTextContext context,
        string scenarioDirectory, string mediaHome, ClassicTextSnapshot text, OwnedList<ClassicGameplayWave> waves,
        ClassicAssetArchive? graphics = null, ClassicCouncilVideos? councilVideos = null, ClassicWonderVideos? wonderVideos = null, ClassicHeraldVideos? heraldVideos = null, ClassicEndingVideos? endingVideos = null, ClassicLaunchVideos? launchVideos = null, ClassicArtwork? artwork = null, ClassicBases? bases = null)
    {
        Bases = bases;
        Artwork = artwork;
        Working = working;
        Context = context;
        ScenarioDirectory = scenarioDirectory;
        MediaHome = mediaHome;
        Text = text;
        Waves = waves;
        Graphics = graphics ?? ClassicAssetArchive.Empty;
        CouncilVideos = councilVideos ?? ClassicCouncilVideos.Empty;
        WonderVideos = wonderVideos ?? ClassicWonderVideos.Empty;
        HeraldVideos = heraldVideos ?? ClassicHeraldVideos.Empty;
        EndingVideos = endingVideos ?? ClassicEndingVideos.Empty;
        LaunchVideos = launchVideos ?? ClassicLaunchVideos.Empty;
        ClassicGameplayResourcesCodec.Validate(this);
        this.waves = waves.ToDictionary(w => w.Path, w => w.Bytes, StringComparer.Ordinal);
        // All text alternatives are required, including home sections never yet read
        // and missing scenario files. This checks coverage without parsing content.
        VisitText(Context, Open);
        // Older envelopes remain loadable; uncaptured P08/P09 input is distinct from absence.
        Encyclopedia = new(this);
        Council = new(this);
        Credits = new(this);
        Menus = new(this);
    }

    public OpenedText Open(string directory, string name) => Text.Open(Working, directory, name);
    public ClassicGameplayResources WithArtwork(ClassicArtwork artwork) =>
        new(Working, Context, ScenarioDirectory, MediaHome, Text, Waves, Graphics, CouncilVideos, WonderVideos, HeraldVideos, EndingVideos, LaunchVideos, artwork, Bases);
    public ClassicGameplayResources WithBases(ClassicBases bases, ClassicSaveExclusions? exclusions = null) =>
        new(Working, exclusions is null ? Context : Context with { Exclusions = exclusions.Value }, ScenarioDirectory, MediaHome, Text, Waves, Graphics, CouncilVideos, WonderVideos, HeraldVideos, EndingVideos, LaunchVideos, Artwork, bases);

    public ClassicGameplayResources WithGraphics(ClassicAssetArchive graphics)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        return new(Working, Context, ScenarioDirectory, MediaHome, Text, Waves, graphics, CouncilVideos, WonderVideos, HeraldVideos, EndingVideos, LaunchVideos, Artwork, Bases);
    }
    public bool WaveExists(string path) => ReadWave(path) is not null;
    public OwnedList<byte>? ReadWave(string path) => waves.TryGetValue(path, out var bytes) ? bytes
        : throw new InvalidDataException("Continuation requested an undeclared classic wave");
    public void ValidateEvents(EventCollection events)
    {
        foreach (string path in WavePaths(events, ScenarioDirectory, MediaHome))
        { _ = ReadWave(path); }
    }

    /// <summary>Capture before composing gameplay. Native resolution selects actual bytes;
    /// restored lookup identities never authorize filesystem access. No wave is decoded or played.</summary>
    public static ClassicGameplayResources Capture(ClassicStorage storage, TextDirectories directories,
        string missionFilename, EventCollection events, string scenarioDirectory, string mediaHome, bool tolerateWaveFailures = false, ContentArchive? modernBase = null,
        ClassicSaveExclusions exclusions = ClassicSaveExclusions.None)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(directories);
        var context = new ClassicGameplayTextContext(directories.Working, directories.Search,
            directories.Home, directories.Extension, missionFilename)
        { ModernBase = modernBase, Exclusions = exclusions };
        var capture = new ClassicTextCapture(storage);
        VisitText(context, capture.Open);
        VisitEncyclopediaText(context, scenarioDirectory, context.UsesLocal(ClassicSaveExclusions.Articles) ? capture.Open : capture.Omit);
        VisitCouncilText(context, capture.Open);
        VisitCreditsText(context, capture.Open);
        VisitMenuText(context, capture.Open);
        VisitAdviceText(context, capture.Open);
        var text = capture.Capture(); // Failed capture never silently becomes a native continuation.
        var waves = CaptureWaves(storage, storage.Working, WavePaths(events, scenarioDirectory, mediaHome), [], tolerateWaveFailures);
        return new(storage.Working, context, scenarioDirectory, mediaHome, text, new(waves), councilVideos: ClassicCouncilVideos.Capture(storage, scenarioDirectory, mediaHome),
            wonderVideos: ClassicWonderVideos.Capture(storage, scenarioDirectory, mediaHome),
            heraldVideos: ClassicHeraldVideos.Capture(storage, scenarioDirectory, mediaHome),
            endingVideos: ClassicEndingVideos.Capture(storage, mediaHome), launchVideos: ClassicLaunchVideos.Capture(storage, mediaHome));
    }

    /// <summary>No classic content was selected. Retain explicit absences for the usual
    /// consumers without probing the filesystem; native catalogs provide their content.</summary>
    public static ClassicGameplayResources WithoutClassicFiles(string working, TextDirectories directories,
        string missionFilename, string scenarioDirectory, string mediaHome)
    {
        var context = new ClassicGameplayTextContext(directories.Working, directories.Search,
            directories.Home, directories.Extension, missionFilename);
        Dictionary<(string Directory, string Name), ClassicTextResource> text = [];
        OpenedText Missing(string directory, string name)
        {
            text.TryAdd((directory, name), new(working, directory, name, "", null));
            return new();
        }
        VisitText(context, Missing);
        VisitEncyclopediaText(context, scenarioDirectory, Missing);
        VisitCouncilText(context, Missing);
        VisitCreditsText(context, Missing);
        VisitMenuText(context, Missing);
        VisitAdviceText(context, Missing);
        return new(working, context, scenarioDirectory, mediaHome,
            new(new(text.Values.OrderBy(r => r.Directory, StringComparer.Ordinal).ThenBy(r => r.Name, StringComparer.Ordinal))),
            new(WavePaths(new EventCollection(), scenarioDirectory, mediaHome).Select(path => new ClassicGameplayWave(path, null))),
            councilVideos: new(Enumerable.Range(0, 3).Select(era => new ClassicCouncilMovie(
                mediaHome.TrimEnd('/', '\\') + "\\VIDEO\\COUNCIL" + era + ".AVI", null))),
            wonderVideos: ClassicWonderVideos.WithoutFiles(mediaHome), heraldVideos: ClassicHeraldVideos.WithoutFiles(mediaHome), endingVideos: ClassicEndingVideos.WithoutFiles(mediaHome), launchVideos: ClassicLaunchVideos.WithoutFiles(mediaHome));
    }

    /// <summary>Explicit editor capture of new classic wave identities. Retain all prior bytes and
    /// missing-file observations, including paths needed by earlier replay frames. An explicit scenario
    /// directory also captures its new Civilopedia lookups; existing text is never reread.
    /// Preparing this replacement does not publish it or authorize filesystem reads during restore.</summary>
    public ClassicGameplayResources CaptureAdditionalWaves(IEnumerable<string> names, string? scenarioDirectory = null, bool tolerateWaveFailures = false)
    {
        ArgumentNullException.ThrowIfNull(names);
        string scenario = scenarioDirectory ?? ScenarioDirectory;
        ClassicTextSnapshotCodec.Path(scenario);
        var paths = WavePaths(names, scenario, MediaHome).Where(path => !waves.ContainsKey(path))
            .Take(ClassicGameplayResourcesCodec.MaximumWaves - Waves.Count + 1).ToArray();
        if (paths.Length + Waves.Count > ClassicGameplayResourcesCodec.MaximumWaves)
        { throw new InvalidDataException(TooManyPaths); }
        var text = scenarioDirectory is null ? Text : CaptureEncyclopediaText(scenario);
        if (paths.Length == 0 && ReferenceEquals(text, Text) && scenario == ScenarioDirectory)
        { return this; }
        // Missing source directories remain missing observations. The explicit working
        // argument preserves relative resolution without changing process cwd.
        var storage = new ClassicStorage(Directory.Exists(Working) ? Working : Path.GetPathRoot(Path.GetFullPath(Working))!);
        var captured = CaptureWaves(storage, Working, paths, Waves, tolerateWaveFailures);
        var movies = scenario == ScenarioDirectory ? WonderVideos : ClassicWonderVideos.Capture(storage, scenario, MediaHome);
        var heralds = scenario == ScenarioDirectory ? HeraldVideos : ClassicHeraldVideos.Capture(storage, scenario, MediaHome);
        return new(Working, Context, scenario, MediaHome, text, new(captured), Graphics, CouncilVideos, movies, heralds, EndingVideos, LaunchVideos, Artwork, Bases);
    }

    // F06 calls this only after both saved and external S02 catalogs are known.
    // Do not spend two slots per optional effect when the scenario already wins.
    public ClassicGameplayResources CaptureOrdinaryEffects(ClassicStorage storage)
    {
        if (!Context.UsesLocal(ClassicSaveExclusions.Sound))
        { return this; }
        var paths = new List<string>();
        foreach (string leaf in ClassicBases.Effects)
        {
            if (paths.Count + Waves.Count == ClassicGameplayResourcesCodec.MaximumWaves)
            {
                Console.Error.WriteLine("Ordinary WAV capture limit reached after scenario events.");
                break;
            }
            foreach (string directory in new[] { ScenarioDirectory, MediaHome }.Distinct(StringComparer.Ordinal))
            {
                string path = directory + "\\SOUND\\" + leaf;
                if (waves.TryGetValue(path, out var retained))
                {
                    if (retained is not null)
                    { break; }
                    continue;
                }
                try
                {
                    if (!storage.EntryExists(path))
                    { continue; }
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    // CaptureWaves records failed reads as silent overrides.
                }
                paths.Add(path);
                break;
            }
        }
        if (paths.Count == 0)
        { return this; }
        var captured = CaptureWaves(storage, Working, paths, Waves, true);
        var bases = Context.ModernBase is null ? Bases : Bases?.Prefer(paths.Select(p => p.Split('\\', '/').Last()));
        return new(Working, Context, ScenarioDirectory, MediaHome, Text, new(captured), Graphics,
            CouncilVideos, WonderVideos, HeraldVideos, EndingVideos, LaunchVideos, Artwork, bases);
    }

    private ClassicTextSnapshot CaptureEncyclopediaText(string scenario)
    {
        var captured = Text.Resources.ToDictionary(r => (r.Working, r.Directory, r.Name));
        long bytes = Text.Resources.Sum(r => 20L + 2L * (r.Working.Length + r.Directory.Length + r.Name.Length + r.ResolvedPath.Length)
            + (r.Bytes?.Count ?? 0));
        var storage = new ClassicStorage(Directory.Exists(Working) ? Working : Path.GetPathRoot(Path.GetFullPath(Working))!);
        OpenedText Open(string directory, string name)
        {
            var key = (Working, Directory: directory, Name: name);
            if (captured.TryGetValue(key, out var previous))
            { return ClassicTextSnapshot.Open(previous); }
            if (captured.Count == ClassicTextSnapshotCodec.MaximumFiles)
            { throw new InvalidDataException("Civilopedia capture file limit exceeded"); }
            // Resolve against the saved working identity even when its native directory
            // no longer exists. Captured relative paths never move to the fallback root.
            string requested = directory.Length == 0 ? name : directory.TrimEnd('/', '\\') + "\\" + name;
            if (!Context.UsesLocal(ClassicSaveExclusions.Articles))
            {
                captured.Add(key, new(Working, directory, name, "", null));
                return new();
            }
            using var input = storage.OpenReadStream(Working, requested, out string path);
            string resolved = input is null ? "" : ClassicStorage.ClassicPath(path);
            ClassicTextSnapshotCodec.Path(resolved);
            long cost = 20L + 2L * (Working.Length + directory.Length + name.Length + resolved.Length) + (input?.Length ?? 0);
            if (input?.Length > ClassicTextSnapshotCodec.MaximumFileBytes || bytes + cost > ClassicTextSnapshotCodec.MaximumPayloadBytes)
            { throw new InvalidDataException("Civilopedia capture byte limit exceeded"); }
            byte[]? data = input is null ? null : new byte[checked((int)input.Length)];
            if (data is not null)
            {
                input!.ReadExactly(data);
                if (input.ReadByte() != -1)
                { throw new IOException("Civilopedia text changed during capture"); }
            }
            var resource = new ClassicTextResource(Working, directory, name, resolved, data is null ? null : new(data));
            captured.Add(key, resource);
            bytes += cost;
            return ClassicTextSnapshot.Open(resource);
        }
        VisitEncyclopediaText(Context, scenario, Open);
        return captured.Count == Text.Resources.Count ? Text : new(new(captured.Values.OrderBy(r => r.Working, StringComparer.Ordinal)
            .ThenBy(r => r.Directory, StringComparer.Ordinal).ThenBy(r => r.Name, StringComparer.Ordinal)));
    }

    /// <summary>Preflight an explicit native WAV replacement. Resolve affected captured lookup
    /// identities using the same native directory rules as the writer, including prior absences.
    /// No source bytes are reread and no file or live archive is changed. Retain the returned paths
    /// as external replay inputs so replay never needs to resolve native aliases.</summary>
    public ClassicGameplayWaveReplacement PrepareWaveReplacement(ClassicStorage storage, string destination, OwnedList<byte> bytes)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(bytes);
        ClassicTextSnapshotCodec.Path(destination);
        var paths = new HashSet<string>(StringComparer.Ordinal) { destination };
        foreach (var wave in Waves)
        {
            if (storage.ReplacementAffectsRead(destination, Working, wave.Path))
            { paths.Add(wave.Path); }
        }
        var replacement = Waves.Select(w => paths.Contains(w.Path) ? w with { Bytes = bytes, ReadFailure = null } : w).ToList();
        if (!waves.ContainsKey(destination))
        { replacement.Add(new(destination, bytes)); }
        return new(new(Working, Context, ScenarioDirectory, MediaHome, Text, new(replacement), Graphics, CouncilVideos, WonderVideos, HeraldVideos, EndingVideos, LaunchVideos, Artwork, Bases?.Prefer(paths.Select(p => p.Split('\\', '/').Last()))), new(paths.Order(StringComparer.Ordinal)));
    }

    private const string TooManyPaths = "Too many scenario sound paths. Reduce distinct WAVs (128 scenario and home paths combined).";
    private static List<ClassicGameplayWave> CaptureWaves(ClassicStorage storage, string working, IEnumerable<string> paths,
        IEnumerable<ClassicGameplayWave> retained, bool tolerateFailures)
    {
        var waves = retained.ToList();
        var known = waves.Select(w => w.Path).ToHashSet(StringComparer.Ordinal);
        long total = waves.Sum(w => (long)(w.Bytes?.Count ?? 0));
        foreach (string path in paths)
        {
            if (!known.Add(path))
            { continue; }
            ClassicTextSnapshotCodec.Path(path);
            if (waves.Count == ClassicGameplayResourcesCodec.MaximumWaves)
            { throw new InvalidDataException(TooManyPaths); }
            byte[]? bytes = null;
            string? failure = null;
            try
            {
                using var input = storage.OpenReadStream(working, path, out _);
                if (input is null && tolerateFailures && storage.EntryExists(path))
                { bytes = []; failure = "unreadable"; }
                if (input is not null)
                {
                    if (input.Length > ClassicGameplayResourcesCodec.MaximumWaveBytes
                        || total + input.Length > ClassicGameplayResourcesCodec.MaximumWaveBytes)
                    { failure = "over budget"; throw new InvalidDataException("Classic gameplay wave bytes exceed their limit"); }
                    bytes = new byte[checked((int)input.Length)];
                    input.ReadExactly(bytes);
                    if (input.ReadByte() != -1)
                    { throw new IOException("Classic gameplay wave changed during capture"); }
                    total += bytes.Length;
                }
            }
            catch (Exception ex) when (tolerateFailures && ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // Present but unusable must block both home and stock fallback.
                failure ??= "unreadable";
                bytes = [];
            }
            waves.Add(new(path, bytes is null ? null : new(bytes)) { ReadFailure = failure });
        }
        return waves;
    }

    private static void VisitText(ClassicGameplayTextContext context, Func<string, string, OpenedText> open)
    {
        // Delegate F03 filename/language conversion to the actual reader. OpenSource
        // deliberately visits both layers even if no runtime section has needed them yet.
        using var reader = new ClassicReader(new(), context.Directories(), new(open), TextCase.Ascii);
        foreach (string directory in new[] { context.Search, context.Home }.Distinct(StringComparer.Ordinal))
        {
            foreach (string name in new[] { "CITY", "CITYPREF.TXT", context.MissionFilename }.Distinct(StringComparer.Ordinal))
            { reader.OpenSource(directory, name); reader.Close(); }
        }
    }
    private static void VisitEncyclopediaText(ClassicGameplayTextContext context, string scenario, Func<string, string, OpenedText> open)
    {
        using var reader = new ClassicReader(new(), context.Directories(), new(open), TextCase.Ascii);
        foreach (string directory in new[] { context.Search, context.Home, scenario }.Distinct(StringComparer.Ordinal))
        {
            foreach (string name in new[] { "DESCRIBE", "PEDIA" })
            { reader.OpenSource(directory, name); reader.Close(); }
        }
    }
    private static void VisitAdviceText(ClassicGameplayTextContext context, Func<string, string, OpenedText> open)
    {
        using var reader = new ClassicReader(new(), context.Directories(), new(open), TextCase.Ascii);
        foreach (string directory in new[] { context.Search, context.Home }.Distinct(StringComparer.Ordinal))
        { reader.OpenSource(directory, "ADVICE"); reader.Close(); }
    }
    private static void VisitMenuText(ClassicGameplayTextContext context, Func<string, string, OpenedText> open)
    {
        using var reader = new ClassicReader(new(), context.Directories(), new(open), TextCase.Ascii);
        foreach (string directory in new[] { context.Search, context.Home }.Distinct(StringComparer.Ordinal))
        {
            foreach (string name in new[] { "MENU", "HELP", "HERALD" })
            { reader.OpenSource(directory, name); reader.Close(); }
        }
    }
    private static void VisitCreditsText(ClassicGameplayTextContext context, Func<string, string, OpenedText> open)
    {
        using var reader = new ClassicReader(new(), context.Directories(), new(open), TextCase.Ascii);
        foreach (string directory in new[] { context.Search, context.Home }.Distinct(StringComparer.Ordinal))
        {
            foreach (string id in NativeCreditsContent.StandardIds)
            { reader.OpenSource(directory, ClassicCreditsText.Filename(id)); reader.Close(); }
        }
    }
    private static void VisitCouncilText(ClassicGameplayTextContext context, Func<string, string, OpenedText> open)
    {
        using var reader = new ClassicReader(new(), context.Directories(), new(open), TextCase.Ascii);
        foreach (string directory in new[] { context.Search, context.Home }.Distinct(StringComparer.Ordinal))
        {
            foreach (string name in new[] { "COUNCIL0", "COUNCIL1", "COUNCIL2" })
            { reader.OpenSource(directory, name); reader.Close(); }
        }
    }
    private static IEnumerable<string> WavePaths(EventCollection events, string scenario, string home)
    {
        ArgumentNullException.ThrowIfNull(events);
        return WavePaths(Enumerable.Range(0, events.Count).Select(events.At).Where(e => e.Values.Actions.PlayWaveFile)
            .Select(e => e.Strings[ScenarioPresentationActions.WaveNameField])
            .Where(name => name.Present).Select(name => name.Value), scenario, home);
    }
    private static IEnumerable<string> WavePaths(IEnumerable<string> names, string scenario, string home)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (string name in names)
        {
            foreach (string directory in new[] { scenario, home })
            {
                string path = directory + "\\SOUND\\" + name;
                if (paths.Add(path))
                { yield return path; }
            }
        }
    }
}
