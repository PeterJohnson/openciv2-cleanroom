using System.Security.Cryptography;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

/// <summary>Records each accepted desktop owner, including replacements. Each segment
/// reconstructs captured initialization and storage; executable rules require the selected provider.</summary>
public sealed class DesktopReplayRecording(string scriptSha256, IRuleHookCompiler? ruleHooks = null) : IDisposable
{
    public const int MaximumBytes = DesktopReplaySegment.MaximumBytes;
    public const int MaximumGames = 16;
    private readonly object gate = new();
    private readonly HashSet<IDisposable> pending = [];
    private readonly List<CaptureEntry> accepted = [];
    private bool disposed;
    private string? failure;
    private long capturedBytes;
    private sealed class CaptureEntry { public byte[]? Bytes; }

    internal SinglePlayerDesktopGame Start(GeneratedGameOptions options, string contentDirectory,
        string saveDirectory, SinglePlayerDesktopPresentation presentation) =>
        StartCandidate(segment => segment.Start(options, contentDirectory, saveDirectory, presentation))!;

    internal SinglePlayerDesktopGame StartLoaded(string contentDirectory, string selectedPath,
        string saveDirectory, ulong seed, SinglePlayerDesktopPresentation presentation, GameplayBundle? selectedRules = null) =>
        StartCandidate(segment => segment.StartLoaded(contentDirectory, selectedPath, saveDirectory, seed, presentation, selectedRules))!;

    internal SinglePlayerDesktopGame? StartSetup(NewGameRequest request, string saveDirectory,
        SinglePlayerDesktopPresentation presentation, Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation,
        bool scriptsAvailable = false, IDesktopScenarioPersistence? persistence = null) =>
        StartCandidate(segment => segment.StartSetup(request, saveDirectory, presentation, ask, cancellation, scriptsAvailable, persistence));

    private SinglePlayerDesktopGame? StartCandidate(Func<DesktopReplaySegment, SinglePlayerDesktopGame?> start)
    {
        var segment = new DesktopReplaySegment(scriptSha256, ruleHooks);
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            pending.Add(segment);
        }
        void Release()
        {
            lock (gate)
            { pending.Remove(segment); }
            segment.Dispose();
        }
        try
        {
            var owner = start(segment);
            if (owner is null)
            { Release(); return null; }
            CaptureEntry? entry = null;
            owner.Installed += () =>
            {
                lock (gate)
                {
                    if (failure is not null)
                    { return; }
                    if (accepted.Count == MaximumGames)
                    { Fail("Accepted games exceed the replay game limit."); return; }
                    entry = new();
                    accepted.Add(entry);
                }
            };
            // The segment's capture handler was attached first. This copies its
            // completed capsule before the owner releases content/media resources.
            owner.Disposing += () =>
            {
                lock (gate)
                {
                    if (entry is null || failure is not null)
                    { return; }
                    try
                    {
                        var bytes = segment.Capture();
                        capturedBytes += 4L + bytes.Length;
                        if (44 + capturedBytes > MaximumBytes)
                        { throw new InvalidDataException("Accepted games exceed the replay byte limit."); }
                        entry.Bytes = bytes;
                    }
                    catch (Exception error) when (error is not OutOfMemoryException) { Fail(error.Message); }
                }
            };
            owner.Disposed += Release;
            return owner;
        }
        catch { Release(); throw; }
    }

    internal HotseatDesktopGame? StartHotseat(NewGameRequest request, string directory,
        SinglePlayerDesktopPresentation presentation, Func<SetupPrompt, Task<SetupReply>> ask,
        CancellationToken cancellation, IDesktopHotseatPersistence? persistence)
    {
        if (request.LoadPath is not { } path || !DesktopRuleSelection.IsContinuation(path))
        { throw new NotSupportedException("Hotseat recording currently starts from an authenticated native scenario save"); }
        var segment = new DesktopHotseatReplay(scriptSha256);
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            pending.Add(segment);
        }
        void Release()
        {
            lock (gate)
            { pending.Remove(segment); }
            segment.Dispose();
        }
        try
        {
            var owner = DesktopHotseatPersistence.Load(path, directory, presentation,
                DesktopRuleSelection.Load(request.GameplayPath), ruleHooks, cancellation,
                persistence: persistence, ask: ask, recording: segment);
            if (owner is null)
            { Release(); return null; }
            CaptureEntry? entry = null;
            owner.Installed += () =>
            {
                lock (gate)
                {
                    if (failure is not null)
                    { return; }
                    if (accepted.Count == MaximumGames)
                    { Fail("Accepted games exceed the replay game limit."); return; }
                    entry = new();
                    accepted.Add(entry);
                }
            };
            owner.Disposing += () =>
            {
                lock (gate)
                {
                    if (entry is null || failure is not null)
                    { return; }
                    try
                    {
                        byte[] bytes = segment.Capture();
                        capturedBytes += 4L + bytes.Length;
                        if (44 + capturedBytes > MaximumBytes)
                        { throw new InvalidDataException("Accepted games exceed the replay byte limit."); }
                        entry.Bytes = bytes;
                    }
                    catch (Exception e) when (e is not OutOfMemoryException) { Fail(e.Message); }
                }
            };
            owner.Disposed += Release;
            return owner;
        }
        catch { Release(); throw; }
    }

    // Recording failure must never discard a successful replacement game.
    // Clear accumulated bytes, retain the failure, and reject export truthfully.
    private void Fail(string reason) { failure = reason; accepted.Clear(); capturedBytes = 0; }

    public byte[] Capture()
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (failure is not null || accepted.Count == 0 || accepted.Any(entry => entry.Bytes is null))
            { throw new InvalidOperationException("Replay recording was not completed: " + (failure ?? "no settled accepted owner capture")); }
            // Keep the established single-game wire format for existing consumers.
            if (accepted.Count == 1)
            { return accepted[0].Bytes!; }
            var output = new ByteWriter();
            output.Append("OC2MULT1"u8);
            output.I32(accepted.Count);
            foreach (var entry in accepted)
            {
                output.I32(entry.Bytes!.Length);
                output.Append(entry.Bytes);
            }
            output.Append(SHA256.HashData(output.ToArray()));
            return output.ToArray();
        }
    }

    public static byte[] Replay(ReadOnlySpan<byte> bytes, IRuleHookCompiler? ruleHooks = null, DesktopHotseatReplayConsent? hotseat = null)
    {
        if (!bytes.StartsWith("OC2MULT1"u8))
        { return ReplayOne(bytes, ruleHooks, hotseat); }
        if (bytes.Length is < 44 or > MaximumBytes)
        { throw new InvalidDataException("Replay sequence length is invalid."); }
        var payload = bytes[..^32];
        if (!SHA256.HashData(payload).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Replay sequence integrity failure."); }
        var segments = new List<byte[]>();
        try
        {
            var reader = new ByteReader(payload);
            reader.Take(8);
            int count = reader.I32();
            if (count is < 2 or > MaximumGames)
            { throw new InvalidDataException("Replay sequence game count is invalid."); }
            for (int i = 0; i < count; ++i)
            {
                int length = reader.I32();
                if (length is < 44 or > MaximumBytes)
                { throw new InvalidDataException("Replay segment length is invalid."); }
                var segment = reader.Take(length);
                if (!segment.StartsWith("OC2CAPS1"u8) && !DesktopNativeReplayCodec.Recognizes(segment) && !DesktopHotseatReplayCodec.Recognizes(segment))
                { throw new InvalidDataException("Replay sequence requires single-game capsules."); }
                segments.Add(segment.ToArray());
            }
            if (reader.Remaining.Length != 0)
            { throw new InvalidDataException("Replay sequence has trailing bytes."); }
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated replay sequence.", error); }
        byte[] result = [];
        foreach (var segment in segments)
        { result = ReplayOne(segment, ruleHooks, hotseat); }
        return result;
    }

    private static byte[] ReplayOne(ReadOnlySpan<byte> bytes, IRuleHookCompiler? hooks, DesktopHotseatReplayConsent? hotseat)
        => DesktopHotseatReplayCodec.Recognizes(bytes) ? DesktopHotseatReplay.Replay(bytes, hooks, hotseat)
            : DesktopReplaySegment.Replay(bytes, hooks);

    public void Dispose()
    {
        IDisposable[] remaining;
        lock (gate)
        {
            if (disposed)
            { return; }
            disposed = true;
            remaining = pending.ToArray();
            pending.Clear();
            accepted.Clear();
        }
        foreach (var segment in remaining)
        { segment.Dispose(); }
    }
}
