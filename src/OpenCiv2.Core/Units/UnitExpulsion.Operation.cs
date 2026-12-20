using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public sealed partial class UnitExpulsion
{
    public sealed partial class Operation : IDisposable
    {
        private readonly UnitExpulsion parent;
        private readonly UnitSlot original, target;
        private readonly MovementContinuation movement;
        private readonly MovementStep step;
        private readonly int victim;
        private readonly string incomingCityName, genericDiplomatName, call;
        private readonly List<Exception> presentationFailures = [];
        private ExpulsionOffer? offer;
        private IEnumerator<bool>? applying;
        private bool started, disposed, faulted, advancing;
        public bool Completed { get; private set; }
        public bool Stopped { get; internal set; }
        public bool Expelled { get; internal set; }
        public int? Choice { get; private set; }
        public ExpulsionOffer? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => presentationFailures.AsReadOnly();
        internal Operation(UnitExpulsion parent, UnitSlot original, UnitSlot target, MovementContinuation movement, MovementStep step,
            int victim, string incomingCityName, string genericDiplomatName, string call)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            ArgumentNullException.ThrowIfNull(incomingCityName);
            ArgumentNullException.ThrowIfNull(genericDiplomatName);
            this.parent = parent;
            this.original = original;
            this.target = target;
            this.movement = movement;
            this.step = step;
            this.victim = victim;
            this.incomingCityName = incomingCityName;
            this.genericDiplomatName = genericDiplomatName;
            this.call = call;
        }
        internal void Present(Action action) { try { action(); } catch (Exception error) { presentationFailures.Add(error); } }
        public ExpulsionOffer? Resume(int? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("A failed or executing unit expulsion cannot resume");
            }

            if (Completed)
            {
                return null;
            }

            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (!started)
                {
                    started = true;
                    if (!parent.Admit(original, target, step, victim, incomingCityName, genericDiplomatName))
                    { Completed = true; return null; }
                    Choice = 0;
                    offer = parent.Offer(original, target, step.Owner, victim);
                    if (parent.Ask(step.Owner, victim))
                    {
                        return Pending = offer;
                    }
                }
                else if (Pending is not null)
                {
                    if (answer is null)
                    {
                        return Pending;
                    }

                    Choice = answer;
                    Pending = null;
                }
                applying ??= parent.Apply(this, original, target, movement, step, victim, incomingCityName, call, offer!, Choice!.Value);
                if (applying.MoveNext())
                { return null; }
                applying.Dispose();
                applying = null;
                Completed = true;
                return null;
            }
            catch { faulted = true; throw; }
            finally { advancing = false; }
        }
        public void Dispose()
        {
            disposed = true;
            applying?.Dispose();
        }
    }
}
