using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.City;

public sealed partial class CaravanTrade
{
    public sealed partial class Operation : IDisposable
    {
        private readonly CaravanTrade parent;
        private readonly UnitSlot unit;
        private readonly CitySlot city;
        private readonly string call;
        private readonly bool entry;
        private CaravanPhase phase;
        private CaravanMenu? menu;
        private UnitType? type;
        private CivilizationElimination.Operation? deletion;
        private readonly List<Exception> failures = [];
        private bool disposed, faulted, advancing;
        public int? Result { get; private set; }
        public bool Completed => Result is not null;
        public CaravanPayment? Payment { get; private set; }
        public int? ReturnCargo { get; private set; }
        public CaravanDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        private string DeliveryCall => entry ? call + "/delivery" : call;
        internal Operation(CaravanTrade parent, UnitSlot unit, CitySlot city, string call, bool entry)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.unit = unit;
            this.city = city;
            this.call = call;
            this.entry = entry;
        }
        internal void SetReturnCargo(int value) => ReturnCargo = value;
        internal void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        private CaravanDecision? Complete(int value) { Result = value; phase = CaravanPhase.Completed; return Pending = null; }
        private void StartAction(int action)
        {
            if (action == (int)CaravanAction.Deliver)
            {
                Payment = parent.Prepare(unit, city, DeliveryCall);
                type = parent.Deliver(this, unit, city, Payment);
                deletion = parent.Delete(unit, DeliveryCall + "/delete");
                phase = CaravanPhase.DeliveryDeletion;
            }
            else if (action == (int)CaravanAction.HelpBuildWonder)
            {
                parent.Donate(this, unit, city);
                deletion = parent.Delete(unit, call + "/donation-delete");
                phase = CaravanPhase.DonationDeletion;
            }
            else
            {
                Complete(0);
            }
        }
        public CaravanDecision? Resume(int? answer = null) => ResumeDecision(answer is { } value ? new(value) : null);
        public CaravanDecision? ResumeDecision(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("A failed or executing caravan operation cannot resume");
            }

            if (Completed)
            {
                return null;
            }

            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                {
                    return Pending;
                }

                answer = Pending is null ? null : answer;
                Pending = null;
                while (true)
                {
                    switch (phase)
                    {
                        case CaravanPhase.Initial:
                            int action = entry ? parent.EntryAction(unit, city, out menu) : (int)CaravanAction.Deliver;
                            if (menu is not null)
                            { phase = CaravanPhase.Menu; return Pending = new CaravanDecision.Menu(menu); }
                            StartAction(action);
                            break;
                        case CaravanPhase.Menu:
                            menu = null;
                            StartAction(answer!.Value.Selected);
                            answer = null;
                            break;
                        case CaravanPhase.DonationDeletion:
                        case CaravanPhase.DeliveryDeletion:
                            var decision = deletion!.ResumeDecision(answer);
                            answer = null;
                            if (deletion.Result is null)
                            {
                                return Pending = ChildDecision(decision);
                            }

                            failures.AddRange(deletion.PresentationFailures);
                            deletion.Dispose();
                            deletion = null;
                            if (phase == CaravanPhase.DeliveryDeletion)
                            {
                                parent.FinishDelivery(this, city, Payment!, type!.Value, DeliveryCall);
                            }

                            return Complete(1);
                        case CaravanPhase.Completed:
                            return null;
                        default:
                            throw new InvalidOperationException("Unknown caravan phase");
                    }
                }
            }
            catch { faulted = true; deletion?.Dispose(); throw; }
            finally { advancing = false; }
        }
        private static CaravanDecision? ChildDecision(LifecycleDecision? decision) => decision is null ? null : new CaravanDecision.Lifecycle(decision);
        public void Dispose() { disposed = true; deletion?.Dispose(); }
    }
}
