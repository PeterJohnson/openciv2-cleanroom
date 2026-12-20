using OpenCiv2.App;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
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
    private DesktopSessionContent? sessionContent;
    internal bool Restored => restored || replayMedia is not null;
    // S01 can run ScenarioLoaded before the player accepts the briefing.
    // Keep the device closed until the candidate owns the visible desktop.
    private bool installed, concealed, muted;
    private EventCollection? events;
    internal string EventSummary => DesktopBases.EventSummary(resources, events, Restored);
    internal void AttachEffects(SinglePlayerDesktopGame owner)
    {
        owner.SessionContent = sessionContent = new(music, resources.Context.Extension);
        owner.DescribeEvents = () => EventSummary;
        owner.SetEventSound = SetEventSound;
        owner.Installed += ActivateEffects;
    }
    internal void AttachEffects(HotseatDesktopGame owner)
    {
        owner.SessionContent = sessionContent = new(music, resources.Context.Extension);
        owner.DescribeEvents = () => EventSummary;
        owner.SetEventSound = SetEventSound;
        owner.StopEffects = StopEffects;
        owner.StartEffects = ActivateEffects;
    }
    internal void SetEventSound(bool enabled)
    {
        if (disposed)
        { return; }
        muted = !enabled;
        if (muted)
        { CancelEffects(); }
    }
    private readonly Queue<(string Name, OpenCiv2.Base.OwnedList<byte> Bytes)> pending = new();
    private Task playing = Task.CompletedTask;
    internal void ActivateEffects()
    {
        if (disposed)
        { return; }
        installed = true;
        concealed = false;
        while (pending.TryDequeue(out var cue))
        {
            Play(cue.Name, cue.Bytes);
        }
    }
    private void Play(string name, OpenCiv2.Base.OwnedList<byte> bytes)
    {
        if (disposed || concealed || muted)
        { return; }
        if (!installed)
        { pending.Enqueue((name, bytes)); return; }
        playing = Submit(playing, name, bytes, cancellation.Token);
    }
    // An outgoing owner can still be closing its device when the next owner
    // becomes visible. Do not overlap their submissions or block the UI.
    private static readonly SemaphoreSlim eventDevice = new(1, 1);
    private async Task Submit(Task previous, string name, OpenCiv2.Base.OwnedList<byte> bytes, CancellationToken token)
    {
        await previous.ConfigureAwait(false);
        if (token.IsCancellationRequested)
        { return; }
        try
        { await eventDevice.WaitAsync(token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
        try
        { await audio.PlayAsync(new(name, Path.GetFileName(name), WaveAudio.Decode(bytes.ToArray())), token).ConfigureAwait(false); }
        catch (InvalidDataException) { Console.Error.WriteLine("Invalid event WAV. Playback skipped."); }
        finally { eventDevice.Release(); }
    }
    private CancellationTokenSource cancellation = new();
    internal void StopEffects()
    {
        if (disposed || !installed)
        { return; }
        concealed = true;
        CancelEffects();
    }
    private void CancelEffects()
    {
        pending.Clear();
        // Keep the tail as a barrier until the canceled native device has closed.
        var old = cancellation;
        cancellation = new();
        old.Cancel();
        _ = ReleaseAfterPlayback(playing, old);
    }
    private static async Task ReleaseAfterPlayback(Task tail, CancellationTokenSource lifetime)
    {
        // NativeAudio may still be waiting on this token's wait handle.
        try
        { await tail.ConfigureAwait(false); }
        finally { lifetime.Dispose(); }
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
        events = nativeEvents ? null : runtime.World.Events.Collection;
        music.BindPreference(() => runtime.World.Globals.GameOptions.Music);
        if (!nativeEvents)
        { resources.ValidateEvents(runtime.World.Events.Collection); }
        var classic = new ClassicGameplayContent(workspace, directories, new(resources.Open), TextCase.Ascii).Load(runtime.Process.Rules,
            new(), starts, bundle.Values, map, this,
            prepareScenarioText ? new ClassicScenarioText(runtime.Process).Prepare : lines => lines,
            "Food", " (Spy)", resources.Context.MissionFilename, loadCityContent: !nativeEvents) with
        { Council = PrepareCouncil, EffectWave = EffectWave };
        if (resources.Context.ModernBase is not { } archive)
        { return classic; }
        if (nativeEvents)
        { throw new InvalidDataException("A native scenario cannot also be a classic import"); }

        // Resolve stock identities against their own definitions. A nearby RULES file
        // may rename tribes or improvements without sharing any native IDs.
        var pack = archive.Load();
        var stock = NativeRules.Load(pack).Input.Definitions;
        var names = NativeCityContent.LoadNames(pack, stock, OpenCiv2.Base.TextComparison.AsciiNameEqual).Catalog;
        bool Present(string name)
        {
            using var reader = Reader();
            return reader.OpenSource(resources.Context.Search, name);
        }
        if (!Present("CITYPREF.TXT"))
        { classic.CityPreferences.Apply(NativeCityContent.LoadPreferences(pack, stock, OpenCiv2.Base.TextComparison.AsciiNameEqual).Update); }
        bool localGame = Present(resources.Context.MissionFilename);
        bool localAdvice = Present("ADVICE");
        modernRansom = new NativeRansomText(pack);
        return NativeGameplayText.Apply(classic, pack) with
        {
            Names = new NameCatalog(classic.Names.Layers.Concat(names.Layers), ClassicText.Compare(TextCase.Ascii.Equal)),
            MissionOptions = () => classic.MissionOptions() ?? NativeEspionageText.Missions(pack),
            RevoltOptions = () => classic.RevoltOptions() ?? NativeEspionageText.Revolt(pack),
            Council = () => PrepareCouncil() ?? NativeCouncilContent.Load(pack),
            ProductionAdvice = localAdvice ? classic.ProductionAdvice : () => new NativeProductionAdviceText(pack),
            Throne = localGame ? classic.Throne : () => NativeThroneContent.Load(pack),
            NativeEndingText = localGame ? null : (kind, values) => OpenCiv2.Formats.Content.NativeEndingText.Read(pack, kind, values),
            EndingText = localGame ? classic.EndingText : null,
            ArrivalText = localGame ? classic.ArrivalText : null,
            Ransom = this
        };
    }

    private OpenCiv2.Base.OwnedList<byte>? EffectWave(string leaf) => DesktopBases.Effect(sessionContent?.Present(resources) ?? resources, ScenarioDirectory, leaf);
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
    private NativeRansomText? modernRansom;
    public BarbarianRansomText Read(OpenCiv2.Contracts.MapPoint city)
    {
        var classic = new ClassicRansomText(Reader()).Read(city);
        return classic.Found || modernRansom is null ? classic : modernRansom.Read(city);
    }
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
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        pending.Clear();
        cancellation.Cancel();
        _ = ReleaseAfterPlayback(playing, cancellation);
        music.Dispose();
    }
}

internal sealed class DesktopClassicRansom(Func<DesktopClassicGameplayContent> content) : IBarbarianRansomText
{
    public BarbarianRansomText Read(OpenCiv2.Contracts.MapPoint city) => content().Read(city);
}
