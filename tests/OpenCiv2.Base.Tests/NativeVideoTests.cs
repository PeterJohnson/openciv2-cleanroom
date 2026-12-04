using System.Diagnostics;
using OpenCiv2.Base;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

/// <summary>P10 original-file contract and §§7,9–10. Synthetic authored inputs and
/// independent pixel/sample expectations; not original-game observations.</summary>
public sealed class NativeVideoTests
{
    public static bool VideoEnabled => Environment.GetEnvironmentVariable("OC2_TEST_NATIVE_VIDEO") == "1";
    private static string Encoder => Environment.GetEnvironmentVariable("OC2_TEST_FFMPEG") ?? "/usr/bin/ffmpeg";
    private static string Probe => Environment.GetEnvironmentVariable("OC2_TEST_FFPROBE") ?? "/usr/bin/ffprobe";
    private static Task Prepare(NativeVideoDescription _, PcmAudio? __, CancellationToken ___) => Task.CompletedTask;
    private static Task Frame(NativeVideoFrame _, CancellationToken __) => Task.CompletedTask;

    [Fact]
    public async Task Admission_rejects_bad_ranges_and_containers_before_starting_tools()
    {
        Assert.Throws<ArgumentException>(() => new NativeVideoDecoder("ffmpeg", "ffprobe"));
        var decoder = new NativeVideoDecoder(Path.GetFullPath("missing-ffmpeg"), Path.GetFullPath("missing-ffprobe"));
        byte[] header = "RIFF\0\0\0\0AVI "u8.ToArray();
        await Assert.ThrowsAsync<InvalidDataException>(() => decoder.DecodeAsync("clip", "Caption", new byte[12], 0, null, Prepare, Frame, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => decoder.DecodeAsync("clip", "Caption", header, -1, null, Prepare, Frame, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => decoder.DecodeAsync("clip", "Caption", header, 3, 2, Prepare, Frame, TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => decoder.DecodeAsync("clip", "Caption", header, 0, null, Prepare, Frame, cancellation.Token));
    }

    [Theory(Skip = "Run with OC2_TEST_NATIVE_VIDEO=1 and explicit FFmpeg tools.", SkipUnless = nameof(VideoEnabled))]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Closed_range_preserves_frame_identity_pixels_and_audio(bool compressed, bool sound)
    {
        byte[] input = await Fixture(compressed, sound);
        var decoder = new NativeVideoDecoder(Encoder, Probe);
        var frames = new List<NativeVideoFrame>(); bool prepared = false;
        await decoder.DecodeAsync("authored/clip", "Literal %caption", input, 1, 2, (description, audio, _) =>
        {
            Assert.Equal("authored/clip", description.Identity); Assert.Equal("Literal %caption", description.Caption);
            Assert.Equal(16, description.Width); Assert.Equal(16, description.Height);
            Assert.Equal(.4, description.DurationSeconds, 8); Assert.Equal(.2, description.FrameSeconds, 8);
            if (sound)
            {
                Assert.NotNull(audio); Assert.Equal(8000, audio.SampleRate); Assert.Equal(1, audio.Channels);
                Assert.Equal(3200, audio.Frames);
                Assert.All(audio.Samples.ToArray()[..1600], value => Assert.Equal(.25f, value, 5));
                Assert.All(audio.Samples.ToArray()[1600..], value => Assert.Equal(-.25f, value, 5));
            }
            else Assert.Null(audio);
            prepared = true; return Task.CompletedTask;
        }, (frame, _) =>
        {
            Assert.True(prepared); frames.Add(frame); return Task.CompletedTask;
        }, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        Assert.Equal(2, frames.Count); Assert.Equal(1, frames[0].SourceFrame); Assert.Equal(2, frames[1].SourceFrame);
        Assert.Equal(TimeSpan.Zero, frames[0].Position); Assert.Equal(TimeSpan.FromSeconds(.2), frames[1].Position);
        for (int pixel = 0; pixel < 256; ++pixel)
        {
            Assert.InRange(frames[0].Bgra[pixel * 4 + 1], (byte)245, (byte)255); // Green.
            Assert.InRange(frames[0].Bgra[pixel * 4], (byte)0, (byte)10);
            Assert.InRange(frames[1].Bgra[pixel * 4], (byte)245, (byte)255); // Blue.
            Assert.InRange(frames[1].Bgra[pixel * 4 + 1], (byte)0, (byte)10);
            Assert.InRange(frames[0].Bgra[pixel * 4 + 2], (byte)0, (byte)10);
            Assert.InRange(frames[1].Bgra[pixel * 4 + 2], (byte)0, (byte)10);
            Assert.Equal(255, frames[0].Bgra[pixel * 4 + 3]); Assert.Equal(255, frames[1].Bgra[pixel * 4 + 3]);
        }
        Assert.NotSame(frames[0].Bgra, frames[1].Bgra);
    }

    [Fact(Skip = "Run with OC2_TEST_NATIVE_VIDEO=1 and explicit FFmpeg tools.", SkipUnless = nameof(VideoEnabled))]
    public async Task Cancellation_callback_failure_and_bad_input_release_the_decoder()
    {
        byte[] input = await Fixture(false, false);
        var decoder = new NativeVideoDecoder(Encoder, Probe);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        int count = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => decoder.DecodeAsync("cancel", "Caption", input, 0, null, Prepare, (_, _) =>
        { ++count; cancellation.Cancel(); return Task.CompletedTask; }, cancellation.Token));
        Assert.Equal(1, count);
        await Assert.ThrowsAsync<ApplicationException>(() => decoder.DecodeAsync("callback", "Caption", input, 0, null, Prepare,
            (_, _) => throw new ApplicationException("Host stopped playback"), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => decoder.DecodeAsync("past-end", "Caption", input, 0, 4, Prepare, Frame, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => decoder.DecodeAsync("broken", "Caption", input.AsMemory(0, 32), 0, null, Prepare, Frame, TestContext.Current.CancellationToken));
        count = 0;
        var restarted = decoder.DecodeAsync("restart", "Caption", input, 0, null, Prepare, (_, _) =>
        { ++count; return Task.CompletedTask; }, TestContext.Current.CancellationToken);
        Array.Clear(input); // The caller can release/reuse its buffer after invocation.
        await restarted;
        Assert.Equal(4, count);
    }

    [Fact(Skip = "Run with OC2_TEST_NATIVE_VIDEO=1 and explicit FFmpeg tools.", SkipUnless = nameof(VideoEnabled))]
    public async Task Fractional_video_rate_preserves_exact_audio_sample_boundaries()
    {
        byte[] input = await Fixture(false, true, "30000/1001", ramp: true);
        await new NativeVideoDecoder(Encoder, Probe).DecodeAsync("fractional", "Caption", input, 1, 2, (description, audio, _) =>
        {
            Assert.Equal(30000, description.RateNumerator); Assert.Equal(1001, description.RateDenominator);
            Assert.NotNull(audio); Assert.Equal(534, audio.Frames);
            // First sample >= 1001/30000 sec is 267. Last sample < 3003/30000 is 800.
            Assert.Equal(267f / 8192, audio.Samples[0]); Assert.Equal(800f / 8192, audio.Samples[^1]);
            return Task.CompletedTask;
        }, Frame, TestContext.Current.CancellationToken);
    }

    [Fact(Skip = "Run with OC2_TEST_NATIVE_VIDEO=1 and explicit FFmpeg tools.", SkipUnless = nameof(VideoEnabled))]
    public async Task Playback_paces_frames_and_reports_missing_audio_without_changing_completion()
    {
        var input = await Fixture(false, true);
        var player = new NativeVideoPlayer(new(Encoder, Probe), new SilentMedia());
        int frames = 0; var clock = Stopwatch.StartNew();
        var result = await player.PlayAsync(new("authored", "Caption", input, 1, 2), (_, _) =>
        { ++frames; return Task.CompletedTask; }, TestContext.Current.CancellationToken);
        Assert.Equal(MediaResult.Completed, result.Result); Assert.Contains("skipped", result.Diagnostic);
        Assert.Equal(2, frames); Assert.True(clock.Elapsed >= TimeSpan.FromSeconds(.4));
        var invalid = await player.PlayAsync(new("bad", "Caption", input, 2, 1), FramePixels, TestContext.Current.CancellationToken);
        Assert.Equal(MediaResult.Unavailable, invalid.Result); Assert.NotEmpty(invalid.Diagnostic!);
    }

    [Fact(Skip = "Run with OC2_TEST_NATIVE_VIDEO=1 and explicit FFmpeg tools.", SkipUnless = nameof(VideoEnabled))]
    public async Task Cancelled_playback_releases_the_next_request_without_delivering_late_frames()
    {
        var input = await Fixture(false, false);
        var player = new NativeVideoPlayer(new(Encoder, Probe), new SilentMedia());
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); int count = 0;
        var first = player.PlayAsync(new("first", "Caption", input, 0, 3), async (_, token) =>
        { ++count; entered.SetResult(); await Task.Delay(Timeout.Infinite, token); }, cancel.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        var next = player.PlayAsync(new("replacement", "Caption", input, 0, 0), FramePixels, TestContext.Current.CancellationToken);
        cancel.Cancel();
        Assert.Equal(MediaResult.Cancelled, (await first).Result);
        Assert.Equal(MediaResult.Completed, (await next).Result); Assert.Equal(1, count);
    }
    private static Task FramePixels(VideoPixels _, CancellationToken __) => Task.CompletedTask;

    private static async Task<byte[]> Fixture(bool compressed, bool sound, string rate = "5", bool ramp = false)
    {
        var directory = Directory.CreateTempSubdirectory("oc2-video-fixture-");
        try
        {
            string video = Path.Combine(directory.FullName, "pixels.raw"), audio = Path.Combine(directory.FullName, "audio.raw"), movie = Path.Combine(directory.FullName, "movie.avi");
            byte[] pixels = new byte[4 * 16 * 16 * 3];
            for (int frame = 0; frame < 4; ++frame)
                for (int pixel = 0; pixel < 256; ++pixel)
                    for (int channel = 0; channel < 3; ++channel)
                        pixels[(frame * 256 + pixel) * 3 + channel] = frame == 3 || channel == 2 - frame ? (byte)255 : (byte)0;
            await File.WriteAllBytesAsync(video, pixels, TestContext.Current.CancellationToken);
            using (var output = new BinaryWriter(File.Create(audio)))
            {
                float[] values = [.125f, .25f, -.25f, -.125f];
                for (int i = 0; i < 6400; ++i) output.Write(ramp ? i / 8192f : values[i / 1600]);
            }
            var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("OC2_TEST_VIDEO_FIXTURE_FFMPEG") ?? Encoder)
            { UseShellExecute = false, RedirectStandardError = true };
            foreach (string value in new[] { "-v", "error", "-nostdin", "-f", "rawvideo", "-pixel_format", "bgr24", "-video_size", "16x16", "-framerate", rate, "-i", video }) info.ArgumentList.Add(value);
            if (sound)
                foreach (string value in new[] { "-f", "f32le", "-ar", "8000", "-ac", "1", "-i", audio, "-c:a", "pcm_s16le" }) info.ArgumentList.Add(value);
            foreach (string value in new[] { "-c:v", compressed ? "cinepak" : "rawvideo", "-threads", "1", movie }) info.ArgumentList.Add(value);
            using var process = Process.Start(info)!;
            string error = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.True(process.ExitCode == 0, error);
            return await File.ReadAllBytesAsync(movie, TestContext.Current.CancellationToken);
        }
        finally { directory.Delete(true); }
    }
}
