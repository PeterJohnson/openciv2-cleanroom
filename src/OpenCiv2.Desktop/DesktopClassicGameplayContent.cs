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
internal sealed class DesktopClassicGameplayContent(ClassicGameplayResources initialResources, IScenarioMedia? replayMedia = null, bool restored = false) : IBarbarianRansomText, IScenarioMedia, IDisposable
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
    internal bool Restored => restored || replayMedia is not null;
    // S01 can run ScenarioLoaded before the player accepts the briefing.
    // Keep the device closed until the candidate owns the visible desktop.
    private bool installed, concealed;
    private readonly Queue<(string Name, OpenCiv2.Base.OwnedList<byte> Bytes)> pending = new();
    private Task playing = Task.CompletedTask;
    internal void ActivateEffects()
    {
        installed = true;
        concealed = false;
        while (pending.TryDequeue(out var cue))
        {
            Play(cue.Name, cue.Bytes);
        }
    }
    private void Play(string name, OpenCiv2.Base.OwnedList<byte> bytes)
    {
        if (disposed || concealed)
        { return; }
        if (!installed)
        { pending.Enqueue((name, bytes)); return; }
        playing = Submit(playing, name, bytes, cancellation.Token);
    }
    private async Task Submit(Task previous, string name, OpenCiv2.Base.OwnedList<byte> bytes, CancellationToken token)
    {
        await previous.ConfigureAwait(false);
        if (token.IsCancellationRequested)
        { return; }
        try
        { await audio.PlayAsync(new(name, Path.GetFileName(name), WaveAudio.Decode(bytes.ToArray())), token).ConfigureAwait(false); }
        catch (InvalidDataException) { Console.Error.WriteLine("Invalid event WAV. Playback skipped."); }
    }
    private CancellationTokenSource cancellation = new();
    internal void StopEffects()
    {
        if (disposed || !installed)
        { return; }
        concealed = true;
        cancellation.Cancel();
        cancellation.Dispose();
        cancellation = new();
        playing = Task.CompletedTask;
    }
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

    private OpenCiv2.Base.OwnedList<byte>? EffectWave(string leaf) => DesktopBases.Effect(resources, ScenarioDirectory, leaf);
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
    // F06 can load an external EVENTS catalog after constructing the owner.
    // Bind its S02 paths before the first ScenarioLoaded action is dispatched.
    internal void CaptureEventWaves(IEnumerable<EventInput> catalog)
    {
        if (replayMedia is not null)
        { return; }
        var names = catalog.Where(e => e.Values.Actions.PlayWaveFile)
            .Select(e => e.Strings[ScenarioPresentationActions.WaveNameField]).OfType<string>();
        PublishResources(DesktopStockMedia.CaptureAdditional(resources, names, tolerateWaveFailures: true));
    }

    public bool WaveExists(string path) => replayMedia?.WaveExists(path) ?? resources.WaveExists(path);
    public void PlayWave(string path)
    {
        if (replayMedia is not null)
        { replayMedia.PlayWave(path); return; }
        if (resources.ReadWave(path) is not { } bytes)
        { return; }
        Play(path, bytes);
    }
    public void PlayNativeWave(ResolvedResource resource)
    {
        if (resource.Kind != ResourceKind.Audio || resource.File.Bytes.Count > 64 * 1024 * 1024)
        { throw new InvalidDataException("Invalid or oversized native wave resource"); }
        Play(resource.Id, resource.File.Bytes);
    }
    public void PlayNativeTrack(int track) => music.Play(track);
    public int CdTrackCount() => 0;
    public void CloseCd() { }
    public void PlayCdTrack(int track, bool forced) => throw new NotSupportedException("No CD drive provider");
    public void Dispose() { if (disposed) { return; } disposed = true; pending.Clear(); music.Dispose(); cancellation.Cancel(); cancellation.Dispose(); }
}

internal sealed class DesktopClassicRansom(Func<DesktopClassicGameplayContent> content) : IBarbarianRansomText
{
    public BarbarianRansomText Read(OpenCiv2.Contracts.MapPoint city) => content().Read(city);
}
