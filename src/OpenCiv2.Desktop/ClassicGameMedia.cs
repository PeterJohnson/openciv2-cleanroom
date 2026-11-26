using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;

internal sealed class ClassicGameMedia(ClassicStorage storage, string scenario, string home) : IScenarioMedia, IDisposable
{
    private readonly NativeAudio audio = new();
    private readonly CancellationTokenSource cancellation = new();
    public string ScenarioDirectory => scenario;
    public string HomeDirectory => home;
    public bool WaveExists(string path) => storage.Exists(storage.Working, path);
    public void PlayWave(string path)
    {
        using var input = storage.OpenReadStream(storage.Working, path, out _)
            ?? throw new IOException("Selected wave is unavailable");
        if (input.Length > 64 * 1024 * 1024)
        { throw new InvalidDataException("Wave exceeds the desktop media limit"); }
        using var bytes = new MemoryStream();
        input.CopyTo(bytes);
        _ = audio.PlayAsync(new(path, Path.GetFileName(path), WaveAudio.Decode(bytes.ToArray())), cancellation.Token);
    }
    public int CdTrackCount() => 0; // This host has no CD drive provider.
    public void CloseCd() { }
    public void PlayCdTrack(int track, bool forced) => throw new NotSupportedException("No CD drive provider");
    public void Dispose() { cancellation.Cancel(); cancellation.Dispose(); }
}
