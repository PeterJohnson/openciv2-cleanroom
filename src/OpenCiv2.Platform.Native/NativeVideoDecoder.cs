using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using OpenCiv2.Base;

namespace OpenCiv2.Platform.Native;

public sealed record NativeVideoDescription(string Identity, string Caption, int Width, int Height,
    int RateNumerator, int RateDenominator, int StartFrame, int EndFrame)
{
    public double FrameSeconds => (double)RateDenominator / RateNumerator;
    public double DurationSeconds => (EndFrame - StartFrame + 1) * FrameSeconds;
}

/// <summary>One owned, top-down BGRA frame. Position is relative to the admitted clip.</summary>
public sealed record NativeVideoFrame(int SourceFrame, TimeSpan Position, byte[] Bgra);

/// <summary>P10 original-file input and §§7,9–10: independent AVI decoding, with no
/// device, presentation clock or game callbacks. The trusted host supplies decoder paths.</summary>
public sealed partial class NativeVideoDecoder
{
    public const int MaximumEncodedBytes = 128 * 1024 * 1024;
    private readonly string ffmpeg, ffprobe;

    public NativeVideoDecoder(string ffmpeg, string ffprobe)
    {
        if (!Path.IsPathFullyQualified(ffmpeg) || !Path.IsPathFullyQualified(ffprobe))
        { throw new ArgumentException("Video tools require explicit absolute executable paths."); }
        this.ffmpeg = ffmpeg;
        this.ffprobe = ffprobe;
    }

    /// <summary>Decode a closed frame range (or the whole movie when endFrame is null).
    /// Prepare receives owned PCM before any frames; frame callbacks are awaited in order
    /// and may pace playback. Callbacks must honor cancellation. Exceptions never imply
    /// completion. Cancelling or failing reaps the child and removes captured input.</summary>
    public async Task DecodeAsync(string identity, string caption, ReadOnlyMemory<byte> encoded,
        int startFrame, int? endFrame,
        Func<NativeVideoDescription, PcmAudio?, CancellationToken, Task> prepare,
        Func<NativeVideoFrame, CancellationToken, Task> frame, CancellationToken cancellation = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(identity);
        ArgumentNullException.ThrowIfNull(caption);
        ArgumentNullException.ThrowIfNull(prepare);
        ArgumentNullException.ThrowIfNull(frame);
        cancellation.ThrowIfCancellationRequested();
        if (encoded.Length is < 12 or > MaximumEncodedBytes || !encoded.Span[..4].SequenceEqual("RIFF"u8)
            || !encoded.Span.Slice(8, 4).SequenceEqual("AVI "u8))
        { throw new InvalidDataException("Video requires a bounded RIFF AVI file."); }
        if (startFrame < 0 || endFrame is { } end && end < startFrame)
        { throw new InvalidDataException("Video frame range is negative or reversed."); }
        // Capture caller-owned bytes before the first asynchronous yield.
        byte[] owned = encoded.ToArray();
        var directory = Directory.CreateTempSubdirectory("oc2-video-");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var token = deadline.Token;
        try
        {
            string input = Path.Combine(directory.FullName, "input.avi");
            await File.WriteAllBytesAsync(input, owned, token).ConfigureAwait(false);
            byte[] metadata = await Run(ffprobe, ["-v", "error", "-max_alloc", "67108864", "-protocol_whitelist", "file",
                "-f", "avi", "-show_entries", "format=format_name:stream=codec_type,width,height,r_frame_rate,avg_frame_rate,nb_frames,start_time,sample_rate,channels",
                "-of", "json", input], (output, ct) => Capture(output, 65536, ct), token).ConfigureAwait(false);
            using var document = JsonDocument.Parse(metadata);
            var streams = document.RootElement.GetProperty("streams").EnumerateArray().ToArray();
            if (document.RootElement.GetProperty("format").GetProperty("format_name").GetString() != "avi"
                || streams.Length is < 1 or > 2 || streams.Count(s => Text(s, "codec_type") == "video") != 1
                || streams.Any(s => Text(s, "codec_type") is not ("video" or "audio"))
                || streams.Any(s => !double.TryParse(Text(s, "start_time"), CultureInfo.InvariantCulture, out double time) || time != 0))
            { throw new InvalidDataException("Video profile requires one AVI video stream and optional audio, starting at zero."); }
            var video = streams.Single(s => Text(s, "codec_type") == "video");
            int width = video.GetProperty("width").GetInt32(), height = video.GetProperty("height").GetInt32();
            var rate = (Text(video, "r_frame_rate") ?? "").Split('/');
            if (width is < 1 or > 1920 || height is < 1 or > 1080 || rate.Length != 2
                || !int.TryParse(rate[0], out int numerator) || !int.TryParse(rate[1], out int denominator)
                || numerator <= 0 || denominator <= 0 || (double)numerator / denominator is < 1 or > 120
                || Text(video, "avg_frame_rate") != Text(video, "r_frame_rate")
                || !int.TryParse(Text(video, "nb_frames"), out int total) || total <= 0)
            { throw new InvalidDataException("Unsupported AVI dimensions, frame count or fixed frame rate."); }
            int last = endFrame ?? total - 1;
            if (startFrame >= total || last >= total)
            { throw new InvalidDataException("Video range extends beyond the authored stream."); }
            var description = new NativeVideoDescription(identity, caption, width, height, numerator, denominator, startFrame, last);
            if (description.DurationSeconds > 600)
            { throw new InvalidDataException("Video clip exceeds ten minutes."); }
            PcmAudio? audio = null;
            if (streams.SingleOrDefault(s => Text(s, "codec_type") == "audio") is { ValueKind: JsonValueKind.Object } sound)
            {
                int channels = sound.GetProperty("channels").GetInt32();
                if (!int.TryParse(Text(sound, "sample_rate"), out int sampleRate) || sampleRate is < 8000 or > 192000
                    || channels is < 1 or > 2 || Math.Ceiling(description.DurationSeconds * sampleRate) * channels > PcmAudio.MaximumSamples)
                { throw new InvalidDataException("AVI audio exceeds the PCM profile."); }
                // Include sample positions >= the first frame time and < the time
                // following the last frame, without decimal timestamp rounding.
                long SampleAt(int position) => (long)decimal.Ceiling((decimal)position * denominator * sampleRate / numerator);
                string trim = FormattableString.Invariant($"atrim=start_sample={SampleAt(startFrame)}:end_sample={SampleAt(last + 1)},asetpts=PTS-STARTPTS");
                byte[] pcm = await Run(ffmpeg, Input(input).Concat(["-map", "0:a:0", "-vn", "-af", trim,
                    "-c:a", "pcm_f32le", "-f", "f32le", "pipe:1"]), (output, ct) => Capture(output, PcmAudio.MaximumSamples * 4, ct), token).ConfigureAwait(false);
                if (pcm.Length % (channels * 4) != 0)
                { throw new InvalidDataException("AVI audio ends inside a sample frame."); }
                if (pcm.Length > 0)
                {
                    float[] samples = new float[pcm.Length / 4];
                    for (int i = 0; i < samples.Length; ++i)
                    { samples[i] = Math.Clamp(BinaryPrimitives.ReadSingleLittleEndian(pcm.AsSpan(i * 4)), -1, 1); }
                    audio = new(sampleRate, channels, samples);
                }
            }
            deadline.CancelAfter(TimeSpan.FromSeconds(description.DurationSeconds + 60));
            await prepare(description, audio, token).ConfigureAwait(false);
            await Run(ffmpeg, Input(input).Concat(["-map", "0:v:0", "-an", "-vf",
                FormattableString.Invariant($"trim=start_frame={startFrame}:end_frame={last + 1},setpts=PTS-STARTPTS"),
                "-fps_mode", "passthrough", "-pix_fmt", "bgra", "-c:v", "rawvideo", "-threads:v", "1", "-f", "rawvideo", "pipe:1"]),
                async (output, ct) =>
                {
                    for (int i = startFrame; i <= last; ++i)
                    {
                        byte[] pixels = new byte[width * height * 4];
                        await output.ReadExactlyAsync(pixels, ct).ConfigureAwait(false);
                        await frame(new(i, TimeSpan.FromSeconds((i - startFrame) * description.FrameSeconds), pixels), ct).ConfigureAwait(false);
                    }
                    if (await output.ReadAsync(new byte[1], ct).ConfigureAwait(false) != 0)
                    { throw new InvalidDataException("AVI decoder returned unexpected extra frames."); }
                    return true;
                }, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellation.IsCancellationRequested)
        { throw new TimeoutException("Video decoding exceeded its preparation or playback deadline."); }
        finally { directory.Delete(true); }
    }

    private static string? Text(JsonElement element, string name) => element.TryGetProperty(name, out var value) ? value.GetString() : null;
    private static string[] Input(string path) => ["-v", "error", "-nostdin", "-xerror", "-max_alloc", "67108864",
        "-threads", "1", "-filter_threads", "1", "-protocol_whitelist", "file,pipe", "-f", "avi", "-i", path];
}
