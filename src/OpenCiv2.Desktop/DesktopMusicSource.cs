using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Formats;
using OpenCiv2.IO.Native;

/// <summary>Snapshot the owner's playlist, opening only the requested track at playback.</summary>
internal sealed class DesktopMusicSource
{
    private readonly bool classic;
    private readonly ClassicStorage? installation;
    private readonly Dictionary<int, string> paths = [];
    internal (int Track, string Title)[] Tracks { get; }

    internal DesktopMusicSource(DesktopBase choice)
    {
        var catalog = DesktopStockMedia.Catalog?.Entries.Where(e => e.Kind == "music" && e.Track.HasValue) ?? [];
        classic = choice.Mode == ContentMode.Classic;
        if (!classic)
        {
            Tracks = catalog.Select(e => (e.Track!.Value, e.Title)).ToArray();
            return;
        }

        Tracks = [];
        if (!GraphicsPreferences.IsInstallation(choice.Directory))
        { return; }
        try
        {
            installation = new ClassicStorage(choice.Directory);
            foreach (var entry in catalog)
            {
                string path = entry.ClassicPath;
                if (!installation.Exists(installation.Working, path))
                {
                    path = Path.ChangeExtension(path, ".ogg");
                    if (!installation.Exists(installation.Working, path))
                    { continue; }
                }
                paths.Add(entry.Track!.Value, path);
            }
            Tracks = paths.Keys.Select(track => (track, $"Classic track {track}")).ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        { paths.Clear(); }
    }

    internal Task<MediaResult> Play(int track, IPresentationMedia output, CancellationToken token)
    {
        if (!classic)
        { return DesktopStockMedia.PlayTrack(track, output, token); }
        if (installation is null || !paths.TryGetValue(track, out string? path))
        { return Task.FromResult(MediaResult.Unavailable); }
        return Task.Run(async () =>
        {
            byte[] bytes;
            using (var input = installation.OpenReadStream(installation.Working, path, out _))
            {
                if (input is null || input.Length is <= 0 or > 32 * 1024 * 1024)
                { return MediaResult.Unavailable; }
                bytes = new byte[checked((int)input.Length)];
                await input.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
            }
            token.ThrowIfCancellationRequested();
            var audio = DesktopStockMedia.Decoder is { } decoder
                ? await decoder.DecodeAudioAsync(bytes, token).ConfigureAwait(false)
                : WaveAudio.Decode(bytes);
            token.ThrowIfCancellationRequested();
            return await output.PlayAsync(new($"classic.track{track:D2}", $"Classic track {track}", audio), token).ConfigureAwait(false);
        }, token);
    }
}
