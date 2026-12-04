/// <summary>One music stream per owner. Replacement waits for the prior device to stop.</summary>
internal sealed class DesktopMusicPlayback : IDisposable
{
    private readonly OpenCiv2.Platform.Native.NativeAudio output = new();
    private CancellationTokenSource? cancellation;
    private Task playing = Task.CompletedTask;
    private bool disposed;
    private readonly object sync = new();
    internal void Play(int track)
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            cancellation?.Cancel();
            var lifetime = cancellation = new CancellationTokenSource();
            playing = Replace(playing, track, lifetime);
        }
    }
    private async Task Replace(Task previous, int track, CancellationTokenSource lifetime)
    {
        try
        {
            await previous.ConfigureAwait(false);
            lifetime.Token.ThrowIfCancellationRequested();
            await DesktopStockMedia.PlayTrack(track, output, lifetime.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
        finally
        {
            lock (sync)
            {
                if (ReferenceEquals(cancellation, lifetime))
                { cancellation = null; }
                lifetime.Dispose();
            }
        }
    }
    public void Dispose() { lock (sync) { disposed = true; cancellation?.Cancel(); cancellation = null; } }
}
