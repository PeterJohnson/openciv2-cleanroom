using Avalonia.Controls;
using OpenCiv2.Base;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private CancellationTokenSource? sound;
    private string? lastSound;

    private void StopSound()
    {
        var old = sound;
        sound = null;
        lastSound = null;
        old?.Cancel();
    }

    // Coalesce a batch of events at the presentation boundary. Never start audio
    // while restoring, behind a handoff or for a new observer.
    private void RefreshSound(bool rebound)
    {
        var spy = presentation.SpySound;
        presentation.SpySound = null;
        var turn = presentation.TurnSound;
        presentation.TurnSound = null;
        var pending = presentation.Sound;
        presentation.Sound = null;
        if (spy is null && turn is null && pending is null && sound is null)
        {
            return;
        }

        if (rebound || boundPlayer is not { } player || TopLevel.GetTopLevel(this) is null ||
            Settings?.ReadOptions(player)?.Game.Sound == false || hotseatGate?.IsVisible == true)
        {
            StopSound();
            return;
        }
        if (spy == player.Identity.Observer.Value || turn == player.Identity.Observer.Value)
        {
            StopSound();
            sound = new();
            _ = PlayEffect(spy == player.Identity.Observer.Value ? "SPYSOUND.WAV" : "NEWONDER.WAV", sound);
            return;
        }
        if (pending is not { } cue || cue.Observer != player.Identity.Observer.Value)
        {
            return;
        }

        StopSound();
        sound = new();
        _ = PlayEffect(ClassicUnitSoundFile.FileName(cue.Effect), sound);
    }

    private async Task PlayEffect(string leaf, CancellationTokenSource lifetime)
    {
        try
        {
            var token = lifetime.Token;
            var wave = presentation.Wave?.Invoke(leaf);
            PcmAudio audio;
            if (wave is not null)
            {
                audio = await Task.Run(() => WaveAudio.Decode(wave.ToArray()), token);
                token.ThrowIfCancellationRequested();
                lastSound = "WAV " + leaf;
            }
            else if (SeamApp.StockMedia?.Sound(leaf) is { } stock && SeamApp.AudioDecoder is { } decode)
            {
                audio = await decode(stock.Bytes.ToArray(), token);
                token.ThrowIfCancellationRequested();
                lastSound = "Stock " + leaf;
            }
            else
            {
                return;
            }

            await SeamApp.Media.PlayAsync(new(leaf, leaf, audio), token);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Cosmetic decoder or device failure cannot change the owning operation.
            if (ReferenceEquals(sound, lifetime) && !lifetime.IsCancellationRequested)
            {
                lastSound = "Unavailable " + leaf;
            }
        }
        finally
        {
            if (ReferenceEquals(sound, lifetime))
            {
                sound = null;
            }

            lifetime.Dispose();
        }
    }
}
