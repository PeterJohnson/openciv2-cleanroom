using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public sealed record MovementDispatchInputs(MovementViewerInputs Viewers,
    int CityArgument, int CaptureNumber, string CityName, string DiplomatName,
    string CombatArgument, int RoundBudget = 64);
public sealed record MovementDispatchServices(LandEntry Land, ForeignUnitMovement ForeignUnit,
    TransportMovement Transport, ForeignCityMovement ForeignCity, MovementCharge Charge,
    MovementRelocation Relocation, MovementCompletion Completion);
public abstract record MovementDecision
{
    public sealed record Land(LandEntryDecision Decision) : MovementDecision;
    public sealed record ForeignUnit(ForeignUnitDecision Decision) : MovementDecision;
    public sealed record Landfall(LandfallChoice Choice, UnitSlot? Passenger, MapPoint Destination) : MovementDecision;
    public sealed record ForeignCity(ForeignCityDecision Decision) : MovementDecision;
    public sealed record Finish(MovementCompletionDecision Decision) : MovementDecision;
}
public interface IMovementDispatcherEffects
{
    void StopBlinking();
    void CannotBoard(UnitSlot mover, MapPoint target) { }
    void Exhausted(UnitSlot mover, MapPoint target) { }
    void NotOnMap(int recipient, UnitTarget unit);
}

/// <summary>U02 local dispatcher with actual ordered children and retained landfall restarts.
/// Session admits pending commands before Begin; cosmetic message pumping is not a gameplay callback.
/// Network authority remains outside this local dispatcher.</summary>
public sealed partial class MovementDispatcher(GameState world, RuleTables rules, StackOperations stacks,
    MovementDispatchServices services, IMovementDispatcherEffects effects)
{
    private GameState World => world;
    private MovementCompletion Completion => services.Completion;
    private ref Unit Unit(UnitSlot slot) => ref world.Entities.Units.At(slot);
    public Operation Begin(UnitSlot? unit, int direction, MovementOptions options, MovementDispatchInputs inputs, string call) =>
        new(this, unit, direction, options, inputs, call);

    public sealed partial class Operation : IDisposable
    {
        private readonly MovementDispatcher parent;
        private readonly IEnumerator<MovementDecision?> steps;
        private readonly List<Exception> failures = [];
        private ResearchReply? reply;
        private bool faulted, disposed, advancing, restoredFinish;
        internal MovementCompletion.Operation? Finish { get; set; }
        public int? Result { get; internal set; }
        public bool Completed => Result is not null;
        public MovementDecision? Pending { get; private set; }
        public MovementContinuation? Movement { get; internal set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(MovementDispatcher parent, UnitSlot? unit, int direction, MovementOptions options, MovementDispatchInputs inputs, string call)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(inputs.RoundBudget);
            this.parent = parent;
            steps = parent.Execute(this, unit, direction, options, inputs, call).GetEnumerator();
        }
        internal ResearchReply? TakeReply() { var answer = reply; reply = null; return answer; }
        internal void Report(IEnumerable<Exception> errors) => failures.AddRange(errors);
        internal void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public MovementDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing movement dispatcher cannot resume"); }
            if (Result != null)
            { return null; }
            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                { return Pending; }
                reply = Pending is null ? null : answer;
                Pending = null;
                if (steps.MoveNext())
                { return Pending = steps.Current; }
                steps.Dispose();
                return null;
            }
            catch { faulted = true; steps.Dispose(); throw; }
            finally { advancing = false; }
        }
        public void Dispose()
        {
            if (disposed)
            { return; }
            disposed = true;
            steps.Dispose();
            Finish?.Dispose();
            ReleaseRestoredLease();
        }
        internal void ReleaseRestoredLease()
        {
            if (!restoredFinish)
            { return; }
            parent.World.UnitMovementActive = false;
            restoredFinish = false;
        }
    }
    private IEnumerable<MovementDecision?> Execute(Operation operation, UnitSlot? requested, int direction,
        MovementOptions options, MovementDispatchInputs inputs, string call)
    {
        if (world.UnitMovementActive || requested is not { } initial || Unit(initial).Position.X < 0 || Unit(initial).Position.Y < 0)
        { operation.Result = 0; yield break; }
        world.UnitMovementActive = true;
        try
        {
            var movement = new MovementContinuation(initial, 0, default) { Options = options };
            operation.Movement = movement;
            for (int iteration = 0; ; ++iteration)
            {
                UnitSlot original = movement.Unit;
                if (movement.Options.Prompt)
                { operation.Present(effects.StopBlinking); }
                movement.UnitBound = world.Entities.Units.End;
                world.Globals.TransientFlags.AttitudeDirty = true;
                var from = Unit(original).Position;
                movement.Origin = from;
                var to = direction < 0 ? from : MapNeighborhoods.Offset(world.Map.Geometry, from,
                    MapNeighborhoods.Directions[direction], world.Globals.Rules.FlatWorld);
                var domain = rules.Units[Unit(original).Type.Value].Domain;
                int owner = unchecked((sbyte)Unit(original).Owner.Value);
                if (CityQueries.At(world, from) is null)
                { world.Map.Mutate(new TileChange.Owner(from, unchecked((byte)owner)), synchronize: true); }
                movement.LocalHuman = !world.Multiplayer.Saved.AutoplayActive && world.Multiplayer.LocalHuman == owner;
                if (!world.Map.Geometry.InBounds(to))
                {
                    if (movement.Options.Prompt && movement.LocalHuman)
                    { effects.NotOnMap(owner, new(original, Unit(original).Token)); }
                    movement.Unit = original;
                    if (Unit(original).Flags.Automated)
                    { UnitMovement.Exhaust(world, rules, ref Unit(original)); }
                    while (!Stop(0))
                    { yield return null; }
                    yield break;
                }
                if (direction >= 0 && world.Multiplayer.Saved.Simultaneous && world.Globals.HumanPlayers.Contains(owner)
                    && world.NetworkMovement is { } network)
                {
                    bool? granted;
                    while ((granted = network.Lock(owner, from, to)) == null)
                    {
                        yield return null;
                    }
                    if (!granted.Value)
                    {
                        if (Unit(original).Flags.Automated)
                        {
                            UnitMovement.Exhaust(world, rules, ref Unit(original));
                        }
                        while (!Stop(0))
                        { yield return null; }
                        yield break;
                    }
                }
                bool originOcean = world.Map.TileAt(from).Ocean;
                var terrain = world.Map.TileAt(to).Terrain;
                int? destinationOwner = world.Map.CityOrUnitOwner(to);
                int first = stacks.FirstAt(to);
                UnitSlot? target = first < 0 ? null : new((ushort)first);
                if (target is { } occupant)
                { destinationOwner = unchecked((sbyte)Unit(occupant).Owner.Value); }
                var city = CityQueries.At(world, to);
                if (city is { } citySlot)
                { destinationOwner = unchecked((sbyte)world.Entities.Cities.At(citySlot).Owner.Value); }
                var step = new MovementStep(owner, domain, from, to, terrain, direction, target, destinationOwner, city);
                string iterationCall = call + "/" + iteration;
                bool ordinary = direction >= 0, boarding = false;
                if (direction < 0)
                { UnitMovement.Exhaust(world, rules, ref Unit(original)); }
                else
                {
                    Unit(original).Flags.Moved = true;
                    if (domain == RuleDomain.Land)
                    {
                        using var land = services.Land.Begin(original, movement, step, originOcean, inputs.CityArgument, iterationCall + "/land");
                        while (!land.Completed)
                        {
                            if (land.Resume(operation.TakeReply()) is { } pending)
                            { yield return new MovementDecision.Land(pending); }
                            else if (!land.Completed)
                            { yield return null; }
                        }
                        operation.Report(land.PresentationFailures);
                        if (land.Result!.Stopped)
                        { while (!Stop(0)) { yield return null; } yield break; }
                        step = step with { DestinationOwner = land.Result.DestinationOwner };
                    }
                    if (domain == RuleDomain.Land && terrain == Terrain.Ocean)
                    {
                        movement.Unit = original;
                        if (step.DestinationOwner != owner || stacks.SpareTransportCapacity(target?.Value ?? -1, rules) <= 0)
                        {
                            if (movement.LocalHuman && movement.Options.Prompt)
                            {
                                operation.Present(() => effects.CannotBoard(original, to));
                            }

                            while (!Stop(0))
                            { yield return null; }
                            yield break;
                        }
                        boarding = true;
                    }
                    if (target is { } foreign && unchecked((sbyte)Unit(foreign).Owner.Value) != owner)
                    {
                        using var entry = services.ForeignUnit.Begin(original, foreign, movement, step, originOcean,
                            inputs.CityName, inputs.DiplomatName, inputs.CombatArgument, iterationCall + "/foreign-unit", inputs.RoundBudget);
                        while (!entry.Completed)
                        {
                            if (entry.Resume(operation.TakeReply()) is { } pending)
                            { yield return new MovementDecision.ForeignUnit(pending); }
                            else if (!entry.Completed)
                            { yield return null; }
                        }
                        operation.Report(entry.PresentationFailures);
                        if (!entry.Result!.Finish)
                        { while (!Stop(entry.Result.Value)) { yield return null; } yield break; }
                        step = step with { To = entry.Result.Destination };
                        ordinary = false;
                    }
                    else if (domain == RuleDomain.Sea && terrain != Terrain.Ocean && city is null)
                    {
                        using var landfall = services.Transport.BeginLandfall(original, movement);
                        while (!landfall.Completed)
                        {
                            var reply = operation.TakeReply();
                            if (landfall.Resume(reply?.Selected) is { } pending)
                            { yield return new MovementDecision.Landfall(pending, landfall.SelectedPassenger, step.To); }
                        }
                        if (landfall.Restart)
                        { yield return null; continue; }
                        while (!Stop(0))
                        { yield return null; }
                        yield break;
                    }
                    else if (city is { } foreignCity && unchecked((sbyte)world.Entities.Cities.At(foreignCity).Owner.Value) != owner)
                    {
                        using var entry = services.ForeignCity.Begin(original, movement, step, iterationCall + "/foreign-city");
                        while (!entry.Completed)
                        {
                            if (entry.ResumeDecision(operation.TakeReply()) is { } pending)
                            { yield return new MovementDecision.ForeignCity(pending); }
                            else if (!entry.Completed)
                            { yield return null; }
                        }
                        operation.Report(entry.PresentationFailures);
                        if (!entry.Result!.Proceed)
                        { while (!Stop(entry.Result.Value)) { yield return null; } yield break; }
                    }
                }
                bool hut = false;
                // Without relocation publication there is no optional enemy pause to schedule.
                bool seen = false;
                int unanimated = 0;
                if (ordinary)
                {
                    var charged = services.Charge.Apply(movement.Unit, step, movement.Options, movement.LocalHuman, iterationCall + "/charge");
                    if (!charged.Proceed)
                    {
                        if (movement.LocalHuman && movement.Options.Prompt &&
                            charged.Outcome is MovementChargeOutcome.NoMovement or MovementChargeOutcome.PartialFailure)
                        {
                            operation.Present(() => effects.Exhausted(original, to));
                        }

                        while (!Stop(charged.ReturnValue))
                        { yield return null; }
                        yield break;
                    }
                    var moved = services.Relocation.Apply(movement.Unit, step, originOcean, charged.Cost, inputs.Viewers with { Unanimated = 0 });
                    if (moved.Continue is { } resumeRelocation)
                    {
                        MovementRelocationResult? completed;
                        while ((completed = resumeRelocation()) == null)
                        { yield return null; }
                        moved = completed;
                    }
                    while (world.NetworkMovement?.WaitingForStack == true)
                    {
                        yield return null;
                    }
                    operation.Report(moved.PresentationFailures);
                    hut = moved.HasHut;
                    seen = moved.LocalSeen;
                    unanimated = moved.Unanimated;
                }
                using var finish = services.Completion.Begin(movement, step,
                    new(ordinary, originOcean, hut, boarding, 0, seen, unanimated != 0, inputs.CaptureNumber), iterationCall + "/finish");
                operation.Finish = finish;
                while (!finish.Completed)
                {
                    if (finish.Resume(operation.TakeReply()) is { } pending)
                    { yield return new MovementDecision.Finish(pending); }
                    else if (!finish.Completed)
                    { yield return null; }
                }
                operation.Report(finish.PresentationFailures);
                operation.Result = finish.Result;
                operation.Finish = null;
                yield break;

                bool Stop(int result)
                {
                    if (world.NetworkMovement?.Cleanup(owner, movement.Origin) == false)
                    { return false; }
                    operation.Result = MovementCleanup.Apply(world, rules, movement, owner, result);
                    return true;
                }
            }
        }
        finally { world.UnitMovementActive = false; }
    }
}
