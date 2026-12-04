using System.Diagnostics;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

/// <summary>P10 free-media profile. Independently authored PCM tone encoded by a fixture
/// tool; the pinned provider performs all decoding. No stock or original files required.</summary>
public sealed class NativeVorbisTests
{
    public static bool Enabled => NativeVideoTests.VideoEnabled;
    private static NativeVideoDecoder Decoder() => new(
        Environment.GetEnvironmentVariable("OC2_TEST_FFMPEG") ?? "/usr/bin/ffmpeg",
        Environment.GetEnvironmentVariable("OC2_TEST_FFPROBE") ?? "/usr/bin/ffprobe");

    [Fact]
    public async Task Invalid_audio_and_cancellation_do_not_need_a_provider()
    {
        var decoder = new NativeVideoDecoder(Path.GetFullPath("absent-ffmpeg"), Path.GetFullPath("absent-ffprobe"));
        await Assert.ThrowsAsync<InvalidDataException>(() => decoder.DecodeAudioAsync(new byte[20], TestContext.Current.CancellationToken));
        using var cancel = new CancellationTokenSource(); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => decoder.DecodeAudioAsync("OggS"u8.ToArray(), cancel.Token));
    }

    [Fact(Skip = "Enable the pinned native video/audio provider tests.", SkipUnless = nameof(Enabled))]
    public async Task Vorbis_preserves_channels_rate_duration_and_owned_input()
    {
        var directory = Directory.CreateTempSubdirectory("oc2-vorbis-fixture-");
        try
        {
            string raw = Path.Combine(directory.FullName, "tone.raw"), file = Path.Combine(directory.FullName, "tone.ogg");
            using (var writer = new BinaryWriter(File.Create(raw)))
            {
                for (int i = 0; i < 48000; ++i)
                {
                    writer.Write((float)(.25 * Math.Sin(2 * Math.PI * 440 * i / 48000)));
                    writer.Write((float)(.125 * Math.Sin(2 * Math.PI * 880 * i / 48000)));
                }
            }
            var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("OC2_TEST_VIDEO_FIXTURE_FFMPEG") ?? "/usr/bin/ffmpeg")
            { UseShellExecute = false, RedirectStandardError = true };
            foreach (string arg in new[] { "-v", "error", "-nostdin", "-f", "f32le", "-ar", "48000", "-ac", "2", "-i", raw, "-c:a", "libvorbis", "-q:a", "5", file })
            { info.ArgumentList.Add(arg); }
            using var process = Process.Start(info)!;
            string error = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.True(process.ExitCode == 0, error);
            byte[] bytes = await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken);
            var task = Decoder().DecodeAudioAsync(bytes, TestContext.Current.CancellationToken);
            Array.Clear(bytes);
            var audio = await task;
            Assert.Equal(48000, audio.SampleRate); Assert.Equal(2, audio.Channels);
            Assert.InRange(audio.DurationSeconds, .99, 1.01);
            double left = 0, right = 0;
            for (int i = 4800; i < audio.Frames - 4800; ++i)
            { left += audio.Samples[i * 2] * audio.Samples[i * 2]; right += audio.Samples[i * 2 + 1] * audio.Samples[i * 2 + 1]; }
            Assert.InRange(left / right, 3.8, 4.2);
            await Assert.ThrowsAsync<InvalidDataException>(() => Decoder().DecodeAudioAsync("OggSbroken"u8.ToArray(), TestContext.Current.CancellationToken));
        }
        finally { directory.Delete(true); }
    }
}
