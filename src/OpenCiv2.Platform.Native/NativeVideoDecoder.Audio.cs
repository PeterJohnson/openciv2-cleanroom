using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using OpenCiv2.Base;
using OpenCiv2.Formats;

namespace OpenCiv2.Platform.Native;

public sealed partial class NativeVideoDecoder
{
    /// <summary>Independent bounded WAV/Vorbis decoding. The original PCM path remains unchanged.</summary>
    public async Task<PcmAudio> DecodeAudioAsync(ReadOnlyMemory<byte> encoded, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (!encoded.Span.StartsWith("OggS"u8))
        { return WaveAudio.Decode(encoded.Span); }
        if (encoded.Length > 32 * 1024 * 1024)
        { throw new InvalidDataException("Ogg audio exceeds its encoded byte limit."); }
        byte[] owned = encoded.ToArray();
        var directory = Directory.CreateTempSubdirectory("oc2-audio-");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var token = deadline.Token;
        try
        {
            string input = Path.Combine(directory.FullName, "input.ogg");
            await File.WriteAllBytesAsync(input, owned, token).ConfigureAwait(false);
            byte[] metadata = await Run(ffprobe, ["-v", "error", "-max_alloc", "67108864", "-protocol_whitelist", "file",
                "-f", "ogg", "-show_entries", "stream=codec_name,codec_type,sample_rate,channels,duration", "-of", "json", input],
                (output, ct) => Capture(output, 65536, ct), token).ConfigureAwait(false);
            using var document = JsonDocument.Parse(metadata);
            var streams = document.RootElement.GetProperty("streams").EnumerateArray().ToArray();
            if (streams.Length != 1 || Text(streams[0], "codec_type") != "audio" || Text(streams[0], "codec_name") != "vorbis")
            { throw new InvalidDataException("Ogg input requires one Vorbis audio stream."); }
            var stream = streams[0];
            int channels = stream.GetProperty("channels").GetInt32();
            if (!int.TryParse(Text(stream, "sample_rate"), out int rate) || rate is < 8000 or > 192000 || channels is < 1 or > 2
                || !double.TryParse(Text(stream, "duration"), CultureInfo.InvariantCulture, out double seconds)
                || !double.IsFinite(seconds) || seconds is <= 0 or > 600 || Math.Ceiling(seconds * rate) * channels > PcmAudio.MaximumSamples)
            { throw new InvalidDataException("Vorbis audio exceeds the PCM profile."); }
            byte[] pcm = await Run(ffmpeg, ["-v", "error", "-nostdin", "-xerror", "-max_alloc", "67108864", "-threads", "1",
                "-filter_threads", "1", "-protocol_whitelist", "file,pipe", "-f", "ogg", "-i", input,
                "-map", "0:a:0", "-vn", "-c:a", "pcm_f32le", "-f", "f32le", "pipe:1"],
                (output, ct) => Capture(output, Math.Min(PcmAudio.MaximumSamples, rate * channels * 600) * 4, ct), token).ConfigureAwait(false);
            if (pcm.Length == 0 || pcm.Length % (channels * 4) != 0)
            { throw new InvalidDataException("Invalid decoded Vorbis sample count."); }
            float[] samples = new float[pcm.Length / 4];
            for (int i = 0; i < samples.Length; ++i)
            { samples[i] = Math.Clamp(BinaryPrimitives.ReadSingleLittleEndian(pcm.AsSpan(i * 4)), -1, 1); }
            return new(rate, channels, samples);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        { throw new TimeoutException("Audio decoding exceeded its preparation deadline."); }
        finally { directory.Delete(true); }
    }
}
