using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using OpenCiv2.Base;

namespace OpenCiv2.Platform.Native;

/// <summary>P10 independent desktop playback clock and audio lifetime. Serializes
/// replacement requests so a cancelled clip releases its decoder/device first.</summary>
public sealed class NativeVideoPlayer(NativeVideoDecoder decoder, IPresentationMedia audio) : IPresentationVideo
{
    private readonly SemaphoreSlim gate = new(1);
    public async Task<VideoPlaybackResult> PlayAsync(VideoRequest request, Func<VideoPixels, CancellationToken, Task> frame,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(frame);
        try
        { await gate.WaitAsync(cancellation).ConfigureAwait(false); }
        catch (OperationCanceledException) { return new(MediaResult.Cancelled); }
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        Task<MediaResult>? sound = null;
        try
        {
            NativeVideoDescription? description = null;
            PcmAudio? pcm = null;
            long? origin = null;
            async Task WaitUntil(double seconds, CancellationToken token)
            {
                double remaining = seconds - Stopwatch.GetElapsedTime(origin!.Value).TotalSeconds;
                if (remaining > 0)
                {
                    await Task.Delay(TimeSpan.FromSeconds(remaining), token).ConfigureAwait(false);
                }
            }
            await decoder.DecodeAsync(request.Identity, request.Caption, request.Encoded, request.StartFrame, request.EndFrame,
                (info, samples, _) => { description = info; pcm = samples; return Task.CompletedTask; },
                async (pixels, token) =>
                {
                    if (origin is null)
                    {
                        origin = Stopwatch.GetTimestamp();
                        if (pcm is not null)
                        {
                            sound = audio.PlayAsync(new(request.Identity, request.Caption, pcm), lifetime.Token);
                        }
                    }
                    await WaitUntil(pixels.Position.TotalSeconds, token).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    await frame(new(description!.Width, description.Height, pixels.Bgra), token).ConfigureAwait(false);
                }, lifetime.Token).ConfigureAwait(false);
            await WaitUntil(description!.DurationSeconds, lifetime.Token).ConfigureAwait(false);
            var audioResult = sound is null ? (MediaResult?)null : await sound.ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            return new(MediaResult.Completed, audioResult is null or MediaResult.Completed ? null : "Video completed; audio was " + audioResult.Value.ToString().ToLowerInvariant() + ".");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { return new(MediaResult.Cancelled); }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or InvalidOperationException or Win32Exception
            or JsonException or TimeoutException or OverflowException or OperationCanceledException)
        { return new(MediaResult.Unavailable, error.Message); }
        finally
        {
            lifetime.Cancel();
            try
            {
                if (sound is not null)
                {
                    await sound.ConfigureAwait(false);
                }
            }
            catch (Exception) { /* Cleanup must not mask the reported presentation outcome. */ }
            gate.Release();
        }
    }
}
