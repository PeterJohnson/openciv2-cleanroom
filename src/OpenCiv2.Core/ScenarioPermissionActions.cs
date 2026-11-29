using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

/// <summary>S02 permission selected before dispatch, with its actual pending event child.
/// The matching world retains the ordered event collection and accepted action effects.</summary>
public sealed record ScenarioPermissionState(int First, int Second, bool Schism, string Call,
    bool SelectedPermission, bool? Allowed, ScenarioDispatchState? Dispatch, OwnedList<string> PresentationFailures);

/// <summary>S02 §7 retained negotiation/schism predicates. The factory closes the real
/// event/contact/creation graph without substituting synchronous gameplay callbacks.</summary>
public sealed class ScenarioPermissionActions(GameState world, Func<ScenarioDispatcher> dispatcher)
{
    private GameState World => world;
    private ScenarioDispatcher Dispatcher() => dispatcher();
    public Operation BeginNegotiation(int talker, int listener, string call) => new(this, talker, listener, false, call);
    public Operation BeginSchism(int civilization, string call) => new(this, civilization, 0, true, call);
    private static string ChildCall(string call, ulong identity) => call + "/event/" + identity;

    public Operation Restore(ScenarioPermissionState saved)
    {
        ValidateState(saved);
        var child = saved.Dispatch is null ? null : dispatcher().Restore(saved.Dispatch);
        return new(this, saved.First, saved.Second, saved.Schism, saved.Call, saved, child);
    }

    public static void ValidateState(ScenarioPermissionState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.First is < 0 or >= EntityLimits.Civilizations || saved.Second is < 0 or >= EntityLimits.Civilizations
            || saved.Schism && saved.Second != 0 || string.IsNullOrEmpty(saved.Call)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null))
        { throw new ArgumentException("Invalid scenario permission state"); }
        if (saved.Dispatch is { } dispatch)
        {
            ScenarioDispatcher.ValidateState(dispatch);
            if (dispatch.Phase is not (ScenarioDispatchPhase.Text or ScenarioDispatchPhase.Technology or ScenarioDispatchPhase.Creation)
                || saved.Allowed is not null || saved.Schism && saved.SelectedPermission
                || !saved.Schism && saved.PresentationFailures.Count != 0
                || dispatch.Call != ChildCall(saved.Call, dispatch.EventIdentity))
            { throw new ArgumentException("Invalid pending scenario permission dispatch"); }
        }
        else if (saved.Allowed is { } allowed ? allowed != saved.SelectedPermission
            : !saved.SelectedPermission || saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid scenario permission progress"); }
    }

    public sealed class Operation : IDisposable
    {
        private readonly ScenarioPermissionActions parent;
        private readonly int first, second;
        private readonly bool schism;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private ScenarioDispatcher.Operation? child;
        private Event? current;
        private int index;
        private bool selectedPermission = true, advancing, disposed, faulted;
        public bool? Allowed { get; private set; }
        public LifecycleDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        public bool CanCapture => !disposed && !faulted && !advancing
            && first is >= 0 and < EntityLimits.Civilizations && second is >= 0 and < EntityLimits.Civilizations
            && (child?.CanCapture ?? true);
        internal Operation(ScenarioPermissionActions parent, int a, int b, bool schism, string call,
            ScenarioPermissionState? saved = null, ScenarioDispatcher.Operation? child = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            first = a;
            second = b;
            this.schism = schism;
            this.call = call;
            if (saved is null)
            { return; }
            selectedPermission = saved.SelectedPermission;
            Allowed = saved.Allowed;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            this.child = child;
            Pending = child?.Pending;
            if (saved.Dispatch is { } dispatch)
            {
                var events = parent.World.Events.Collection;
                current = events.Find(dispatch.EventIdentity)!; // Dispatcher.Restore checked membership.
                while (!ReferenceEquals(events.At(index), current))
                { ++index; }
            }
        }
        public ScenarioPermissionState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Scenario permission has no supported checkpoint boundary"); }
            return new(first, second, schism, call, selectedPermission, Allowed, child?.Capture(),
                new(failures.Select(error => error.Message)));
        }
        public LifecycleDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or advancing scenario permission cannot resume"); }
            if (Allowed is not null)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                { return Pending; }
                if (Pending is null)
                { answer = null; }
                Pending = null;
                advancing = true;
                return Pending = Advance(answer);
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        private LifecycleDecision? Advance(ResearchReply? answer)
        {
            var events = parent.World.Events.Collection;
            while (index < events.Count || child is not null)
            {
                if (child is not null)
                {
                    var pending = child.Resume(answer);
                    answer = null;
                    if (child.Result is null)
                    { return pending; }
                    failures.AddRange(child.PresentationFailures);
                    child.Dispose();
                    child = null;
                    if (!schism)
                    { break; }
                    if (!events.Contains(current))
                    { throw new InvalidOperationException("Scenario action invalidated the current event"); }
                    ++index;
                    continue;
                }
                current = events.At(index);
                if (schism)
                {
                    if (current.Values.Trigger != EventTrigger.NoSchism || current.Values.WhomCiv != first && current.Values.WhomCiv != -2)
                    { ++index; continue; }
                    selectedPermission = false;
                }
                else
                {
                    if (current.Values.Trigger != EventTrigger.Negotiation
                        || !ScenarioPermissions.Matches(parent.World, current.Values.WhoCiv, current.Values.TalkerType, first)
                        || !ScenarioPermissions.Matches(parent.World, current.Values.WhomCiv, current.Values.ListenerType, second))
                    { ++index; continue; }
                    selectedPermission = !current.Values.DenyNegotiation;
                }
                child = parent.Dispatcher().Begin(current, ChildCall(call, current.Identity));
            }
            Allowed = selectedPermission;
            return null;
        }
        public void Dispose() { disposed = true; child?.Dispose(); }
    }
}
