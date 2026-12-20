using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;

/// <summary>Frozen ordinary F03/F06 startup inputs under their real semantic paths.
/// Playback paths identify captured bytes and never grant native read/write authority.</summary>
internal sealed class DesktopReplayStartup : IFileStorage
{
    internal ContentArchive? ModernBase { get; init; }
    internal ClassicSaveExclusions Exclusions { get; }
    internal string Home { get; }
    internal string Source { get; }
    internal string? SelectedPath { get; }
    internal byte[]? SelectedBytes { get; }
    private string working;
    private readonly Dictionary<string, string> textPaths = new(StringComparer.Ordinal);
    private readonly ClassicTextSnapshot text;
    private readonly DesktopOrdinaryMedia? replay;
    private readonly DesktopReplayWaves waves = new();
    private readonly List<DesktopSoundPublication> sounds = [];
    private ClassicGameplayResources? initial;
    private ClassicTextSnapshot? textInputs;
    private DesktopCapturedMedia? replayMedia;
    private DesktopSoundReplay? replaySounds;
    private DesktopGraphicsJournal? graphics;
    private DesktopGraphicsReplay? replayGraphics;
    private DesktopClassicGameplayContent? replayContent;
    private long soundBytes;
    private bool valid = true;

    internal DesktopReplayStartup(string home, string source, string? selectedName,
        IReadOnlyDictionary<string, byte[]> inputs, DesktopOrdinaryMedia? replay = null)
    {
        Home = working = Absolute(home);
        Source = Absolute(source);
        SelectedPath = selectedName is null ? null : Path.Combine(Source, selectedName);
        SelectedBytes = selectedName is null ? null : inputs["save/source"].ToArray();
        this.replay = replay;
        ModernBase = replay?.Resources.Context.ModernBase;
        Exclusions = replay?.Resources.Context.Exclusions ?? (selectedName is null
            ? ClassicSaveExclusions.None : DesktopBases.SaveExclusions(selectedName));
        var resources = new List<ClassicTextResource>();
        foreach (var (key, bytes) in inputs)
        {
            string? path = key.StartsWith("content/", StringComparison.Ordinal) ? Path.Combine(Home, key[8..])
                : key.StartsWith("scenario/", StringComparison.Ordinal) ? Path.Combine(Source, key[9..]) : null;
            if (path is null)
            { continue; }
            string identity = ClassicStorage.ClassicPath(path);
            if (!textPaths.TryAdd(Key(path), identity))
            { throw new InvalidDataException("Duplicate startup path alias"); }
            resources.Add(new(Home, "", identity, identity, new(bytes)));
        }
        text = new(new(resources));
    }
    private static string Absolute(string path)
    {
        string native = path.Replace('\\', Path.DirectorySeparatorChar);
        if (!Path.IsPathFullyQualified(native) || path.Contains('\0'))
        { throw new InvalidDataException("Ordinary replay startup paths must be absolute"); }
        return Path.GetFullPath(native);
    }
    private string Resolve(string directory, string name)
    {
        string path = name.Replace('\\', Path.DirectorySeparatorChar);
        if (!Path.IsPathFullyQualified(path))
        { path = Path.Combine(directory.Replace('\\', Path.DirectorySeparatorChar), path); }
        return Path.GetFullPath(path, working);
    }
    private static string Key(string path) => new(path.Select(c => c is >= 'a' and <= 'z' ? (char)(c - 'a' + 'A') : c).ToArray());
    internal OpenedText Open(string directory, string name) => textPaths.TryGetValue(Key(Resolve(directory, name)), out string? path)
        ? text.Open(Home, "", path) : new();
    internal bool Exists(string directory, string name)
    {
        string key = Key(Resolve(directory, name));
        return textPaths.ContainsKey(key) || SelectedPath is not null && key == Key(SelectedPath);
    }
    internal void ChangeDirectory(string directory)
    {
        string path = Resolve("", directory);
        if (Key(path) != Key(Home) && Key(path) != Key(Source))
        { throw new InvalidDataException("Uncaptured startup directory"); }
        working = path;
    }
    public CoreInput? Read(string path) => SelectedPath is not null && Key(Resolve("", path)) == Key(SelectedPath)
        ? new Input(SelectedBytes!) : null;
    public CoreOutput? Replace(string path) => throw new InvalidOperationException("Startup inputs are read-only");
    public bool Remove(string path) => throw new InvalidOperationException("Startup inputs are read-only");
    private sealed class Input(byte[] bytes) : CoreInput
    {
        private int position;
        protected override ReadResult ReadItem(int size)
        {
            int count = Math.Min(size, bytes.Length - position);
            var result = new ReadResult(new(bytes.AsSpan(position, count).ToArray()), count == size);
            position += count;
            return result;
        }
        protected override byte? ReadByte() => position == bytes.Length ? null : bytes[position++];
        protected override bool Finish() => true;
    }
    internal DesktopClassicGameplayContent CreateContent(ClassicStorage native, TextDirectories directories,
        string mission, EventCollection events, string scenario, string home, Func<string> scenarioDirectory)
    {
        if (initial is not null)
        { throw new InvalidOperationException("Ordinary replay media already composed"); }
        bool selected = scenario != home || ModernBase is not null;
        initial = replay?.Resources ?? DesktopStockMedia.Capture(native, directories, mission, events, scenario, home,
            selectedFile: selected, generated: selected ? null : DesktopStockMedia.SelectArtwork(), modernBase: ModernBase, exclusions: Exclusions);
        if (replay is not null)
        {
            if (initial.ScenarioDirectory != scenario || initial.MediaHome != home)
            { throw new InvalidDataException("Ordinary replay media context differs from startup"); }
            replayMedia = new(initial.Working, scenario, home, initial.Waves.Select(w => new DesktopReplayWave(initial.Working, w.Path, w.Bytes?.ToArray())).ToArray(), scenarioDirectory);
            replaySounds = new(replay.Publications);
            replayGraphics = new(initial.Graphics);
            return replayContent = new(initial, replayMedia);
        }
        waves.RetainInputs(initial);
        textInputs = initial.Text;
        var content = new DesktopClassicGameplayContent(initial);
        graphics = new(initial.Graphics);
        content.GraphicsPublished += graphics.Announce;
        content.ResourcesChanged += replacement =>
        {
            try
            { textInputs = textInputs!.RetainFirst(replacement.Text); }
            catch (InvalidDataException) { valid = false; }
            waves.RetainInputs(replacement);
            graphics.Observe(replacement.Graphics);
        };
        content.SoundPublished += publication =>
        {
            long cost = 8L + 2L * publication.Destination.Length + publication.Paths.Sum(p => 4L + 2L * p.Length);
            if (!valid || sounds.Count == OpenCiv2.Formats.SinglePlayerReplayCodec.MaximumFrames
                || soundBytes + cost > DesktopOrdinaryMediaCodec.MaximumBytes)
            { valid = false; return; }
            sounds.Add(publication);
            soundBytes += cost;
        };
        return content;
    }
    internal byte[] CaptureMedia(SinglePlayerReplayTape tape)
    {
        if (!valid || initial is null || replay is not null)
        { throw new InvalidOperationException("Incomplete ordinary replay media"); }
        graphics!.Complete(tape);
        var outputs = tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.UnitSound>()
            .Where(s => s.Result.Exported == true).Select(s => s.Output.Destination);
        if (!outputs.SequenceEqual(sounds.Select(p => p.Destination)))
        { throw new InvalidDataException("Incomplete sound publication capture"); }
        var resources = new ClassicGameplayResources(initial.Working, initial.Context, initial.ScenarioDirectory, initial.MediaHome,
            textInputs!, new(waves.Capture().Select(w => new ClassicGameplayWave(w.Path, w.Bytes is null ? null : new(w.Bytes)))), initial.Graphics, initial.CouncilVideos, initial.WonderVideos, initial.HeraldVideos, initial.EndingVideos, initial.LaunchVideos, initial.Artwork, initial.Bases);
        return DesktopOrdinaryMediaCodec.Encode(new(resources, sounds.ToArray()));
    }
    internal void PublishSound(UnitSoundPublication publication) => replaySounds!.Apply(replayMedia!, publication);
    internal void PublishGraphics(UnitAssetPublication publication)
    {
        replayGraphics!.Apply(publication);
        replayContent!.PublishGraphics(replayGraphics.Current);
    }
    internal void PublishGraphics(AssetArchivePublication publication)
    {
        replayGraphics!.Apply(publication);
        replayContent!.PublishGraphics(replayGraphics.Current);
    }
    internal void CompleteReplay(SinglePlayerReplayTape tape)
    {
        replaySounds!.Complete();
        replayGraphics!.Complete(tape);
    }
}
