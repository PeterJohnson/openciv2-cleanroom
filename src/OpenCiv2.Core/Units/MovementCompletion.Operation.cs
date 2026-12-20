using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public sealed partial class MovementCompletion
{
    public sealed partial class Operation : IDisposable
    {
        private readonly MovementCompletion parent;
        private readonly MovementContinuation movement;
        private readonly MovementStep step;
        private readonly MovementFinishInputs inputs;
        private readonly string call;
        private MovementCompletionPhase phase;
        private UnitSlot? finishing;
        private CityCapture.Operation? capture;
        private UnitRevelation.Operation? revelation;
        private SpecialMovementFinish.Operation? special;
        private HutEntry.Operation? hut;
        private LongMove.Operation? longMove;
        private readonly List<Exception> presentationFailures = [];
        private bool faulted, disposed, advancing;
        public int? Result { get; private set; }
        public bool Completed => Result is not null;
        public MovementCompletionDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => presentationFailures.AsReadOnly();
        private GameState World => parent.World;
        private UnitSlot Finishing => finishing ?? throw new InvalidOperationException("Movement finish has not started");
        internal Operation(MovementCompletion parent, MovementContinuation movement, MovementStep step, MovementFinishInputs inputs, string call)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.movement = movement;
            this.step = step;
            this.inputs = inputs;
            this.call = call;
        }
        private void Present(Action action) { try { action(); } catch (Exception error) { presentationFailures.Add(error); } }
        private static MovementCompletionDecision? CaptureDecision(CityCaptureDecision? decision) => decision is null ? null : new MovementCompletionDecision.Capture(decision);
        private static MovementCompletionDecision? ContactDecision(DiplomaticContactDecision? decision) => decision is null ? null : new MovementCompletionDecision.Contact(decision);
        private static MovementCompletionDecision? LossDecision(LifecycleDecision? decision) => decision is null ? null : new MovementCompletionDecision.Lifecycle(decision);
        private static MovementCompletionDecision? MapHutDecision(HutDecision? decision) => decision switch
        {
            HutCityVisit visit => new MovementCompletionDecision.Hut(visit),
            HutDecision.Grant grant => new MovementCompletionDecision.Grant(grant.Decision),
            HutDecision.Contact contact => new MovementCompletionDecision.Contact(contact.Decision),
            _ => null
        };
        public MovementCompletionDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("A failed or executing movement completion cannot resume");
            }

            if (Completed)
            {
                return null;
            }

            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(World);
                if (Pending is not null && answer is null)
                {
                    return Pending;
                }

                answer = Pending is null ? null : answer;
                Pending = null;
                while (!Completed)
                {
                    if (cleanupResult is { } result)
                    {
                        if (World.NetworkMovement?.Cleanup(step.Owner, movement.Origin) == false)
                        { return null; }
                        Result = MovementCleanup.Apply(World, parent.Rules, movement, step.Owner, result);
                        phase = MovementCompletionPhase.Completed;
                        break;
                    }
                    switch (phase)
                    {
                        case MovementCompletionPhase.Initial:
                            finishing = movement.Unit;
                            if (inputs.OrdinaryArrival)
                            {
                                if (step.Domain == RuleDomain.Land && inputs.OriginOcean && step.DestinationTerrain != Terrain.Ocean)
                                {
                                    int region = World.Map.TileAt(step.To).Region;
                                    ref var count = ref World.Civilizations[step.Owner].ContinentMilitary[region];
                                    count = unchecked((ushort)(count + 1));
                                }
                                if (step.City is { } city && step.DestinationOwner is { } victim && victim != step.Owner)
                                {
                                    parent.Unit(Finishing).Damage = 0;
                                    World.Globals.MovingUnit = Finishing;
                                    capture = parent.Services.Capture.Begin(city, step.Owner, 0, inputs.CaptureNumber, call + "/capture");
                                    phase = MovementCompletionPhase.Capture;
                                    break;
                                }
                            }
                            BeginRevelation();
                            break;
                        case MovementCompletionPhase.Capture:
                            var captured = capture!.Resume(answer);
                            answer = null;
                            if (!capture.Completed)
                            {
                                return Pending = CaptureDecision(captured);
                            }

                            presentationFailures.AddRange(capture.PresentationFailures);
                            finishing = World.Globals.MovingUnit ?? throw new InvalidOperationException("Capture did not retain a finishing moving unit");
                            movement.Unit = Finishing;
                            capture.Dispose();
                            capture = null;
                            BeginRevelation();
                            break;
                        case MovementCompletionPhase.Bottom:
                            if (!World.RemoteEntities!.Bottom(Finishing))
                            { return null; }
                            Reveal();
                            break;
                        case MovementCompletionPhase.Revelation:
                            var contact = revelation!.Resume(answer);
                            answer = null;
                            if (!revelation.Completed)
                            {
                                return Pending = ContactDecision(contact);
                            }

                            presentationFailures.AddRange(revelation.PresentationFailures);
                            revelation.Dispose();
                            revelation = null;
                            Present(() => parent.Effects.CityUnitsChanged(new(Finishing, parent.Unit(Finishing).Token), step.From));
                            if (World.Multiplayer.LocalHuman != step.Owner && inputs.LocalSeen && !World.Globals.GameOptions.SkipEnemyPauses)
                            {
                                Present(() => parent.Effects.PauseEnemyMovement(!World.Globals.GameOptions.EnemyMoves || inputs.Unanimated ? 10 : 15));
                            }

                            if (parent.Rule(Finishing).Domain == RuleDomain.Air)
                            { special = parent.Services.Special.BeginAircraft(movement, step.To, call + "/aircraft"); phase = MovementCompletionPhase.Aircraft; }
                            else
                            {
                                BeginCoast();
                            }

                            break;
                        case MovementCompletionPhase.Aircraft:
                        case MovementCompletionPhase.Coast:
                            var loss = special!.ResumeDecision(answer);
                            answer = null;
                            if (!special.Completed)
                            {
                                return Pending = LossDecision(loss);
                            }

                            presentationFailures.AddRange(special.PresentationFailures);
                            bool stopped = special.Stopped;
                            special.Dispose();
                            special = null;
                            if (stopped)
                            {
                                Finish(inputs.PriorResult);
                            }
                            else if (phase == MovementCompletionPhase.Aircraft)
                            {
                                BeginCoast();
                            }
                            else if (inputs.HasHut && parent.Rule(Finishing).Domain == RuleDomain.Land)
                            { hut = parent.Services.Huts.Begin(Finishing, movement, call + "/hut"); phase = MovementCompletionPhase.Hut; }
                            else
                            {
                                BeginLongMove();
                            }

                            break;
                        case MovementCompletionPhase.Hut:
                            var reward = hut!.ResumeDecision(answer);
                            answer = null;
                            if (!hut.Completed)
                            {
                                return Pending = MapHutDecision(reward);
                            }

                            presentationFailures.AddRange(hut.PresentationFailures);
                            hut.Dispose();
                            hut = null;
                            BeginLongMove();
                            break;
                        case MovementCompletionPhase.LongMove:
                            var warning = longMove!.Resume(answer?.Selected);
                            answer = null;
                            if (!longMove.Completed)
                            {
                                return Pending = warning is null ? null : new MovementCompletionDecision.LongMove(warning);
                            }

                            longMove.Dispose();
                            longMove = null;
                            parent.Unit(Finishing).LastDirection = unchecked((byte)step.Direction);
                            Finish(1);
                            break;
                        default:
                            throw new InvalidOperationException("Unknown movement finish phase");
                    }
                }
                return null;
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private void BeginRevelation()
        {
            if (inputs.OrdinaryArrival)
            {
                int observer = World.Multiplayer.LocalHuman;
                if (step.Owner == 0 && step.DestinationTerrain != Terrain.Ocean && World.Map.TileAt(step.To).RevealedTo.Contains(observer)
                    && !parent.Unit(Finishing).Visibility.Contains(step.Owner) && parent.Unit(Finishing).Owner.Value != step.Owner)
                {
                    var nearest = CityQueries.Nearest(World, step.To).Slot;
                    if (nearest is { } nearby && World.Entities.Cities.At(nearby).Owner.Value == observer)
                    {
                        for (int current = parent.Stacks.First(Finishing.Value); current >= 0; current = parent.Stacks.Next(current))
                        {
                            World.Entities.Units.Storage[current].Visibility = World.Entities.Units.Storage[current].Visibility.Union(World.Map.TileAt(step.To).RevealedTo);
                        }
                    }
                }
                parent.Services.Transport.ArriveInPort(Finishing, inputs.OriginOcean, step.City, step.Owner);
            }
            movement.Unit = Finishing;
            if (parent.Unit(Finishing).Next is not null && parent.Rule(Finishing).Attack == 0)
            {
                if (World.RemoteEntities != null)
                {
                    phase = MovementCompletionPhase.Bottom;
                    return;
                }
                parent.Stacks.MoveToBottom(Finishing.Value, false);
            }

            Reveal();
        }
        private void Reveal()
        {
            revelation = parent.Services.Revelation.Begin(Finishing.Value, true, call + "/revelation");
            phase = MovementCompletionPhase.Revelation;
        }
        private void BeginCoast()
        { special = parent.Services.Special.BeginCoastBound(movement, step.Owner, step.To, call + "/coast"); phase = MovementCompletionPhase.Coast; }
        private void BeginLongMove()
        {
            movement.Unit = Finishing;
            parent.Services.Transport.Explore(movement, step.Owner, step.Domain, step.To);
            if (inputs.Boarding)
            {
                presentationFailures.AddRange(parent.Services.Transport.Board(Finishing, step.To));
            }

            longMove = parent.Services.LongMove.Begin(Finishing, step.Direction, movement.LocalHuman);
            phase = MovementCompletionPhase.LongMove;
        }
        private int? cleanupResult;
        private void Finish(int result)
        { movement.Unit = Finishing; cleanupResult = result; }
        private void DisposeChildren() { capture?.Dispose(); revelation?.Dispose(); special?.Dispose(); hut?.Dispose(); longMove?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
