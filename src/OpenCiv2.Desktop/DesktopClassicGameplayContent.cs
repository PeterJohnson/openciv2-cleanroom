using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

/// <summary>One owned resource set for live and restored local gameplay graphs.</summary>
internal sealed class DesktopClassicGameplayContent(ClassicGameplayResources initialResources, IScenarioMedia? replayMedia = null) : IBarbarianRansomText, IScenarioMedia, IDisposable
{
    private ClassicGameplayResources resources = initialResources;
    internal event Action<ClassicGameplayResources>? ResourcesChanged;
    internal event Action<DesktopSoundPublication>? SoundPublished;
    internal ClassicPixelColors PixelColors { get; } = new();
    internal event Action<ClassicAssetArchive>? GraphicsPublished;
    internal void PublishGraphics(ClassicAssetArchive graphics)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var replacement = resources.WithGraphics(graphics);
        GraphicsPublished?.Invoke(graphics);
        PublishResources(replacement);
    }
    internal void PublishSound(DesktopSoundPublication publication) => SoundPublished?.Invoke(publication);
    internal void PublishResources(ClassicGameplayResources replacement)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        resources = replacement;
        ResourcesChanged?.Invoke(replacement);
    }
    private readonly TextWorkspace workspace = new();
    private readonly TextDirectories directories = initialResources.Context.Directories();
    private readonly NativeAudio audio = new();
    private readonly DesktopMusicPlayback music = new();
    internal DesktopMusicPlayback Music => music;
    private readonly CancellationTokenSource cancellation = new();
    private bool disposed;
    public ClassicGameplayResources Resources => resources;
    public ClassicEncyclopediaResources Encyclopedia => resources.Encyclopedia;
    public string ScenarioDirectory => replayMedia?.ScenarioDirectory ?? resources.ScenarioDirectory;
    public string HomeDirectory => resources.MediaHome;
    private ClassicReader Reader() => new(workspace, directories, new(resources.Open), TextCase.Ascii);
    public SinglePlayerGameplayContent Load(SessionRuntime runtime, StartingPositions starts, GameplayBundle bundle,
        MapCompatibility map, bool prepareScenarioText, bool nativeEvents = false)
    {
        music.BindPreference(() => runtime.World.Globals.GameOptions.Music);
        if (!nativeEvents)
        { resources.ValidateEvents(runtime.World.Events.Collection); }
        return new ClassicGameplayContent(workspace, directories, new(resources.Open), TextCase.Ascii).Load(runtime.Process.Rules,
            new(), starts, bundle.Values, map, this,
            prepareScenarioText ? new ClassicScenarioText(runtime.Process).Prepare : lines => lines,
            "Food", " (Spy)", resources.Context.MissionFilename, loadCityContent: !nativeEvents) with
        { Council = PrepareCouncil, EffectWave = EffectWave };
    }

    private OpenCiv2.Base.OwnedList<byte>? EffectWave(string leaf)
    {
        OpenCiv2.Base.OwnedList<byte>? Read(string directory)
        {
            string path = directory.TrimEnd('/', '\\') + "\\SOUND\\" + leaf;
            return resources.Waves.FirstOrDefault(w => StringComparer.OrdinalIgnoreCase.Equals(w.Path, path))?.Bytes;
        }
        return Read(ScenarioDirectory) ?? Read(HomeDirectory);
    }
    private ClassicCouncilResources? councilSource;
    private NativeCouncilCatalog? council;
    private NativeCouncilCatalog? PrepareCouncil()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!ReferenceEquals(councilSource, resources.Council))
        {
            var prepared = resources.Council.Prepare();
            council = prepared;
            councilSource = resources.Council;
        }
        return council;
    }
    public BarbarianRansomText Read(OpenCiv2.Contracts.MapPoint city) => new ClassicRansomText(Reader()).Read(city);
    public bool WaveExists(string path) => replayMedia?.WaveExists(path) ?? resources.WaveExists(path);
    public void PlayWave(string path)
    {
        if (replayMedia is not null)
        { replayMedia.PlayWave(path); return; }
        var bytes = resources.ReadWave(path) ?? throw new IOException("Captured scenario wave is unavailable");
        _ = audio.PlayAsync(new(path, Path.GetFileName(path), WaveAudio.Decode(bytes.ToArray())), cancellation.Token);
    }
    public void PlayNativeWave(ResolvedResource resource)
    {
        if (resource.Kind != ResourceKind.Audio || resource.File.Bytes.Count > 64 * 1024 * 1024)
        { throw new InvalidDataException("Invalid or oversized native wave resource"); }
        _ = audio.PlayAsync(new(resource.Id, resource.Id, WaveAudio.Decode(resource.File.Bytes.ToArray())), cancellation.Token);
    }
    public void PlayNativeTrack(int track) => music.Play(track);
    public int CdTrackCount() => 0;
    public void CloseCd() { }
    public void PlayCdTrack(int track, bool forced) => throw new NotSupportedException("No CD drive provider");
    public void Dispose() { if (disposed) { return; } disposed = true; music.Dispose(); cancellation.Cancel(); cancellation.Dispose(); }
}

internal sealed class DesktopClassicRansom(Func<DesktopClassicGameplayContent> content) : IBarbarianRansomText
{
    public BarbarianRansomText Read(OpenCiv2.Contracts.MapPoint city) => content().Read(city);
}
