using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Session;

internal sealed record DesktopTimerBoundary(TurnTimerReplayState Timer, bool Suspended);
internal sealed record DesktopTimerRegistration(ulong Id, int Delay, bool Cancelled, bool Delivered);
internal sealed record DesktopTimerInitial(DesktopTimerBoundary Boundary, ulong NextId,
    OwnedList<DesktopTimerRegistration> Registrations);
// Clock = 0, schedule = 1, cancellation = 2. Registration identities are local
// transcript identities and never native timer handles.
internal sealed record DesktopTimerCall(byte Kind, ulong Id, uint Value, bool Success);
internal sealed record DesktopTimerFrame(OwnedList<DesktopTimerCall> Calls, DesktopTimerBoundary After);

/// <summary>Bounded clock/scheduler transcript paired with complete owner inputs.
/// Save-time clock observations outside an input are read-only and are not replayed.</summary>
internal sealed class DesktopReplayTimer : IDisposable
{
    internal const int MaximumFrames = 65536, MaximumRegistrations = 65536, MaximumCalls = 1048576;
    private readonly DesktopTurnClock? liveClock;
    private readonly Func<DesktopTimerBoundary> inspect;
    private readonly Action<ulong, Action>? dispatch;
    private readonly Dictionary<ulong, Registration> registrations = [];
    private readonly List<DesktopTimerFrame> frames = [];
    private readonly List<DesktopTimerCall> calls = [];
    private readonly OwnedList<DesktopTimerFrame>? expected;
    private ulong nextId;
    private int frame, call, retainedCalls;
    private bool started, active, finished;
    private string? failure;
    internal DesktopTimerInitial? Initial { get; private set; }
    internal DesktopReplayTimer(Func<DesktopTimerBoundary> inspect, Action<ulong, Action> dispatch, DesktopTurnClock liveClock)
    { this.inspect = inspect; this.dispatch = dispatch; this.liveClock = liveClock; }
    internal DesktopReplayTimer(DesktopTimerInitial initial, OwnedList<DesktopTimerFrame> expected,
        Func<DesktopTimerBoundary> inspect, Action initialCallback)
    {
        this.inspect = inspect;
        this.expected = expected;
        Initial = initial;
        if (initial.NextId > MaximumRegistrations || expected.Count > MaximumFrames
            || initial.Registrations.Count > MaximumRegistrations)
        { throw new InvalidDataException("Timer replay exceeds its limits"); }
        nextId = initial.NextId;
        ulong previous = 0;
        foreach (var saved in initial.Registrations)
        {
            if (saved.Id <= previous || saved.Id > nextId || saved.Delay is < 0 or > 500)
            { throw new InvalidDataException("Invalid initial timer registration"); }
            previous = saved.Id;
            registrations.Add(saved.Id, new(this, saved.Id, saved.Delay, initialCallback, null)
            { Cancelled = saved.Cancelled, Delivered = saved.Delivered });
        }
    }
    internal IDisposable? InitialRegistration()
    {
        var saved = Initial ?? throw new InvalidOperationException("Timer replay has no initial state");
        var retained = registrations.Values.Where(r => !r.Cancelled).ToArray();
        if (retained.Length > 1 || !saved.Boundary.Timer.Registered && retained.Length != 0
            || saved.Boundary.Timer.CallbackPending && (retained.Length != 1 || retained[0].Delivered))
        { throw new InvalidDataException("Timer registration does not match initial timer state"); }
        return !saved.Boundary.Timer.Registered ? null : retained.SingleOrDefault() ?? (IDisposable)new RetainedRegistration();
    }
    private sealed class RetainedRegistration : IDisposable { public void Dispose() { } }
    internal void Begin()
    {
        if (started || finished)
        { throw new InvalidOperationException("Timer transcript already began"); }
        if (expected is null)
        { Initial = new(inspect(), nextId, new(registrations.Values.OrderBy(r => r.Id).Select(r => r.Capture()))); }
        else if (inspect() != Initial!.Boundary)
        { throw new InvalidDataException("Initial timer state diverged"); }
        started = true;
    }
    internal HotseatReplayHost Host(Action<bool>? control = null) => new(BeforeInput, AfterInput, Deliver, control);
    private void BeforeInput()
    {
        if (!started || active || finished)
        { throw new InvalidOperationException("Invalid timer input boundary"); }
        active = true;
        call = 0;
        calls.Clear();
        if (expected is not null && frame == expected.Count)
        { throw new InvalidDataException("Timer replay has an extra input"); }
    }
    private void AfterInput()
    {
        if (!active)
        { throw new InvalidOperationException("Timer input was not started"); }
        active = false;
        var state = inspect();
        if (expected is not null)
        {
            if (call != expected[frame].Calls.Count || state != expected[frame].After)
            { throw new InvalidDataException("Timer services or execution state diverged"); }
        }
        else
        {
            if (frames.Count == MaximumFrames)
            { Fail("Timer frame limit exceeded"); }
            if (failure is null)
            { frames.Add(new(new(calls), state)); }
        }
        ++frame;
    }
    private void Fail(string message) { failure ??= message; }
    private void Retain(DesktopTimerCall value)
    {
        if (!started || finished)
        { return; }
        if (!active)
        { Fail("A timer service mutated outside a recorded input"); return; }
        if (++retainedCalls > MaximumCalls)
        { Fail("Timer service call limit exceeded"); return; }
        if (failure is null)
        { calls.Add(value); }
    }
    private DesktopTimerCall Take(byte kind)
    {
        if (!started || finished || !active || expected is null || frame >= expected.Count
            || call >= expected[frame].Calls.Count || expected[frame].Calls[call].Kind != kind)
        { throw new InvalidDataException("Unexpected timer service call"); }
        return expected[frame].Calls[call++];
    }
    internal uint Clock()
    {
        if (expected is not null)
        { return Take(0).Value; }
        uint value = liveClock!.Read();
        if (active)
        { Retain(new(0, 0, value, false)); }
        return value;
    }
    internal IDisposable? Schedule(int delay, Action callback)
    {
        if (delay is < 0 or > 500)
        { throw new ArgumentOutOfRangeException(nameof(delay)); }
        if (nextId == MaximumRegistrations)
        {
            if (expected is not null)
            { throw new InvalidDataException("Timer registration limit exceeded"); }
            Fail("Timer registration limit exceeded");
            return liveClock!.Schedule(delay, callback);
        }
        ulong id = ++nextId;
        IDisposable? native = null;
        bool success;
        if (expected is null)
        {
            native = liveClock!.Schedule(delay, () => dispatch!(id, () => Deliver(id)));
            success = native is not null;
            Retain(new(1, id, (uint)delay, success));
        }
        else
        {
            var saved = Take(1);
            if (saved.Id != id || saved.Value != (uint)delay)
            { throw new InvalidDataException("Timer scheduling diverged"); }
            success = saved.Success;
        }
        if (!success)
        { return null; }
        var registration = new Registration(this, id, delay, callback, native);
        registrations.Add(id, registration);
        return registration;
    }
    private void Deliver(ulong id)
    {
        if (!registrations.TryGetValue(id, out var registration) || registration.Delivered)
        { throw new InvalidDataException("Unknown or duplicate timer delivery"); }
        registration.Delivered = true;
        // A cancelled registration can already have delivered its callback to the
        // dispatcher. Cancellation is not permission to discard that recorded tick.
        registration.Callback();
    }
    private void Cancel(Registration registration)
    {
        if (expected is not null && started && !finished)
        {
            if (Take(2).Id != registration.Id)
            { throw new InvalidDataException("Timer cancellation diverged"); }
        }
        else if (expected is null)
        { Retain(new(2, registration.Id, 0, false)); }
        registration.Native?.Dispose();
        registration.Cancelled = true;
    }
    internal OwnedList<DesktopTimerFrame> Complete()
    {
        if (!started || active || finished || failure is not null)
        { throw new InvalidOperationException("Timer recording is incomplete or invalid: " + failure); }
        var last = expected is not null ? (frame == 0 ? Initial!.Boundary : expected[frame - 1].After)
            : frames.Count == 0 ? Initial!.Boundary : frames[^1].After;
        if (expected is not null && frame != expected.Count || inspect() != last)
        { throw new InvalidDataException("Timer replay has missing inputs or unrecorded final state"); }
        finished = true;
        return expected ?? new(frames);
    }
    // Teardown after a failed replay must not interpret timer disposal as another
    // recorded cancellation and obscure the original divergence.
    public void Dispose() => finished = true;
    private sealed class Registration(DesktopReplayTimer owner, ulong id, int delay, Action callback, IDisposable? native) : IDisposable
    {
        internal ulong Id => id;
        internal Action Callback => callback;
        internal IDisposable? Native => native;
        internal bool Cancelled, Delivered;
        internal DesktopTimerRegistration Capture() => new(id, delay, Cancelled, Delivered);
        public void Dispose() => owner.Cancel(this);
    }
}
