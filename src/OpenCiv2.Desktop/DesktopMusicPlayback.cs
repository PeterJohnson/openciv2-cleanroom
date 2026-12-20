using OpenCiv2.App;
using OpenCiv2.Base;

/// <summary>One cosmetic music stream per owner. No device work until the view is active.
/// Explicit scenario tracks replace stock selection; unavailable requests never substitute another track.</summary>
internal sealed class DesktopMusicPlayback : IDesktopMusic, IDisposable
{
    private readonly DesktopMusicSource? original;
    private (int Track, string Title)[] tracks;
    private Func<int, CancellationToken, Task<MediaResult>> play;
    private Func<bool> permitted = () => true;
    private readonly object sync = new();
    private CancellationTokenSource? cancellation;
    private Task playing = Task.CompletedTask;
    private bool disposed, active, running, completed, failed;
    private bool enabled = true;
    private int selected, generation;
    private string status = "Music paused.";

    internal DesktopMusicPlayback() : this(new DesktopMusicSource(
        DesktopBases.MusicSource(SeamApp.GraphicsPreferences?.Artwork ?? new(), true)))
    { }

    private DesktopMusicPlayback(DesktopMusicSource source) : this(source.Tracks,
        (track, token) => source.Play(track, new OpenCiv2.Platform.Native.NativeAudio(), token))
    { original = source; }

    internal void ChangeSource(DesktopMusicSource? source)
    {
        lock (sync)
        {
            source ??= original;
            if (disposed || source is null)
            { return; }
            Stop();
            tracks = source.Tracks;
            Tracks = Array.AsReadOnly(tracks);
            play = (track, token) => source.Play(track, new OpenCiv2.Platform.Native.NativeAudio(), token);
            if (selected != requested && !tracks.Any(t => t.Track == selected))
            { selected = tracks.Length == 0 ? -1 : tracks[0].Track; }
            completed = failed = false;
            Refresh(active);
        }
    }

    internal DesktopMusicPlayback((int Track, string Title)[] tracks,
        Func<int, CancellationToken, Task<MediaResult>> play)
    {
        this.tracks = tracks.ToArray();
        Tracks = Array.AsReadOnly(this.tracks);
        this.play = play;
        selected = tracks.Length == 0 ? -1 : tracks[0].Track;
    }

    // Read only on the caller's serialized desktop thread, never on a decoder continuation.
    internal void BindPreference(Func<bool> read) => permitted = read;
    public bool Enabled { get { lock (sync) { return enabled; } } }
    public string Status { get { lock (sync) { return status; } } }
    public void Refresh(bool visible)
    {
        lock (sync)
        {
            if (disposed)
            { return; }
            active = visible;
            if (!visible || !enabled || !permitted())
            {
                Stop();
                status = !enabled ? "Music muted." : !visible ? "Music paused." : "Music disabled by game options.";
                return;
            }
            if (running || failed)
            { return; }
            if (completed)
            { SelectNext(); }
            Start();
        }
    }
    public void SetEnabled(bool value)
    {
        lock (sync)
        {
            if (disposed || enabled == value)
            { return; }
            enabled = value;
            failed = false;
            Refresh(active);
        }
    }
    public void Next()
    {
        lock (sync)
        {
            if (disposed)
            { return; }
            SelectNext();
            Stop();
            failed = false;
            Refresh(active);
        }
    }
    public IReadOnlyList<(int Number, string Title)> Tracks { get; private set; }
    public int SelectedTrack { get { lock (sync) { return selected; } } }
    private int? requested;
    public int? ScenarioTrack { get { lock (sync) { return requested; } } }
    internal void Play(int track) => Select(track, true);
    public void SelectTrack(int track) => Select(track, false);
    private void Select(int track, bool scenario)
    {
        lock (sync)
        {
            if (disposed)
            { return; }
            if (scenario)
            {
                requested = track;
            }
            else
            {
                enabled = true;
            }

            selected = track;
            completed = failed = false;
            Stop();
            Refresh(active);
        }
    }
    private void SelectNext()
    {
        int index = Array.FindIndex(tracks, t => t.Track == selected);
        selected = tracks.Length == 0 ? -1 : tracks[(index + 1) % tracks.Length].Track;
        completed = false;
    }
    private void Stop()
    {
        ++generation;
        cancellation?.Cancel();
        cancellation = null;
        running = false;
    }
    private void Start()
    {
        if (!tracks.Any(t => t.Track == selected))
        {
            failed = true;
            status = selected == -1 ? "Music unavailable." : "Music track " + selected + " is unavailable.";
            return;
        }
        var lifetime = cancellation = new CancellationTokenSource();
        running = true;
        status = "Playing “" + tracks.First(t => t.Track == selected).Title + "”…";
        playing = Replace(playing, selected, generation, lifetime, play);
    }
    private async Task Replace(Task previous, int track, int expected, CancellationTokenSource lifetime, Func<int, CancellationToken, Task<MediaResult>> start)
    {
        MediaResult result = MediaResult.Cancelled;
        string? diagnostic = null;
        try
        {
            await previous.ConfigureAwait(false);
            lifetime.Token.ThrowIfCancellationRequested();
            result = await start(track, lifetime.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
        catch (Exception error) { diagnostic = "Music unavailable: " + error.Message; }
        finally
        {
            lock (sync)
            {
                if (generation == expected && !disposed)
                {
                    running = false;
                    completed = result == MediaResult.Completed && diagnostic is null;
                    failed = !completed;
                    status = diagnostic ?? "Music " + result.ToString().ToLowerInvariant() + ".";
                }
                if (ReferenceEquals(cancellation, lifetime))
                { cancellation = null; }
                lifetime.Dispose();
            }
        }
    }
    public void Dispose()
    {
        lock (sync)
        {
            if (disposed)
            { return; }
            disposed = true;
            Stop();
        }
    }
}
