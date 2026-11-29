using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

/// <summary>Resolved native operands. Classic events keep their separate live field reads.</summary>
public sealed record ScenarioUnitCreation(int Civilization, int Type, OwnedList<MapPoint> Locations, bool Veteran, string? Home)
{
    public void Validate()
    {
        if (Civilization is < 0 or >= EntityLimits.Civilizations || Type is < 0 or >= RuleLimits.UnitTypes
            || Locations is null || Locations.Count > 10 || Home?.Length > 256)
        { throw new ArgumentException("Invalid scenario unit creation operands"); }
    }
}

/// <summary>S02 §9 unit actions. Creation retains actual U01/W03 contact before its caller-owned
/// veteran/home assignments. MoveUnit assigns classic slot-selected orders; it does not move units.</summary>
public sealed partial class ScenarioUnitActions(GameState world, RuleTables rules, UnitCreation creation)
{
    private GameState World => world;
    private RuleTables Rules => rules;
    private UnitCreation Creation => creation;

    // F06's ordered event string fields: creation home is field 30.
    public const int HomeNameField = 30;
    public CreateOperation BeginCreate(Event entry, string call)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new(this, new EventInput(entry), call);
    }
    public CreateOperation BeginCreate(ScenarioUnitCreation input, string call)
    {
        input.Validate();
        return new(this, new ResolvedInput(input), call);
    }
    internal interface ICreateInput
    {
        int Owner { get; }
        int Type { get; }
        int Count { get; }
        MapPoint Location(int index);
        bool Veteran { get; }
        string? Home { get; }
    }
    private sealed class EventInput(Event entry) : ICreateInput
    {
        public Event Entry => entry;
        public int Owner => ScenarioActions.ResolveCivilization(entry, entry.Values.CreateOwnerCiv);
        public int Type => entry.Values.CreateUnitType;
        public int Count => entry.Values.CreateLocationCount;
        public MapPoint Location(int index) => entry.Values.CreateLocations[index];
        public bool Veteran => entry.Values.CreateVeteran;
        public string? Home => entry.Strings[HomeNameField].Present ? entry.Strings[HomeNameField].Value : null;
    }
    private sealed class ResolvedInput(ScenarioUnitCreation input) : ICreateInput
    {
        public ScenarioUnitCreation Input => input;
        public int Owner => input.Civilization;
        public int Type => input.Type;
        public int Count => input.Locations.Count;
        public MapPoint Location(int index) => input.Locations[index];
        public bool Veteran => input.Veteran;
        public string? Home => input.Home;
    }
    public sealed partial class CreateOperation : IDisposable
    {
        private readonly ScenarioUnitActions parent;
        private readonly ICreateInput input;
        private readonly string call;
        private UnitCreation.Operation? child;
        private int owner;
        private bool started, faulted, disposed, advancing;
        public int? Result { get; private set; }
        public bool Invoked { get; private set; }
        public UnitTarget? Created { get; private set; }
        public bool Completed => Result is not null;
        public DiplomaticContactDecision? Pending => child?.Pending;
        public IReadOnlyList<Exception> PresentationFailures => child?.PresentationFailures ?? [];
        internal CreateOperation(ScenarioUnitActions parent, ICreateInput input, string call, ScenarioUnitCreationState? saved = null)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.input = input;
            this.call = call;
            if (saved is not null)
            { RestoreSaved(saved); }
        }
        public DiplomaticContactDecision? Resume(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("Failed scenario creation cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                advancing = true;
                if (!started)
                {
                    started = true;
                    owner = input.Owner;
                    if (!parent.World.Globals.CivsAlive.Contains(owner & 31))
                    { Result = 0; return null; }
                    MapPoint? selected = null;
                    for (int i = 0; i < input.Count; ++i)
                    {
                        if (i >= 10)
                        { throw new InvalidOperationException("Scenario creation location exceeds supplied backing"); }
                        var point = input.Location(i);
                        if (!parent.World.Map.Geometry.InBounds(point))
                        { continue; }
                        if (parent.Rules.Units[input.Type].Domain == RuleDomain.Sea)
                        {
                            if (!parent.World.Map.TileAt(point).Ocean)
                            {
                                if (CityQueries.At(parent.World, point) is null
                                    || !parent.World.Entities.Cities.At(CityQueries.At(parent.World, point)!.Value).Flags.Coastal
                                    || parent.World.Map.CityOwner(point) != owner)
                                { continue; }
                            }
                        }
                        else
                        {
                            if (parent.World.Map.TileAt(point).Ocean && parent.Rules.Units[input.Type].Domain != RuleDomain.Air
                                || CityQueries.At(parent.World, point) is not null && parent.World.Map.CityOwner(point) != owner
                                || parent.World.Map.UnitOwner(point) is not null && parent.World.Map.UnitOwner(point) != owner)
                            { continue; }
                        }
                        selected = point;
                        break;
                    }
                    if (selected is not { } location)
                    { Result = 0; return null; }
                    // Do not let a wide invalid selector silently alias a byte-backed owner/type.
                    if (owner < 0 || owner >= EntityLimits.Civilizations || input.Type < 0 || input.Type >= RuleLimits.UnitTypes)
                    { throw new InvalidOperationException("Scenario creation requires backed owner and unit definitions"); }
                    Invoked = true;
                    child = parent.Creation.Begin(new((byte)input.Type), new((byte)owner), location, call + "/unit");
                }
                var decision = child!.Resume(reply);
                if (!child.Completed)
                { return decision; }
                if (child.Result is not { } created)
                { Result = 0; return null; }
                if (input.Veteran)
                { parent.World.Entities.Units.At(created).Flags.Veteran = true; }
                parent.World.Entities.Units.At(created).Home = null;
                if (input.Home is not null)
                {
                    for (int i = 0; i < parent.World.Entities.Cities.End; ++i)
                    {
                        ref readonly var city = ref parent.World.Entities.Cities.Storage[i];
                        if (!city.Token.Occupied || !string.Equals(city.Name, input.Home, StringComparison.OrdinalIgnoreCase))
                        { continue; }
                        if (city.Owner.Value == owner)
                        {
                            byte home = unchecked((byte)i);
                            parent.World.Entities.Units.At(created).Home = home == byte.MaxValue ? null : new(home);
                        }
                        break;
                    }
                }
                Created = child.Created;
                Result = 1;
                return null;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        public void Dispose() { disposed = true; child?.Dispose(); }
    }

    public int Move(Event entry)
    {
        MapKnowledge.RequireLocal(world);
        int owner = ScenarioActions.ResolveCivilization(entry, entry.Values.MoveOwnerCiv);
        if (!world.Globals.CivsAlive.Contains(owner & 31) || world.Globals.HumanPlayers.Contains(owner & 31))
        { return 0; }
        var rectangle = entry.Values.MoveRectangle;
        int count = world.Entities.Units.End, moved = 0;
        for (int i = count - 1; i >= 0; --i)
        {
            ref var unit = ref world.Entities.Units.Storage[i];
            if (entry.Values.MoveUnitType != i && entry.Values.MoveUnitType != -2
                || !CanOrder(world, rules, i, owner))
            { continue; }
            var point = unit.Position;
            if (!world.Map.Geometry.InBounds(point) || point.X < rectangle[0].X || point.X > rectangle[1].X
                || point.X > rectangle[2].X || point.X < rectangle[3].X || point.Y < rectangle[0].Y || point.Y < rectangle[1].Y
                || point.Y > rectangle[2].Y || point.Y > rectangle[3].Y)
            { continue; }
            AssignOrder(world, i, entry.Values.MoveTo);
            ++moved;
            if (moved >= entry.Values.MoveCount && entry.Values.MoveCount != -2)
            { break; }
        }
        return moved;
    }

    /// <summary>Native scenario command for one identified unit. Uses the S02 MoveUnit
    /// eligibility and assignment; the caller owns token and expected-owner validation.
    /// This assigns an AI order without executing movement or spending movement points.</summary>
    public static bool Order(GameState world, RuleTables rules, UnitSlot slot, int owner, MapPoint destination)
    {
        MapKnowledge.RequireLocal(world);
        if (owner is < 0 or >= EntityLimits.Civilizations || !world.Globals.CivsAlive.Contains(owner)
            || world.Globals.HumanPlayers.Contains(owner) || !CanOrder(world, rules, slot.Value, owner))
        { return false; }
        AssignOrder(world, slot.Value, destination);
        return true;
    }

    private static bool CanOrder(GameState world, RuleTables rules, int slot, int owner)
    {
        if (slot < 0 || slot >= world.Entities.Units.End)
        { return false; }
        ref readonly var unit = ref world.Entities.Units.Storage[slot];
        return unit.Token.Occupied && unit.Owner.Value == owner
            && unchecked((sbyte)rules.Units[unit.Type.Value].Attack) <= 98
            && unit.Orders != UnitOrder.AiIdle && (sbyte)unit.Orders <= 3 && unit.Orders != UnitOrder.Sleeping
            && world.Map.Geometry.InBounds(unit.Position);
    }

    private static void AssignOrder(GameState world, int slot, MapPoint destination)
    {
        ref var unit = ref world.Entities.Units.Storage[slot];
        unit.Orders = UnitOrder.GoTo;
        unit.AiTask = 55;
        unit.Destination = new(unchecked((short)destination.X), unchecked((short)destination.Y));
    }
}
