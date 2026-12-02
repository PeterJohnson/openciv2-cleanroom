using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;

internal sealed class ClassicGameMedia(ClassicStorage storage, string scenario, string home,
    Func<string, bool>? capturedExists = null, Func<string, byte[]?>? capturedRead = null, Func<string>? scenarioDirectory = null) : IScenarioMedia, IDisposable
{
    private readonly NativeAudio audio = new();
    private readonly CancellationTokenSource cancellation = new();
    public string ScenarioDirectory => scenarioDirectory?.Invoke() ?? scenario;
    public string HomeDirectory => home;
    public bool WaveExists(string path) => capturedExists?.Invoke(path) ?? storage.Exists(storage.Working, path);
    public void PlayWave(string path)
    {
        if (capturedRead?.Invoke(path) is { } captured)
        {
            _ = audio.PlayAsync(new(path, Path.GetFileName(path), WaveAudio.Decode(captured)), cancellation.Token);
            return;
        }
        using var input = storage.OpenReadStream(storage.Working, path, out _)
            ?? throw new IOException("Selected wave is unavailable");
        if (input.Length > 64 * 1024 * 1024)
        { throw new InvalidDataException("Wave exceeds the desktop media limit"); }
        using var bytes = new MemoryStream();
        input.CopyTo(bytes);
        _ = audio.PlayAsync(new(path, Path.GetFileName(path), WaveAudio.Decode(bytes.ToArray())), cancellation.Token);
    }
    public void PlayNativeWave(ResolvedResource resource)
    {
        if (resource.Kind != ResourceKind.Audio || resource.File.Bytes.Count > 64 * 1024 * 1024)
        { throw new InvalidDataException("Invalid or oversized native wave resource"); }
        _ = audio.PlayAsync(new(resource.Id, resource.Id, WaveAudio.Decode(resource.File.Bytes.ToArray())), cancellation.Token);
    }
    // No logical music library is installed. Native media's unavailable-track policy is skip;
    // never map a logical identity to a guessed CD track or adjacent filename.
    public void PlayNativeTrack(int track) { }
    public int CdTrackCount() => 0; // This host has no CD drive provider.
    public void CloseCd() { }
    public void PlayCdTrack(int track, bool forced) => throw new NotSupportedException("No CD drive provider");
    public void Dispose() { cancellation.Cancel(); cancellation.Dispose(); }
}
