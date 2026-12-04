namespace OpenCiv2.Base;

public sealed record VideoRequest(string Identity, string Caption, ReadOnlyMemory<byte> Encoded, int StartFrame, int? EndFrame,
    PcmAudio? Soundtrack = null);
public sealed record VideoPixels(int Width, int Height, byte[] Bgra);
public sealed record VideoPlaybackResult(MediaResult Result, string? Diagnostic = null);

/// <summary>P10 presentation only. Frames are owned top-down BGRA; the callback is
/// awaited and must honor cancellation. Playback never answers a game interaction.</summary>
public interface IPresentationVideo
{
    Task<VideoPlaybackResult> PlayAsync(VideoRequest request, Func<VideoPixels, CancellationToken, Task> frame,
        CancellationToken cancellation = default);
}
