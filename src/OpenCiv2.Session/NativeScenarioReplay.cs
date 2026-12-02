using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Owned initial engine image and subsequent inputs. This is replay evidence, not a Lua task continuation.</summary>
public sealed record NativeScenarioReplayDocument(OwnedList<byte> Owner, SinglePlayerReplayDocument Replay);

public sealed class NativeScenarioReplayRecording : IDisposable
{
    private readonly OwnedList<byte> owner;
    private readonly SinglePlayerReplayInitialization initialization;
    private readonly SinglePlayerReplayRecorder recorder;
    private readonly Action detach;
    private bool disposed;
    internal NativeScenarioReplayRecording(OwnedList<byte> owner, SinglePlayerReplayInitialization initialization,
        SinglePlayerReplayRecorder recorder, Action detach)
    { this.owner = owner; this.initialization = initialization; this.recorder = recorder; this.detach = detach; }
    public NativeScenarioReplayDocument Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return new(owner, new(initialization, recorder.Capture()));
    }
    public void Dispose() { if (!disposed) { disposed = true; detach(); } }
}

public sealed partial class SinglePlayerGame
{
    /// <summary>Start from a supported native engine checkpoint. The trusted host's services hash
    /// binds all external text, callbacks and initial host state. Producer Lua is never part of replay execution.
    /// Dispose the journal to stop recording; this does not dispose or rewind the game.</summary>
    public NativeScenarioReplayRecording BeginNativeReplayRecording(string engineSha256, string servicesSha256,
        string scriptSha256, Func<SinglePlayerReplayView>? captureView = null, bool compactAdvances = false,
        int maximumFrames = 65536, int maximumBytes = 67108864)
    {
        CheckAlive();
        var owner = new OwnedList<byte>(NativeScenarioOwnerStateCodec.Encode(CaptureNativeScenarioOwner()));
        var initialization = NativeScenarioReplay.Initialization(owner, engineSha256, servicesSha256);
        var recorder = BeginNativeReplayJournal(SinglePlayerReplayCodec.InitializationSha256(initialization), scriptSha256,
            captureView, compactAdvances, maximumFrames, maximumBytes);
        return new(owner, initialization, recorder, () => EndNativeReplayJournal(recorder));
    }
    internal SinglePlayerReplayRecorder BeginNativeReplayJournal(string initialization, string script,
        Func<SinglePlayerReplayView>? captureView, bool compactAdvances, int maximumFrames = 65536, int maximumBytes = 67108864)
        => runtime.BeginSinglePlayerReplay(this, initialization, script, null, maximumFrames, maximumBytes, captureView, compactAdvances, nativeScenario: true);
    internal void EndNativeReplayJournal(SinglePlayerReplayRecorder? expected = null)
        => runtime.EndNativeReplayJournal(expected);
}

public sealed partial class SessionRuntime
{
    internal void EndNativeReplayJournal(SinglePlayerReplayRecorder? expected)
    {
        if (state.SingleReplay is { NativeScenario: true } recorder && (expected is null || ReferenceEquals(expected, recorder)))
        { state.SingleReplay = null; }
    }
}

public static class NativeScenarioReplay
{
    internal static SinglePlayerReplayInitialization Initialization(OwnedList<byte> owner, string engine, string services)
    {
        static bool Hash(string text) => text is { Length: 64 } && text.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
        if (!Hash(engine) || !Hash(services))
        { throw new ArgumentException("Invalid native replay environment identity"); }
        return new("native-scenario-owner/1", engine,
            new([new("native-owner", owner.Count, Convert.ToHexStringLower(SHA256.HashData(owner.ToArray())))]),
            new([new("services", new CommandValue.Text(services))]));
    }
    /// <summary>Stage an isolated owner, approve initial and subsequently issued authority, and replay
    /// actual inputs without loading any task interpreter. The caller owns the returned game and external
    /// service isolation. Pending final decisions are allowed; no task checkpoint is inferred from them.</summary>
    /// <param name="unitSoundPublished">Updates isolated in-memory media after recorded
    /// successful sound writes; it does not authorize filesystem publication.</param>
    public static SinglePlayerGame Run(NativeScenarioReplayDocument document, string engineSha256, string servicesSha256,
        LoadedSinglePlayerServices services, Action<ResolvedResource> playWave, Action<int> playMusic,
        OwnedList<ScenarioAuthorization> authorized,
        OwnedList<SinglePlayerReplayInput.ScenarioBind> authorizedBindings,
        SinglePlayerReplayViewHost? viewHost = null, RuleHookBindings? hooks = null, RuleCalculationBindings? calculations = null,
        Func<string, IFileStorage>? saveStorage = null, Action<UnitSoundPublication>? unitSoundPublished = null, Action<UnitAssetPublication>? unitAssetPublished = null, Action<AssetArchivePublication>? ruleAssetPublished = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(authorized);
        ArgumentNullException.ThrowIfNull(authorizedBindings);
        if (document.Replay.Initialization != Initialization(document.Owner, engineSha256, servicesSha256)
            || document.Replay.Tape.Initial.ScenarioSha256 is null
            || !authorizedBindings.Equals(new OwnedList<SinglePlayerReplayInput.ScenarioBind>(document.Replay.Tape.Frames
                .Select(f => f.Input).OfType<SinglePlayerReplayInput.ScenarioBind>())))
        { throw new InvalidDataException("Native replay environment or new authority was not approved"); }
        if (saveStorage is null && document.Replay.Tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.Save))
        { throw new InvalidDataException("Native replay requires isolated save storage"); }
        // Validate the complete bounded tape before constructing a candidate or issuing authority.
        _ = SinglePlayerReplayCodec.Encode(document.Replay);
        var owner = NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray());
        var restored = SinglePlayerGame.RestoreNativeScenarioOwner(owner, services, playWave, playMusic, authorized,
            new ManualPlatformClock(DateTimeOffset.UnixEpoch), hooks, calculations);
        try
        {
            SinglePlayerReplay.RunCore(document.Replay.Tape, restored.Game,
                SinglePlayerReplayCodec.InitializationSha256(document.Replay.Initialization),
                saveStorage ?? (_ => throw new NotSupportedException("Native replay has no external save destination")), viewHost, restored.Scenarios, unitSoundPublished, unitAssetPublished, ruleAssetPublished);
            restored.Game.EndNativeReplayJournal();
            return restored.Game;
        }
        catch { restored.Game.Dispose(); throw; }
    }
}
