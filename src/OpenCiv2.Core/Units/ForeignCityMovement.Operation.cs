using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public sealed partial class ForeignCityMovement
{
    public sealed partial class Operation : IDisposable
    {
        private readonly ForeignCityMovement parent;
        private readonly UnitSlot original;
        private readonly MovementContinuation movement;
        private readonly MovementStep step;
        private readonly string call;
        private ForeignCityPhase phase;
        private int victim = -1;
        private AttackConfirmation.Operation? attack;
        private NuclearEffects.Operation? nuclear;
        private CivilizationElimination.Operation? loss;
        private readonly List<Exception> presentationFailures = [];
        private bool disposed, faulted, advancing;
        public ForeignCityResult? Result { get; private set; }
        public bool Completed => Result is not null;
        public ForeignCityDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => presentationFailures.AsReadOnly();
        internal Operation(ForeignCityMovement parent, UnitSlot original, MovementContinuation movement, MovementStep step, string call)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            if (step.City is null)
            {
                throw new ArgumentException("Foreign-city admission requires its captured city", nameof(step));
            }

            this.parent = parent;
            this.original = original;
            this.movement = movement;
            this.step = step;
            this.call = call;
        }
        private void Present(Action action) { try { action(); } catch (Exception error) { presentationFailures.Add(error); } }
        private ForeignCityDecision? Finish(bool proceed, int value = 0)
        { Result = new(proceed, value); phase = ForeignCityPhase.Completed; return Pending = null; }
        private static ForeignCityDecision? AttackDecision(AttackWarning? warning) => warning is null ? null : new ForeignCityDecision.Attack(warning);
        private static ForeignCityDecision? LossDecision(LifecycleDecision? decision) => decision is null ? null : new ForeignCityDecision.Lifecycle(decision);
        public ForeignCityDecision? Resume(int? answer = null) => ResumeDecision(answer is { } value ? new(value) : null);
        public ForeignCityDecision? ResumeDecision(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("A failed or executing foreign-city movement cannot resume");
            }

            if (Completed)
            {
                return null;
            }

            advancing = true;
            try
            {
                var world = parent.World;
                MapKnowledge.RequireLocal(world);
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
                        case ForeignCityPhase.Initial:
                            victim = world.Entities.Cities.At(step.City!.Value).Owner.Value;
                            bool human = world.Globals.HumanPlayers.Contains(step.Owner);
                            if (step.Domain != RuleDomain.Land && !(step.Domain == RuleDomain.Air && parent.Rule(movement.Unit).Range == 0))
                            {
                                if (unchecked((sbyte)parent.Rule(movement.Unit).Attack) < 99)
                                {
                                    movement.Unit = original;
                                    if (movement.Options.Prompt && movement.LocalHuman && human)
                                    {
                                        parent.Effects.CannotOccupy(new(world.Multiplayer.LocalHuman, new(original, parent.Unit(original).Token), parent.Rule(original).Identity.Name));
                                    }

                                    return Finish(false);
                                }
                                if (!movement.Options.Execute)
                                { movement.Unit = original; return Finish(false, 1); }
                                nuclear = parent.Nuclear.Begin(step.Owner, step.To, true, call + "/nuclear");
                                phase = ForeignCityPhase.Nuclear;
                                break;
                            }
                            var relation = world.Civilizations[step.Owner].Treaties[victim];
                            if (relation.Ceasefire || relation.Peace || relation.Alliance)
                            {
                                if (!human)
                                { parent.Unit(movement.Unit).Orders = UnitOrder.None; return Finish(false); }
                                if (movement.Options.Prompt && movement.LocalHuman)
                                {
                                    attack = parent.Confirmation.Begin(step.Owner, victim, new() { Ceasefire = true, Peace = true, Alliance = true });
                                    phase = ForeignCityPhase.Attack;
                                    break;
                                }
                            }
                            return Finish(true);
                        case ForeignCityPhase.Attack:
                            var warning = attack!.Resume(answer?.Selected);
                            answer = null;
                            if (!attack.Completed)
                            {
                                return Pending = AttackDecision(warning);
                            }

                            bool blocked = attack.Blocked;
                            attack.Dispose();
                            attack = null;
                            return Finish(!blocked);
                        case ForeignCityPhase.Nuclear:
                            var delivery = nuclear!.ResumeDecision(answer);
                            answer = null;
                            if (nuclear.Result is null)
                            {
                                return Pending = LossDecision(delivery);
                            }

                            presentationFailures.AddRange(nuclear.PresentationFailures);
                            if (nuclear.Result == 0)
                            { loss = parent.BeginLoss(movement.Unit.Value, call + "/intercept"); phase = ForeignCityPhase.Intercept; }
                            else
                            { world.Civilizations[step.Owner].AggressionCounter[victim] = 0; movement.Unit = original; }
                            nuclear.Dispose();
                            nuclear = null;
                            if (phase != ForeignCityPhase.Intercept)
                            {
                                return Finish(false);
                            }

                            break;
                        case ForeignCityPhase.Intercept:
                            var removed = loss!.ResumeDecision(answer);
                            answer = null;
                            if (loss.Result is null)
                            {
                                return Pending = LossDecision(removed);
                            }

                            presentationFailures.AddRange(loss.PresentationFailures);
                            Present(() => parent.Effects.Redraw(step.From));
                            loss.Dispose();
                            loss = null;
                            movement.Unit = original;
                            return Finish(false);
                        default:
                            throw new InvalidOperationException("Unknown foreign-city phase");
                    }
                }
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private void DisposeChildren() { attack?.Dispose(); nuclear?.Dispose(); loss?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
