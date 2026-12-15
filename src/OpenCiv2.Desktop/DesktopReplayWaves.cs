using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;

internal sealed record DesktopReplayWave(string Working, string Path, byte[]? Bytes);

/// <summary>First-observed classic wave inputs, from native lookups or captured resource publications.
/// A capture failure preserves live behavior and invalidates export.</summary>
internal sealed class DesktopReplayWaves(ClassicStorage? storage = null)
{
    internal const int MaximumBytes = 64 * 1024 * 1024;
    private readonly Dictionary<(string, string), DesktopReplayWave> waves = [];
    private long bytes;
    public bool Valid { get; private set; } = true;
    public bool Exists(string path)
    {
        if (storage is null)
        { throw new InvalidOperationException("This wave capture has no native lookup provider"); }
        var key = (storage.Working, path);
        if (waves.TryGetValue(key, out var existing))
        { return existing.Bytes is not null; }
        bool exists = storage.Exists(storage.Working, path);
        if (!Valid)
        { return exists; }
        try
        {
            if (waves.Count == 128 || path.Length > 32768 || storage.Working.Length > 32768)
            { throw new InvalidDataException("Wave capture lookup budget exceeded"); }
            byte[]? data = null;
            if (exists)
            {
                using var stream = storage.OpenReadStream(storage.Working, path, out _) ?? throw new IOException("Selected wave could not be captured");
                if (stream.Length > MaximumBytes || bytes + stream.Length > MaximumBytes)
                { throw new InvalidDataException("Wave capture byte budget exceeded"); }
                data = new byte[(int)stream.Length];
                stream.ReadExactly(data);
                if (stream.ReadByte() != -1)
                { throw new IOException("Wave changed during capture"); }
            }
            waves.Add(key, new(key.Working, path, data));
            bytes += data?.Length ?? 0;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { Valid = false; }
        return exists;
    }
    /// <summary>Retain first bytes and first absences. Later successful sound edits belong to
    /// their replay input, not to the initial media environment. Never consult the filesystem.</summary>
    public void RetainInputs(ClassicGameplayResources resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        if (!Valid)
        { return; }
        foreach (var wave in resources.Waves)
        {
            var key = (resources.Working, wave.Path);
            if (waves.ContainsKey(key))
            { continue; }
            if (waves.Count == 128 || wave.Path.Length > 32768 || resources.Working.Length > 32768
                || bytes + (wave.Bytes?.Count ?? 0) > MaximumBytes)
            { Valid = false; return; }
            waves.Add(key, new(key.Working, wave.Path, wave.Bytes?.ToArray()));
            bytes += wave.Bytes?.Count ?? 0;
        }
    }
    public byte[]? TryRead(string path) => storage is not null && waves.TryGetValue((storage.Working, path), out var wave) ? wave.Bytes : null;
    public DesktopReplayWave[] Capture()
    {
        if (!Valid)
        { throw new InvalidOperationException("Wave recording is incomplete"); }
        return waves.Values.OrderBy(w => w.Working, StringComparer.Ordinal).ThenBy(w => w.Path, StringComparer.Ordinal)
            .Select(w => w with { Bytes = w.Bytes is null ? null : (byte[])w.Bytes.Clone() }).ToArray();
    }
}

internal sealed class DesktopCapturedMedia(string working, string scenario, string home, DesktopReplayWave[] waves, Func<string>? scenarioDirectory = null) : IScenarioMedia
{
    public string ScenarioDirectory => scenarioDirectory?.Invoke() ?? scenario;
    public string HomeDirectory => home;
    private readonly Dictionary<(string, string), byte[]?> files = waves.ToDictionary(w => (w.Working, w.Path), w => w.Bytes);
    private byte[]? Find(string path) => files.TryGetValue((working, path), out var bytes) ? bytes
        : throw new InvalidDataException("Replay requested an uncaptured wave lookup");
    public bool WaveExists(string path) => Find(path) is not null;
    internal void Publish(OwnedList<string> paths, OwnedList<byte> wave)
    {
        foreach (string path in paths)
        { _ = Find(path); }
        byte[] bytes = wave.ToArray();
        foreach (string path in paths)
        { files[(working, path)] = bytes; }
    }
    internal PcmAudio DecodeWave(string path) => WaveAudio.Decode(Find(path) ?? throw new IOException("Selected wave is unavailable"));
    public void PlayWave(string path)
    {
        try
        { _ = DecodeWave(path); }
        catch (InvalidDataException) { /* Match silent playback of malformed captured audio. */ }
    }
    public static void PlayNativeWave(ResolvedResource resource)
    {
        if (resource.Kind != ResourceKind.Audio || resource.File.Bytes.Count > DesktopReplayWaves.MaximumBytes)
        { throw new InvalidDataException("Invalid or oversized native wave resource"); }
        try
        { _ = WaveAudio.Decode(resource.File.Bytes.ToArray()); }
        catch (InvalidDataException) { /* No fallback for malformed declarations. */ }
    }
    public int CdTrackCount() => 0;
    public void CloseCd() { }
    public void PlayCdTrack(int track, bool forced) => throw new NotSupportedException("No CD drive provider");
}

/// <summary>Native alias resolution is a captured external input. The ordered publication
/// list supplies no filesystem authority and must match successful engine sound outputs.</summary>
internal sealed class DesktopSoundReplay(DesktopSoundPublication[] publications)
{
    internal DesktopSoundReplay(DesktopNativeEnvironment environment) : this(environment.SoundPublications) { }
    private int next;
    internal void Apply(DesktopCapturedMedia media, UnitSoundPublication output)
    {
        if (next == publications.Length || publications[next].Destination != output.Destination)
        { throw new InvalidDataException("Unrecorded desktop sound publication"); }
        var publication = publications[next++];
        media.Publish(publication.Paths, output.Wave);
    }
    internal void Complete()
    {
        if (next != publications.Length)
        { throw new InvalidDataException("Unused desktop sound publication"); }
    }
}
