using OpenCiv2.Contracts;
using OpenCiv2.Core.City;

namespace OpenCiv2.Core.Units;

public sealed partial class Paradrop
{
    public sealed partial class Operation : IDisposable
    {
        private readonly Paradrop parent;
        private readonly UnitSlot original;
        private readonly MapPoint target;
        private readonly string call;
        private readonly bool player;
        private UnitSlot actor;
        private ParadropPhase phase;
        private ParadropEntry? entry;
        private AttackConfirmation.Operation? attack;
        private CityCapture.Operation? capture;
        private UnitRevelation.Operation? revelation;
        private readonly List<Exception> failures = [];
        private bool disposed, faulted, advancing;
        public bool Completed => phase == ParadropPhase.Completed;
        public bool Landed { get; private set; }
        public ParadropDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(Paradrop parent, UnitSlot actor, MapPoint target, string call, bool player = false)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            original = this.actor = actor;
            this.target = target;
            this.call = call;
            this.player = player;
        }
        private ParadropDecision? Complete() { phase = ParadropPhase.Completed; return Pending = null; }
        private void Reveal()
        {
            revelation = parent.Revelation.Begin(actor.Value, true, call + "/revelation");
            phase = ParadropPhase.Revelation;
        }
        private IEnumerator<bool>? landing;
        private void AfterLanding()
        {
            Landed = true;
            if (entry!.City is not null && entry.TargetOwner != entry.Owner)
            { capture = parent.BeginCapture(actor, entry, call); phase = ParadropPhase.Capture; }
            else
            { Reveal(); }
        }
        public ParadropDecision? Resume(ResearchReply? response = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing paradrop cannot resume"); }
            if (Completed)
            { return null; }
            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && response is null)
                { return Pending; }
                response = Pending is null ? null : response;
                Pending = null;
                while (true)
                {
                    if (landing != null)
                    {
                        if (landing.MoveNext())
                        { return null; }
                        landing.Dispose();
                        landing = null;
                        AfterLanding();
                    }
                    switch (phase)
                    {
                        case ParadropPhase.Initial:
                            entry = parent.Admit(actor, target, player);
                            if (entry is null || !parent.Permit(actor, entry, out attack))
                            { return Complete(); }
                            if (attack is not null)
                            { phase = ParadropPhase.Attack; }
                            else
                            { landing = parent.Land(actor, target, entry, call); }
                            break;
                        case ParadropPhase.Attack:
                            var warning = attack!.Resume(response?.Selected);
                            response = null;
                            if (!attack.Completed)
                            { return Pending = warning is null ? null : new ParadropDecision.Attack(warning); }
                            bool blocked = attack.Blocked;
                            attack.Dispose();
                            attack = null;
                            if (blocked)
                            { return Complete(); }
                            landing = parent.Land(actor, target, entry!, call);
                            break;
                        case ParadropPhase.Capture:
                            var captureDecision = capture!.Resume(response);
                            response = null;
                            if (!capture.Completed)
                            { return Pending = CaptureDecision(captureDecision); }
                            failures.AddRange(capture.PresentationFailures);
                            capture.Dispose();
                            capture = null;
                            actor = parent.ContinuingActor();
                            Reveal();
                            break;
                        case ParadropPhase.Revelation:
                            var contact = revelation!.Resume(response);
                            response = null;
                            if (!revelation.Completed)
                            { return Pending = ContactDecision(contact); }
                            failures.AddRange(revelation.PresentationFailures);
                            revelation.Dispose();
                            revelation = null;
                            parent.Finish(actor, entry!.Origin);
                            return Complete();
                        default:
                            throw new InvalidOperationException("Unknown paradrop phase");
                    }
                }
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private static ParadropDecision? CaptureDecision(CityCaptureDecision? decision) => decision is null ? null : new ParadropDecision.Capture(decision);
        private static ParadropDecision? ContactDecision(DiplomaticContactDecision? decision) => decision is null ? null : new ParadropDecision.Contact(decision);
        private void DisposeChildren() { landing?.Dispose(); attack?.Dispose(); capture?.Dispose(); revelation?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
