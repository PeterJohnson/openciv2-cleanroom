using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerGame
{
    /// <summary>Begin at a freshly constructed owner, before its first command or auxiliary
    /// binding. The manifest hash must cover selected content, setup/load inputs, seeds,
    /// preferences and external service state. This API does not construct that manifest.
    /// Supply a pure captureView when callbacks read mutable host cursor/selection state;
    /// its pre-input snapshots replay through SinglePlayerReplayViewHost.</summary>
    public SinglePlayerReplayRecorder BeginReplayRecording(string initializationSha256, string scriptSha256,
        IPlatformClock? clock = null, int maximumFrames = 65536, int maximumBytes = 67108864,
        Func<SinglePlayerReplayView>? captureView = null, bool compactAdvances = false)
    {
        CheckAlive();
        if (nativeScenario is not null || runtime.ScenarioAuthorityUsed)
        { throw new NotSupportedException("Native scenario replay requires its scenario initialization and operation profile"); }
        if (ownerWorkStarted)
        {
            throw new InvalidOperationException("Begin replay recording before save or stop requests.");
        }

        return runtime.BeginSinglePlayerReplay(this, initializationSha256, scriptSha256, clock, maximumFrames, maximumBytes, captureView, compactAdvances);
    }
    internal void ReplayTimeout(InteractionId interaction) => runtime.ReplayTimeout(interaction);
}

public sealed partial class SessionRuntime
{
    internal SinglePlayerReplayRecorder BeginSinglePlayerReplay(SinglePlayerGame game, string initialization,
        string script, IPlatformClock? clock, int maximumFrames, int maximumBytes, Func<SinglePlayerReplayView>? captureView, bool compactAdvances, bool nativeScenario = false)
    {
        CheckAlive();
        state.RequireActive();
        if (state.SinglePlayer is null || state.SingleReplay is not null || state.Replay is not null
            || state.Advancing || (nativeScenario ? !CanCaptureSinglePlayerOwner(game.Player)
                : state.Commands.Count != 0 || state.Ready.Count != 0 || state.NextCommand != 1 || state.NextInteraction != 1
                    || state.NextController != game.Player.Identity.Controller.Value + 1
                    || state.Participants.Count != 1 || state.Leases.Count != 1
                    || state.Leases.Values.Single().Identity != game.Player.Identity))
        {
            throw new InvalidOperationException(nativeScenario
                ? "Native replay recording requires a supported owner checkpoint without an active journal."
                : "Replay recording requires a fresh full single-player owner.");
        }

        var recorder = new SinglePlayerReplayRecorder(state, game, initialization, script, maximumFrames, maximumBytes, captureView, compactAdvances, nativeScenario);
        state.SingleReplay = recorder;
        if (clock is not null)
        {
            dialogClock = clock;
        }

        return recorder;
    }

    internal SinglePlayerReplayRecorder? SinglePlayerRecorder => state.SingleReplay;
}

/// <summary>Observes exactly the attempted save bytes without extra reads, writes or closes.
/// Output failure remains the real provider's result; thrown storage errors invalidate export.</summary>
internal sealed class ReplaySaveStorage(IFileStorage inner) : IFileStorage, IDisposable
{
    private readonly IncrementalHash digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private bool opened;
    public string? AttemptedSha256() => opened ? Convert.ToHexStringLower(digest.GetCurrentHash()) : null;
    public CoreInput? Read(string path) => inner.Read(path);
    public bool Remove(string path) => inner.Remove(path);
    public CoreOutput? Replace(string path)
    {
        var output = inner.Replace(path);
        if (output is null)
        {
            return null;
        }

        opened = true;
        return new Output(output, digest);
    }
    private sealed class Output(CoreOutput inner, IncrementalHash digest) : CoreOutput
    {
        protected override bool WriteItem(ReadOnlySpan<byte> bytes) { digest.AppendData(bytes); return inner.Item(bytes); }
        protected override bool Finish()
        {
            try
            { return inner.Close(); }
            finally { inner.Dispose(); }
        }
    }
    public void Dispose() => digest.Dispose();
}
