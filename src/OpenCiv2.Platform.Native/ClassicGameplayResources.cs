using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO.Native;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Platform.Native;

public sealed record ClassicGameplayTextContext(string Working, string Search, string Home,
    string Extension, string MissionFilename)
{
    public TextDirectories Directories() => new(Working, Search, Home, Extension);
}
public sealed record ClassicGameplayWave(string Path, OwnedList<byte>? Bytes);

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
    private readonly Dictionary<string, OwnedList<byte>?> waves;

    public ClassicGameplayResources(string working, ClassicGameplayTextContext context,
        string scenarioDirectory, string mediaHome, ClassicTextSnapshot text, OwnedList<ClassicGameplayWave> waves)
    {
        Working = working;
        Context = context;
        ScenarioDirectory = scenarioDirectory;
        MediaHome = mediaHome;
        Text = text;
        Waves = waves;
        ClassicGameplayResourcesCodec.Validate(this);
        this.waves = waves.ToDictionary(w => w.Path, w => w.Bytes, StringComparer.Ordinal);
        // All text alternatives are required, including home sections never yet read
        // and missing scenario files. This checks coverage without parsing content.
        VisitText(Context, Open);
    }

    public OpenedText Open(string directory, string name) => Text.Open(Working, directory, name);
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
        var waves = new List<ClassicGameplayWave>();
        long total = 0;
        foreach (string path in WavePaths(events, scenarioDirectory, mediaHome))
        {
            ClassicTextSnapshotCodec.Path(path);
            if (waves.Count == ClassicGameplayResourcesCodec.MaximumWaves)
            { throw new InvalidDataException("Classic gameplay wave count exceeds its limit"); }
            using var input = storage.OpenReadStream(storage.Working, path, out _);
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
        return new(storage.Working, context, scenarioDirectory, mediaHome, text, new(waves));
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
        var paths = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < events.Count; ++i)
        {
            var name = events.At(i).Strings[ScenarioPresentationActions.WaveNameField];
            if (!name.Present)
            { continue; }
            foreach (string directory in new[] { scenario, home })
            {
                string path = directory + "\\SOUND\\" + name.Value;
                if (paths.Add(path))
                { yield return path; }
            }
        }
    }
}
