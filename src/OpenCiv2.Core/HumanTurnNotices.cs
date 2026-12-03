using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

/// <summary>P09 stock council information. New explanatory prose is permitted; this is not
/// the original opinion-keyed chapter selector. Reading it performs no city or AI work.</summary>
public sealed record CouncilSummary(int Civilization, int Cities, int Population, int Units, int Disorder,
    int Gold, int TaxRate, int ScienceRate, int Research, int Wars)
{
    public static CouncilSummary Prepare(GameState world, int owner)
    {
        if (owner < 0 || owner >= EntityLimits.Civilizations)
        { throw new ArgumentOutOfRangeException(nameof(owner)); }
        int cities = 0, population = 0, units = 0, disorder = 0, wars = 0;
        foreach (ref readonly var city in world.Entities.Cities.Scanned)
        {
            if (!city.Token.Occupied || city.Owner.Value != owner)
            { continue; }
            cities++;
            population = unchecked(population + city.Size);
            if (city.Flags.Disorder)
            { disorder++; }
        }
        foreach (ref readonly var unit in world.Entities.Units.Scanned)
        { if (unit.Token.Occupied && unit.Owner.Value == owner) { units++; } }
        ref readonly var civ = ref world.Civilizations[owner];
        for (int other = 1; other < EntityLimits.Civilizations; other++)
        { if (other != owner && civ.Treaties[other].War) { wars++; } }
        return new(owner, cities, population, units, disorder, civ.Gold, civ.TaxRate, civ.ScienceRate, civ.Researching, wars);
    }
}
public enum HumanTurnHint { FirstMove, FirstHelp, SecondHelp, OneCity, Expansion }
public abstract record HumanTurnNotice
{
    public sealed record CouncilInvitation(int Civilization, CityTarget? City, string CityName, int Year) : HumanTurnNotice;
    public sealed record Council(CouncilSummary Summary) : HumanTurnNotice;
    public sealed record Tutorial(int Civilization, HumanTurnHint Kind, CityTarget? City) : HumanTurnNotice;
}

/// <summary>F04 §8 notices before human movement, including when resumed upkeep was skipped.
/// The owner is the admitted local human. Council invitation draws are F04 gameplay samples;
/// stock council rendering consumes no samples or unrelated gameplay operations.</summary>
public sealed class HumanTurnNotices(GameState world, GameplayRandom random, Action<MapPoint> center)
{
    private GameState World => world;
    public Operation Begin(int owner, string call)
    {
        if (owner < 0 || owner >= EntityLimits.Civilizations)
        { throw new ArgumentOutOfRangeException(nameof(owner)); }
        return new(this, owner, call);
    }
    public Operation Restore(HumanTurnNoticeState saved)
    {
        ValidateState(saved);
        return new(this, saved);
    }
    public static void ValidateState(HumanTurnNoticeState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Owner is < 0 or >= EntityLimits.Civilizations || string.IsNullOrEmpty(saved.Call))
        { throw new ArgumentException("Invalid human turn notice identity"); }
        bool valid = saved.Pending switch
        {
            HumanTurnNotice.CouncilInvitation invitation => invitation.Civilization == saved.Owner && invitation.CityName is not null && Target(invitation.City),
            HumanTurnNotice.Council council => council.Summary is { } summary && summary.Civilization == saved.Owner,
            HumanTurnNotice.Tutorial tutorial => tutorial.Civilization == saved.Owner && Enum.IsDefined(tutorial.Kind)
                && (tutorial.Kind == HumanTurnHint.OneCity ? tutorial.City is not null && Target(tutorial.City) : tutorial.City is null),
            _ => false
        };
        if (!valid)
        { throw new ArgumentException("Invalid retained human turn notice"); }
        static bool Target(CityTarget? city) => city is null || city.Value.Slot.Value < EntityLimits.Cities && city.Value.Token.Occupied;
    }
    public sealed class Operation : IDisposable
    {
        private enum Phase { Start, Invitation, Council, FirstMove, FirstHelp, SecondHelp, OneCity, Expansion, Complete }
        private readonly HumanTurnNotices parent;
        private readonly int owner;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private Phase phase;
        private bool disposed, faulted, advancing;
        public bool Completed { get; private set; }
        public HumanTurnNotice? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        public bool CanCapture => !disposed && !faulted && !advancing && !Completed && Pending is not null;
        internal Operation(HumanTurnNotices parent, int owner, string call)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.owner = owner;
            this.call = call;
        }
        internal Operation(HumanTurnNotices parent, HumanTurnNoticeState saved) : this(parent, saved.Owner, saved.Call)
        {
            Pending = saved.Pending;
            phase = saved.Pending switch
            {
                HumanTurnNotice.CouncilInvitation => Phase.Invitation,
                HumanTurnNotice.Council => Phase.Council,
                HumanTurnNotice.Tutorial tutorial => tutorial.Kind switch
                {
                    HumanTurnHint.FirstMove => Phase.FirstMove,
                    HumanTurnHint.FirstHelp => Phase.FirstHelp,
                    HumanTurnHint.SecondHelp => Phase.SecondHelp,
                    HumanTurnHint.OneCity => Phase.OneCity,
                    HumanTurnHint.Expansion => Phase.Expansion,
                    _ => throw new ArgumentException("Invalid tutorial phase")
                },
                _ => throw new ArgumentException("Invalid human turn notice phase")
            };
            if (saved.PresentationFailed)
            { failures.Add(new InvalidOperationException("Retained human turn notice presentation failure")); }
        }
        public HumanTurnNoticeState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Human turn notices are not at a yielded boundary"); }
            return new(owner, call, Pending!, failures.Count != 0);
        }
        internal void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public HumanTurnNotice? Resume(int? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted)
            { throw new InvalidOperationException("Failed human turn notices cannot resume"); }
            if (Completed)
            { return null; }
            if (advancing)
            { throw new InvalidOperationException("Human turn notices are already advancing"); }
            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                { return Pending; }
                int reply = Pending is null ? 1 : answer!.Value;
                Pending = null;
                return Advance(reply);
            }
            catch { faulted = true; throw; }
            finally { advancing = false; }
        }
        private HumanTurnNotice Yield(HumanTurnNotice notice, Phase next)
        { phase = next; return Pending = notice; }
        private HumanTurnNotice? Advance(int reply)
        {
            var world = parent.World;
            switch (phase)
            {
                case Phase.Start:
                    if (world.Globals.Turn > 1 && (world.Globals.Turn - 1) % 50 == 0 && world.Globals.GameOptions.Council)
                    { return Yield(parent.Invitation(this, owner, call), Phase.Invitation); }
                    goto case Phase.Council;
                case Phase.Invitation:
                    if (reply == 0)
                    { return Yield(new HumanTurnNotice.Council(CouncilSummary.Prepare(world, owner)), Phase.Council); }
                    goto case Phase.Council;
                case Phase.Council:
                    if (!world.Globals.GameOptions.Tutorial)
                    { goto case Phase.Complete; }
                    if (world.Globals.Turn == 1)
                    { return Yield(new HumanTurnNotice.Tutorial(owner, HumanTurnHint.FirstMove, null), Phase.FirstMove); }
                    goto case Phase.FirstMove;
                case Phase.FirstMove:
                    if (world.Globals.Turn is 20 or 60)
                    { return Yield(new HumanTurnNotice.Tutorial(owner, HumanTurnHint.FirstHelp, null), Phase.FirstHelp); }
                    goto case Phase.FirstHelp;
                case Phase.FirstHelp:
                    if (world.Globals.Turn is 40 or 80)
                    { return Yield(new HumanTurnNotice.Tutorial(owner, HumanTurnHint.SecondHelp, null), Phase.SecondHelp); }
                    goto case Phase.SecondHelp;
                case Phase.SecondHelp:
                    if (world.Globals.Turn == 35 && world.Civilizations[owner].CityCount == 1 && world.Civilizations[owner].TotalCitySize > 2
                        && world.Civilizations[owner].UnitsActive[UnitTypeIds.Settlers] == 0 && world.Civilizations[owner].UnitsInProduction[UnitTypeIds.Settlers] == 0)
                    {
                        var city = CityQueries.Nearest(world, new(world.Map.Geometry.Width / 2, world.Map.Geometry.Height / 2), owner).Slot;
                        if (city is { } slot)
                        { return Yield(new HumanTurnNotice.Tutorial(owner, HumanTurnHint.OneCity, new(slot, world.Entities.Cities.At(slot).Token)), Phase.OneCity); }
                    }
                    else if (world.Globals.Turn - world.Civilizations[owner].LastCityTurn > 24 && world.Civilizations[owner].CityCount < 6
                        && world.Civilizations[owner].UnitsActive[UnitTypeIds.Settlers] == 0)
                    { return Yield(new HumanTurnNotice.Tutorial(owner, HumanTurnHint.Expansion, null), Phase.Expansion); }
                    goto case Phase.Complete;
                case Phase.OneCity:
                    world.Civilizations[owner].LastCityTurn = unchecked((short)(world.Globals.Turn - 25));
                    goto case Phase.Complete;
                case Phase.Expansion:
                    world.Civilizations[owner].LastCityTurn = world.Globals.Turn;
                    goto case Phase.Complete;
                case Phase.Complete:
                    phase = Phase.Complete;
                    Completed = true;
                    return null;
                default:
                    throw new InvalidOperationException("Unknown human turn notice phase");
            }
        }
        public void Dispose() { disposed = true; }
    }
    private HumanTurnNotice.CouncilInvitation Invitation(Operation op, int owner, string call)
    {
        CityTarget? selected = null;
        int best = -1;
        string name = "No city";
        MapPoint position = default;
        for (int i = 0; i < world.Entities.Cities.End; i++)
        {
            var slot = new CitySlot((ushort)i);
            if (!world.Entities.Cities.Live(slot) || world.Entities.Cities.At(slot).Owner.Value != owner)
            { continue; }
            int size = world.Entities.Cities.At(slot).Size;
            if (BuildingQueries.HasBuilding(world, slot, BuildingIds.Palace))
            { size = unchecked(size * 2); }
            int score = size <= 1 ? 0 : random.PrimaryModulo(new ChoiceKey("F04.council-city", call, i), size);
            if (score <= best)
            { continue; }
            best = score;
            selected = new(slot, world.Entities.Cities.At(slot).Token);
            name = world.Entities.Cities.At(slot).Name;
            position = world.Entities.Cities.At(slot).Position;
        }
        if (selected is not null)
        { op.Present(() => center(position)); }
        return new(owner, selected, name, world.Globals.Year);
    }
}

/// <summary>Inert yielded F04 notice and its continuation position. The enclosing owner
/// separately restores world/RNG and accepted input; restoration performs no presentation.</summary>
public sealed record HumanTurnNoticeState(int Owner, string Call, HumanTurnNotice Pending, bool PresentationFailed);
