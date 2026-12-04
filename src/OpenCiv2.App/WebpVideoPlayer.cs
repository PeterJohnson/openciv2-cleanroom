using System.Diagnostics;
using System.Runtime.InteropServices;
using OpenCiv2.Base;
using SkiaSharp;

namespace OpenCiv2.App;

/// <summary>P10 animated WebP presentation. Skia owns frame composition; timestamps come
/// from the asset, including unequal frame durations. AVI remains with the classic provider.</summary>
public sealed class WebpVideoPlayer(IPresentationMedia audio, IPresentationVideo? classic = null) : IPresentationVideo
{
    private readonly SemaphoreSlim gate = new(1);
    public Task<VideoPlaybackResult> PlayAsync(VideoRequest request, Func<VideoPixels, CancellationToken, Task> frame,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(frame);
        if (cancellation.IsCancellationRequested)
        { return Task.FromResult(new VideoPlaybackResult(MediaResult.Cancelled)); }
        if (request.Encoded.Length > 128 * 1024 * 1024)
        { return Task.FromResult(new VideoPlaybackResult(MediaResult.Unavailable, "Video exceeds its byte limit.")); }
        if (request.Encoded.Length < 12 || !request.Encoded.Span[..4].SequenceEqual("RIFF"u8)
            || !request.Encoded.Span.Slice(8, 4).SequenceEqual("WEBP"u8))
        { return PlayClassic(request with { Encoded = request.Encoded.ToArray() }, frame, cancellation); }
        var owned = request with { Encoded = request.Encoded.ToArray() };
        return Task.Run(() => PlayWebp(owned, frame, cancellation), CancellationToken.None);
    }

    private async Task<VideoPlaybackResult> PlayClassic(VideoRequest request, Func<VideoPixels, CancellationToken, Task> frame,
        CancellationToken cancellation)
    {
        try
        { await gate.WaitAsync(cancellation).ConfigureAwait(false); }
        catch (OperationCanceledException) { return new(MediaResult.Cancelled); }
        try
        { return classic is null ? new(MediaResult.Unavailable, "Video format is unavailable.") : await classic.PlayAsync(request, frame, cancellation).ConfigureAwait(false); }
        finally { gate.Release(); }
    }

    private async Task<VideoPlaybackResult> PlayWebp(VideoRequest request, Func<VideoPixels, CancellationToken, Task> frame,
        CancellationToken cancellation)
    {
        try
        { await gate.WaitAsync(cancellation).ConfigureAwait(false); }
        catch (OperationCanceledException) { return new(MediaResult.Cancelled); }
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        Task<MediaResult>? sound = null;
        try
        {
            using var data = SKData.CreateCopy(request.Encoded.Span);
            using var codec = SKCodec.Create(data) ?? throw new InvalidDataException("Invalid WebP image.");
            var info = codec.Info;
            if (codec.FrameCount is < 1 or > 72000)
            { throw new InvalidDataException("Invalid WebP frame count."); }
            var frames = codec.FrameInfo;
            int last = request.EndFrame ?? frames.Length - 1;
            if (codec.EncodedFormat != SKEncodedImageFormat.Webp || info.Width is < 1 or > 1920 || info.Height is < 1 or > 1080
                || frames.Length is < 1 or > 72000 || request.StartFrame < 0 || last < request.StartFrame || last >= frames.Length
                || frames.Any(f => !f.FullyRecieved || f.Duration is < 1 or > 600000))
            { throw new InvalidDataException("Invalid WebP dimensions, frames or closed range."); }
            long before = frames.Take(request.StartFrame).Sum(f => (long)f.Duration);
            long duration = frames.Skip(request.StartFrame).Take(last - request.StartFrame + 1).Sum(f => (long)f.Duration);
            if (duration > 600000)
            { throw new InvalidDataException("WebP clip exceeds ten minutes."); }
            lifetime.CancelAfter(TimeSpan.FromMilliseconds(duration + 60000));
            var token = lifetime.Token;
            using var bitmap = new SKBitmap(new SKImageInfo(info.Width, info.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
            PcmAudio? pcm = null;
            if (request.Soundtrack is { } source)
            {
                int start = (int)Math.Min(source.Frames, (before * source.SampleRate + 999) / 1000);
                int end = (int)Math.Min(source.Frames, ((before + duration) * source.SampleRate + 999) / 1000);
                if (end > start)
                { pcm = new(source.SampleRate, source.Channels, source.Samples.Slice(start * source.Channels, (end - start) * source.Channels)); }
            }
            long origin = 0, elapsed = 0;
            for (int i = request.StartFrame; i <= last; ++i)
            {
                token.ThrowIfCancellationRequested();
                // Reconstruct the first selected frame, then reuse its composed predecessor.
                int prior = i > request.StartFrame && frames[i - 1].DisposalMethod != SKCodecAnimationDisposalMethod.RestorePrevious ? i - 1 : -1;
                if (codec.GetPixels(bitmap.Info, bitmap.GetPixels(), new SKCodecOptions(i, prior)) != SKCodecResult.Success)
                { throw new InvalidDataException("WebP frame could not be decoded."); }
                byte[] pixels = new byte[info.Width * info.Height * 4];
                Marshal.Copy(bitmap.GetPixels(), pixels, 0, pixels.Length);
                if (i == request.StartFrame)
                {
                    origin = Stopwatch.GetTimestamp();
                    if (pcm is not null)
                    { sound = audio.PlayAsync(new(request.Identity, request.Caption, pcm), token); }
                }
                await Wait(elapsed, origin, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                await frame(new(info.Width, info.Height, pixels), token).ConfigureAwait(false);
                elapsed += frames[i].Duration;
            }
            await Wait(duration, origin, token).ConfigureAwait(false);
            var result = sound is null ? (MediaResult?)null : await sound.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return new(MediaResult.Completed, result is null or MediaResult.Completed ? null : "Video completed; audio was " + result.Value.ToString().ToLowerInvariant() + ".");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { return new(MediaResult.Cancelled); }
        catch (Exception error) when (error is InvalidDataException or ArgumentException or InvalidOperationException or OperationCanceledException)
        { return new(MediaResult.Unavailable, error.Message); }
        finally
        {
            lifetime.Cancel();
            try
            { if (sound is not null) { await sound.ConfigureAwait(false); } }
            catch (Exception) { /* Preserve the reported outcome during cleanup. */ }
            gate.Release();
        }
    }
    private static Task Wait(long milliseconds, long origin, CancellationToken token)
    {
        double remaining = milliseconds - Stopwatch.GetElapsedTime(origin).TotalMilliseconds;
        return remaining > 0 ? Task.Delay(TimeSpan.FromMilliseconds(remaining), token) : Task.CompletedTask;
    }
}
