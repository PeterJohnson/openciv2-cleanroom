using System.Diagnostics;
using System.Text.Json;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;

internal static class DesktopMediaChecks
{
    internal static async Task Run(string root, string output)
    {
        root = Path.GetFullPath(root);
        var decoder = new NativeVideoDecoder(Path.Combine(AppContext.BaseDirectory, "video/ffmpeg"), Path.Combine(AppContext.BaseDirectory, "video/ffprobe"));
        var stock = StockMedia.Load(name => File.OpenRead(Path.Combine(root, name)));
        Require(stock.Entries.Count == 91, "complete stock selection");
        try
        {
            _ = StockMedia.Load(name => name == "LICENSE-media" ? new MemoryStream(new byte[1080]) : File.OpenRead(Path.Combine(root, name)));
            throw new InvalidOperationException("Changed notice was admitted");
        }
        catch (InvalidDataException) { }
        int decoded = 0; double longest = 0;
        foreach (var item in stock.Entries.Where(e => e.Kind is "sound" or "music"))
        {
            var pcm = await decoder.DecodeAudioAsync(item.Bytes.ToArray());
            Require(pcm.Frames > 0 && pcm.Channels == (item.Kind == "sound" ? 1 : 2), item.Id);
            longest = Math.Max(longest, pcm.DurationSeconds); ++decoded;
        }
        Require(longest > 270, "complete longest track beyond old PCM bound");
        var movies = new List<object>();
        var player = new WebpVideoPlayer(new SilentMedia());
        // Independently authored lossless 4x4 red/green/blue frames, 80/130/90 ms.
        byte[] synthetic = Convert.FromBase64String("UklGRrQAAABXRUJQVlA4WAoAAAACAAAAAwAAAwAAQU5JTQYAAAAAAAAAAABBTk1GKAAAAAAAAAAAAAMAAAMAAFAAAAJWUDhMDwAAAC8DwAAABxD9j/4HIqL/AQBBTk1GKAAAAAAAAAAAAAMAAAMAAIIAAABWUDhMDwAAAC8DwAAAB9D/iP4HIqL/AQBBTk1GKAAAAAAAAAAAAAMAAAMAAFoAAABWUDhMDwAAAC8DwAAABxDR//4HIqL/AQA=");
        int syntheticFrames = 0;
        var syntheticClock = Stopwatch.StartNew();
        var syntheticResult = await player.PlayAsync(new("synthetic", "Literal caption", synthetic, 1, 2), (pixels, _) =>
        {
            Require(pixels.Width == 4 && pixels.Height == 4, "synthetic dimensions");
            for (int i = 0; i < 16; ++i)
            {
                Require(pixels.Bgra[i * 4] == (syntheticFrames == 0 ? 0 : 255), "blue channel");
                Require(pixels.Bgra[i * 4 + 1] == (syntheticFrames == 0 ? 255 : 0), "green channel");
                Require(pixels.Bgra[i * 4 + 2] == 0 && pixels.Bgra[i * 4 + 3] == 255, "red/alpha channels");
            }
            ++syntheticFrames; return Task.CompletedTask;
        });
        Require(syntheticResult.Result == MediaResult.Completed && syntheticFrames == 2 && syntheticClock.ElapsedMilliseconds >= 220,
            "synthetic closed range, composed pixels and variable timing");
        var callbackFailure = await player.PlayAsync(new("failure", "", synthetic, 0, 0), (_, _) => throw new InvalidOperationException("Host callback failed"));
        Require(callbackFailure.Result == MediaResult.Unavailable, "callback failure releases playback");
        var capturedAudio = new CapturedAudio();
        var soundtrack = new PcmAudio(8000, 1, Enumerable.Range(0, 2400).Select(i => i / 4096f).ToArray());
        var withAudio = await new WebpVideoPlayer(capturedAudio).PlayAsync(new("synthetic.audio", "Caption", synthetic, 1, 2, soundtrack), (_, _) => Task.CompletedTask);
        Require(withAudio.Result == MediaResult.Completed && capturedAudio.Request?.Identity == "synthetic.audio"
            && capturedAudio.Request.Audio is { Frames: 1760 } segment && segment.Samples[0] == 640f / 4096 && segment.Samples[^1] == 2399f / 4096,
            "sidecar audio keeps exact selected sample boundaries and identity");
        foreach (var item in stock.Entries.Where(e => e.Kind == "video"))
        {
            int frames = 0, width = 0, height = 0;
            var pcm = item.Audio is null ? null : await decoder.DecodeAudioAsync(item.Audio.ToArray());
            var clock = Stopwatch.StartNew();
            var result = await player.PlayAsync(new(item.Id, item.Title, item.Bytes.ToArray(), 0, null, pcm), (pixels, _) =>
            {
                ++frames; width = pixels.Width; height = pixels.Height;
                Require(pixels.Bgra.Length == width * height * 4, "owned BGRA extent");
                return Task.CompletedTask;
            });
            Require(result.Result == MediaResult.Completed, result.Diagnostic ?? item.Id);
            Require(frames == (item.Id == "wonder.pyramids" ? 165 : 180), "all movie frames");
            Require(clock.Elapsed.TotalSeconds >= (item.Id == "wonder.pyramids" ? 11 : 14.9), "authored frame timing");
            movies.Add(new { item.Id, frames, width, height, seconds = clock.Elapsed.TotalSeconds, result.Diagnostic });
        }
        var herald = stock.Entries.Single(e => e.Id == "herald.russians");
        int selected = 0;
        var range = await player.PlayAsync(new(herald.Id, "Greeting tail", herald.Bytes.ToArray(), 34, 35), (_, _) => { ++selected; return Task.CompletedTask; });
        Require(range.Result == MediaResult.Completed && selected == 2, "closed WebP range");
        var bad = await player.PlayAsync(new(herald.Id, "Invalid", herald.Bytes.ToArray(), 5, 2), (_, _) => Task.CompletedTask);
        Require(bad.Result == MediaResult.Unavailable, "reversed range rejected");
        using (var cancel = new CancellationTokenSource())
        {
            selected = 0;
            var result = await player.PlayAsync(new(herald.Id, "Cancel", herald.Bytes.ToArray(), 0, null), (_, _) =>
            { ++selected; cancel.Cancel(); return Task.CompletedTask; }, cancel.Token);
            Require(result.Result == MediaResult.Cancelled && selected == 1, "cancellation prevents late WebP frames");
        }
        // Exercise actual captured fallback and explicit custom precedence, then remove sources.
        DesktopStockMedia.Configure(root, decoder);
        var directory = Directory.CreateTempSubdirectory("oc2-stock-media-");
        try
        {
            string home = directory.FullName, custom = Path.Combine(home, "scenario");
            Directory.CreateDirectory(Path.Combine(custom, "SOUND"));
            var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new EventCollection(), custom, home)
                .CaptureAdditionalWaves(["MENUOK.WAV", "UNKNOWN.WAV"]);
            var selectedResources = DesktopStockMedia.AddStockWaves(resources);
            Require(!selectedResources.WaveExists(custom + "\\SOUND\\MENUOK.WAV"), "missing scenario is not invented");
            var wave = selectedResources.ReadWave(home + "\\SOUND\\MENUOK.WAV")!;
            Require(WaveAudio.Decode(wave.ToArray()).Frames > 0, "free sound captured as standard PCM WAV");
            Require(!selectedResources.WaveExists(home + "\\SOUND\\UNKNOWN.WAV"), "no unrelated substitution");
            File.WriteAllBytes(Path.Combine(custom, "SOUND/MENUOK.WAV"), []);
            var authored = DesktopStockMedia.Capture(new(home), new(home, home, home), "GAME", new EventCollection(), custom, home)
                .CaptureAdditionalWaves(["MENUOK.WAV"]);
            authored = DesktopStockMedia.AddStockWaves(authored);
            Require(authored.ReadWave(custom + "\\SOUND\\MENUOK.WAV") is { Count: 0 }, "empty authored override retained");
            byte[] saved = ClassicGameplayResourcesCodec.Encode(selectedResources);
            directory.Delete(true);
            var restored = ClassicGameplayResourcesCodec.Decode(saved);
            Require(restored.ReadWave(home + "\\SOUND\\MENUOK.WAV")!.SequenceEqual(wave), "source-free captured fallback");
            Require(!resources.WaveExists(home + "\\SOUND\\MENUOK.WAV"), "previous absence remains immutable");
            var later = DesktopStockMedia.CaptureAdditional(resources, ["SELL.WAV"]);
            Require(!later.WaveExists(home + "\\SOUND\\MENUOK.WAV"), "editor acquisition does not reinterpret old absence");
            Require(later.WaveExists(home + "\\SOUND\\SELL.WAV"), "new editor sound gets stock fallback");
        }
        finally { if (directory.Exists) { directory.Delete(true); } }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        File.WriteAllText(output, JsonSerializer.Serialize(new
        {
            passed = true,
            decodedAudio = decoded,
            longestSeconds = longest,
            movies,
            evidence = "Pinned replacement media decode/playback; silent audio, no speaker or original-game claim."
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("Free media checks passed: " + output);
    }
    private static void Require(bool passed, string message) { if (!passed) { throw new InvalidDataException(message); } }
    private sealed class CapturedAudio : IPresentationMedia
    {
        internal MediaRequest? Request;
        public Task<MediaResult> PlayAsync(MediaRequest request, CancellationToken cancellation = default)
        { Request = request; return Task.FromResult(MediaResult.Completed); }
    }
}
