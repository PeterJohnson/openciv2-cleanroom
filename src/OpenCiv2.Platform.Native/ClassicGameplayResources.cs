using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Platform.Native;

public sealed record ClassicGameplayTextContext(string Working, string Search, string Home,
    string Extension, string MissionFilename)
{
    public TextDirectories Directories() => new(Working, Search, Home, Extension);
}
public sealed record ClassicGameplayWave(string Path, OwnedList<byte>? Bytes);
public sealed record ClassicGameplayWaveReplacement(ClassicGameplayResources Resources, OwnedList<string> Paths);

/// <summary>Complete external inputs for the classic local gameplay content adapter:
/// city names/preferences, future mission/revolt/ransom text, and declared S02 waves.
/// This is a continuation resource set, not a record of lookups already executed.</summary>
public sealed class ClassicGameplayResources
{
    public string Working { get; }
    public ClassicGameplayTextContext Context { get; }
    public string ScenarioDirectory { get; }
    public string MediaHome { get; }
    public ClassicTextSnapshot Text { get; }
    public OwnedList<ClassicGameplayWave> Waves { get; }
    public ClassicAssetArchive Graphics { get; }
    private readonly Dictionary<string, OwnedList<byte>?> waves;

    public ClassicGameplayResources(string working, ClassicGameplayTextContext context,
        string scenarioDirectory, string mediaHome, ClassicTextSnapshot text, OwnedList<ClassicGameplayWave> waves,
        ClassicAssetArchive? graphics = null)
    {
        Working = working;
        Context = context;
        ScenarioDirectory = scenarioDirectory;
        MediaHome = mediaHome;
        Text = text;
        Waves = waves;
        Graphics = graphics ?? ClassicAssetArchive.Empty;
        ClassicGameplayResourcesCodec.Validate(this);
        this.waves = waves.ToDictionary(w => w.Path, w => w.Bytes, StringComparer.Ordinal);
        // All text alternatives are required, including home sections never yet read
        // and missing scenario files. This checks coverage without parsing content.
        VisitText(Context, Open);
    }

    public OpenedText Open(string directory, string name) => Text.Open(Working, directory, name);
    public ClassicGameplayResources WithGraphics(ClassicAssetArchive graphics)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        return new(Working, Context, ScenarioDirectory, MediaHome, Text, Waves, graphics);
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
        string missionFilename, EventCollection events, string scenarioDirectory, string mediaHome)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(directories);
        var context = new ClassicGameplayTextContext(directories.Working, directories.Search,
            directories.Home, directories.Extension, missionFilename);
        var capture = new ClassicTextCapture(storage);
        VisitText(context, capture.Open);
        var text = capture.Capture(); // Failed capture never silently becomes a native continuation.
        var waves = CaptureWaves(storage, storage.Working, WavePaths(events, scenarioDirectory, mediaHome), []);
        return new(storage.Working, context, scenarioDirectory, mediaHome, text, new(waves));
    }

    /// <summary>Explicit editor capture of new classic wave identities. Retain all prior bytes and
    /// missing-file observations, including paths needed by earlier replay frames. No text is reread.
    /// Preparing this replacement does not publish it or authorize filesystem reads during restore.</summary>
    public ClassicGameplayResources CaptureAdditionalWaves(IEnumerable<string> names, string? scenarioDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(names);
        string scenario = scenarioDirectory ?? ScenarioDirectory;
        ClassicTextSnapshotCodec.Path(scenario);
        var paths = WavePaths(names, scenario, MediaHome).Where(path => !waves.ContainsKey(path)).ToArray();
        if (paths.Length == 0)
        { return scenario == ScenarioDirectory ? this : new(Working, Context, scenario, MediaHome, Text, Waves, Graphics); }
        // Missing source directories remain missing observations. The explicit working
        // argument preserves relative resolution without changing process cwd.
        var storage = new ClassicStorage(Directory.Exists(Working) ? Working : Path.GetPathRoot(Path.GetFullPath(Working))!);
        var captured = CaptureWaves(storage, Working, paths, Waves);
        return new(Working, Context, scenario, MediaHome, Text, new(captured), Graphics);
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
        var replacement = Waves.Select(w => paths.Contains(w.Path) ? w with { Bytes = bytes } : w).ToList();
        if (!waves.ContainsKey(destination))
        { replacement.Add(new(destination, bytes)); }
        return new(new(Working, Context, ScenarioDirectory, MediaHome, Text, new(replacement), Graphics), new(paths.Order(StringComparer.Ordinal)));
    }

    private static List<ClassicGameplayWave> CaptureWaves(ClassicStorage storage, string working, IEnumerable<string> paths,
        IEnumerable<ClassicGameplayWave> retained)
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
            { throw new InvalidDataException("Classic gameplay wave count exceeds its limit"); }
            using var input = storage.OpenReadStream(working, path, out _);
            byte[]? bytes = null;
            if (input is not null)
            {
                if (input.Length > ClassicGameplayResourcesCodec.MaximumWaveBytes
                    || total + input.Length > ClassicGameplayResourcesCodec.MaximumWaveBytes)
                { throw new InvalidDataException("Classic gameplay wave bytes exceed their limit"); }
                bytes = new byte[checked((int)input.Length)];
                input.ReadExactly(bytes);
                if (input.ReadByte() != -1)
                { throw new IOException("Classic gameplay wave changed during capture"); }
                total += bytes.Length;
            }
            waves.Add(new(path, bytes is null ? null : new(bytes)));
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
