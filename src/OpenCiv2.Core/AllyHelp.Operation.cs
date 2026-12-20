using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class AllyHelp
{
    public sealed partial class Operation : IDisposable
    {
        private readonly AllyHelp parent;
        private readonly int ally, enemy;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private AllyHelpPhase phase;
        private IEnumerator<bool>? cancellation;
        private int? local;
        private EmissaryReception.Operation? reception;
        private bool disposed, faulted, advancing;
        private GameState World => parent.World;
        public bool Completed => phase == AllyHelpPhase.Completed;
        public bool Admitted { get; private set; }
        public bool Helped { get; private set; }
        public AllyHelpDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(AllyHelp parent, int ally, int enemy, string call, AllyHelpState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.ally = ally;
            this.enemy = enemy;
            this.call = call;
            if (saved is not null)
            { RestoreSaved(saved); }
        }
        private void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public AllyHelpDecision? Resume(int? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or advancing ally-help request cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(World);
                if (Pending is not null && answer is null)
                { return Pending; }
                if (Pending is null)
                { answer = null; }
                var previous = Pending;
                Pending = null;
                advancing = true;
                return Pending = Advance(answer, previous);
            }
            catch { faulted = true; cancellation?.Dispose(); reception?.Dispose(); throw; }
            finally { advancing = false; }
        }
        private AllyHelpDecision? Advance(int? answer, AllyHelpDecision? previous)
        {
            while (!Completed)
            {
                if (cancellation != null)
                {
                    if (cancellation.MoveNext())
                    { return null; }
                    cancellation.Dispose();
                    cancellation = null;
                    Complete();
                    break;
                }
                switch (phase)
                {
                    case AllyHelpPhase.Initial:
                        local = World.Multiplayer.LocalHuman;
                        if (!World.Globals.HumanPlayers.Contains(local.Value) || !World.Civilizations[ally].Treaties[local.Value].Alliance
                            || World.Civilizations[local.Value].Treaties[enemy].Alliance || World.Civilizations[local.Value].Treaties[enemy].War)
                        { phase = AllyHelpPhase.Completed; break; }
                        Admitted = true;
                        reception = parent.Emissaries.Begin(local.Value, ally, null, call + "/emissary");
                        phase = AllyHelpPhase.Emissary;
                        break;
                    case AllyHelpPhase.Emissary:
                        var received = reception!.Resume(answer);
                        answer = null;
                        if (reception.Accepted is null)
                        { return received is null ? null : new AllyHelpDecision.Emissary(received); }
                        bool accepted = reception.Accepted.Value;
                        failures.AddRange(reception.PresentationFailures);
                        reception.Dispose();
                        reception = null;
                        if (!accepted)
                        {
                            DiplomaticAttitudes.Adjust(World, ally, local!.Value, 100);
                            Complete();
                            break;
                        }
                        phase = AllyHelpPhase.Demand;
                        return new AllyHelpDecision.Demand(new(local!.Value, parent.Party(ally), parent.Party(enemy)));
                    case AllyHelpPhase.Demand:
                        if (answer != 1)
                        {
                            int payment = parent.Payment(ally, enemy);
                            if (payment != 0)
                            {
                                phase = AllyHelpPhase.Bonus;
                                return new AllyHelpDecision.Bonus(new(local!.Value, parent.Party(ally), parent.Party(enemy), payment));
                            }
                        }
                        FinishReply(answer!.Value);
                        break;
                    case AllyHelpPhase.Bonus:
                        if (answer == 1)
                        {
                            int payment = ((AllyHelpDecision.Bonus)previous!).Request.Payment;
                            World.Civilizations[ally].Gold = unchecked(World.Civilizations[ally].Gold - payment);
                            World.Civilizations[local!.Value].Gold = unchecked(World.Civilizations[local.Value].Gold + payment);
                            Present(parent.Effects.RefreshStatus);
                        }
                        FinishReply(answer!.Value);
                        break;
                    default:
                        throw new InvalidOperationException("Unknown ally-help phase");
                }
            }
            return null;
        }
        private void FinishReply(int answer)
        {
            int recipient = local!.Value;
            if (answer == 1)
            { parent.War.Declare(recipient, enemy, ally); Helped = true; }
            else
            {
                parent.Effects.DidNotHelp(new(recipient, parent.Party(ally), parent.Party(enemy)));
                if (World.Diplomacy.Attitude < 51)
                { DiplomaticAttitudes.Adjust(World, ally, recipient, 100); }
                else
                {
                    cancellation = parent.War.CancelAllianceSteps(recipient, ally).GetEnumerator();
                    return;
                }
            }
            Complete();
        }
        private void Complete()
        {
            if (parent.Emissaries.Reset() is { } error)
            { failures.Add(error); }
            phase = AllyHelpPhase.Completed;
        }
        public void Dispose() { disposed = true; cancellation?.Dispose(); reception?.Dispose(); }
    }
}
