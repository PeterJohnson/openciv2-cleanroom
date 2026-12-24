using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

/// <summary>Owned S02 scan locals at entry, retained dispatch text/technology/creation or completion. CityTaken
/// stores a live city slot; arbitrary name callbacks cannot be checkpointed.</summary>
public sealed record ScenarioTriggerState(EventTrigger Trigger, int Value, int Who, int Whom, CitySlot? City,
    string Call, bool Matched, int? Result, bool Wildcard, int Civilization, ScenarioDispatchState? Dispatch,
    OwnedList<string> PresentationFailures);

/// <summary>S02 §7 ordinary local trigger scans. Callers own Loaded, Music and phase gates;
/// actual event actions retain decisions before the next live record is inspected.</summary>
public sealed class ScenarioTriggers(GameState world, GameplayRandom random, Func<ScenarioDispatcher> dispatcher)
{
    public const int CityNameField = 1;
    private GameState World => world;
    public Operation BeginTurn(int turn, string call) => new(this, EventTrigger.Turn, turn, 0, 0, null, call);
    public Operation BeginInterval(int turn, string call) => new(this, EventTrigger.TurnInterval, turn, 0, 0, null, call);
    public Operation BeginRandom(string call) => new(this, EventTrigger.RandomTurn, 0, 0, 0, null, call);
    public Operation BeginLoaded(string call) => new(this, EventTrigger.ScenarioLoaded, 0, 0, 0, null, call);
    public Operation BeginTechnology(string call) => new(this, EventTrigger.ReceivedTechnology, 0, 0, 0, null, call);
    public Operation BeginKilled(CombatDeath death, string call) => new(this, EventTrigger.UnitKilled,
        death.Type.Value, death.Winner, death.Loser, null, call);
    public Operation BeginTaken(CitySlot city, int newOwner, int oldOwner, string call) =>
        new(this, EventTrigger.CityTaken, 0, newOwner, oldOwner, () => world.Entities.Cities.At(city).Name, call, city);
    public Operation BeginTaken(Func<string> liveName, int newOwner, int oldOwner, string call)
    {
        ArgumentNullException.ThrowIfNull(liveName);
        return new(this, EventTrigger.CityTaken, 0, newOwner, oldOwner, liveName, call);
    }
    public Operation Restore(ScenarioTriggerState saved)
    {
        ValidateState(saved);
        ScenarioDispatcher.Operation? child = saved.Dispatch is null ? null : dispatcher().Restore(saved.Dispatch);
        return new(this, saved.Trigger, saved.Value, saved.Who, saved.Whom,
            saved.City is { } city ? () => world.Entities.Cities.At(city).Name : null, saved.Call, saved.City, saved, child);
    }
    public static void ValidateState(ScenarioTriggerState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (string.IsNullOrEmpty(saved.Call) || saved.Trigger is not (EventTrigger.Turn or EventTrigger.TurnInterval
            or EventTrigger.RandomTurn or EventTrigger.ScenarioLoaded or EventTrigger.ReceivedTechnology
            or EventTrigger.UnitKilled or EventTrigger.CityTaken)
            || (saved.Trigger == EventTrigger.CityTaken) != (saved.City is not null)
            || saved.City is { } city && city.Value >= EntityLimits.Cities
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null))
        { throw new ArgumentException("Invalid scenario trigger state"); }
        if (saved.Dispatch is { } dispatch)
        {
            ScenarioDispatcher.ValidateState(dispatch);
            if (dispatch.Phase is not (ScenarioDispatchPhase.Text or ScenarioDispatchPhase.Technology or ScenarioDispatchPhase.Creation) || saved.Result is not null || !saved.Matched
                || saved.Wildcard && saved.Trigger != EventTrigger.ReceivedTechnology
                || saved.Civilization < 0 || saved.Civilization >= (saved.Wildcard ? EntityLimits.Civilizations : 1)
                || dispatch.Call != ChildCall(saved.Call, dispatch.EventIdentity, saved.Wildcard, saved.Civilization))
            { throw new ArgumentException("Invalid pending scenario trigger dispatch"); }
        }
        else if (saved.Wildcard || saved.Civilization != 0
            || saved.Result is null && (saved.Matched || saved.PresentationFailures.Count != 0)
            || saved.Result is not null && saved.Result != (saved.Matched ? 1 : 0))
        { throw new ArgumentException("Invalid scenario trigger progress"); }
    }
    private static string ChildCall(string call, ulong identity, bool wildcard, int civilization) =>
        call + "/event/" + identity + (wildcard ? "/receiver/" + civilization : "");
    private ScenarioDispatcher Dispatcher() => dispatcher();
    public sealed class Operation : IDisposable
    {
        private readonly ScenarioTriggers parent;
        private readonly EventTrigger trigger;
        private readonly int value, who, whom;
        private readonly Func<string>? name;
        private readonly CitySlot? city;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private ScenarioDispatcher.Operation? child;
        private Event? current;
        private int index, civilization;
        private bool entered, wildcard, matched, advancing, disposed, faulted;
        public int? Result { get; private set; }
        public LifecycleDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        public bool CanCapture => !disposed && !faulted && !advancing
            && (trigger != EventTrigger.CityTaken || city is { } slot && slot.Value < EntityLimits.Cities)
            && (child?.CanCapture ?? true);
        internal Operation(ScenarioTriggers parent, EventTrigger trigger, int value, int who, int whom, Func<string>? name,
            string call, CitySlot? city = null, ScenarioTriggerState? saved = null, ScenarioDispatcher.Operation? child = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.trigger = trigger;
            this.value = value;
            this.who = who;
            this.whom = whom;
            this.name = name;
            this.call = call;
            this.city = city;
            if (saved is null)
            { return; }
            Result = saved.Result;
            matched = saved.Matched;
            wildcard = saved.Wildcard;
            civilization = saved.Civilization;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            this.child = child;
            Pending = child?.Pending;
            if (saved.Dispatch is { } dispatch)
            {
                var events = parent.World.Events.Collection;
                current = events.Find(dispatch.EventIdentity)!; // Dispatcher.Restore validated this identity.
                while (!ReferenceEquals(events.At(index), current))
                { ++index; }
                entered = true;
            }
        }
        public ScenarioTriggerState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Scenario trigger has no supported checkpoint boundary"); }
            return new(trigger, value, who, whom, city, call, matched, Result,
                child is not null && wildcard, child is null ? 0 : civilization,
                child?.Capture(), new(failures.Select(error => error.Message)));
        }
        public LifecycleDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted)
            { throw new InvalidOperationException("A failed scenario trigger cannot resume"); }
            if (Result is not null)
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
                    if (!events.Contains(current))
                    { throw new InvalidOperationException("Scenario action invalidated the current event"); }
                    ++civilization;
                }
                if (!entered)
                {
                    current = events.At(index);
                    if (current.Values.Trigger != trigger)
                    { ++index; continue; }
                    // Capture once; publishing Whom does not end the first wildcard polling scan.
                    wildcard = trigger == EventTrigger.ReceivedTechnology && current.Values.WhomCiv == -2;
                    civilization = 0;
                    entered = true;
                }
                if (civilization >= (wildcard ? EntityLimits.Civilizations : 1))
                { ++index; entered = false; continue; }
                bool hit;
                if (trigger == EventTrigger.ReceivedTechnology)
                {
                    int receiver = wildcard ? civilization : current!.Values.WhomCiv;
                    hit = parent.World.Globals.CivsAlive.Contains(receiver & 31)
                        && CivilizationKnowledge.KnowsAdvance(parent.World.Civilizations, receiver, current!.Values.Technology);
                    if (hit && wildcard)
                    { current!.Values.WhomCiv = receiver; }
                }
                else
                { hit = parent.Matches(current!, trigger, value, who, whom, name, call); }
                if (!hit)
                { ++civilization; continue; }
                matched = true;
                child = parent.Dispatcher().Begin(current!, ChildCall(call, current!.Identity, wildcard, civilization));
            }
            Result = matched ? 1 : 0;
            return null;
        }
        public void Dispose() { disposed = true; child?.Dispose(); }
    }
    // S02 §7. A peer observing a completed round can evaluate these two
    // predicates without sampling, binding a selector or running actions.
    public static bool MatchesCalendar(EventTrigger trigger, int scheduled, int turn) => trigger switch
    {
        EventTrigger.Turn => scheduled == -1 || scheduled == turn,
        EventTrigger.TurnInterval => scheduled == 0 || Arithmetic.Remainder32(turn, scheduled) == 0,
        _ => false
    };

    private bool Matches(Event entry, EventTrigger trigger, int value, int who, int whom, Func<string>? name, string call)
    {
        switch (trigger)
        {
            case EventTrigger.Turn:
            case EventTrigger.TurnInterval:
                return MatchesCalendar(trigger, entry.Values.Turn, value);
            case EventTrigger.RandomTurn:
                int roll = 1;
                if (entry.Values.Denominator > 1)
                {
                    int code = random.PrimaryCode(new ChoiceKey("S02.random-turn", call + "/event/" + entry.Identity));
                    roll = unchecked(Arithmetic.Remainder32(code, entry.Values.Denominator) + 1);
                }
                return entry.Values.Denominator == roll;
            case EventTrigger.ScenarioLoaded:
                return true;
            case EventTrigger.UnitKilled:
                if (entry.Values.UnitType != value || !Selector(entry.Values.WhomCiv, whom) || !Selector(entry.Values.WhoCiv, who))
                { return false; }
                break;
            case EventTrigger.CityTaken:
                if (!string.Equals(entry.Strings[CityNameField].Value, name!(), StringComparison.OrdinalIgnoreCase)
                    || !Selector(entry.Values.WhoCiv, who) || !Selector(entry.Values.WhomCiv, whom))
                { return false; }
                break;
            default:
                throw new InvalidOperationException("Unknown ordinary scenario trigger");
        }
        if (entry.Values.WhoCiv == -2 || entry.Values.WhomCiv == -2)
        {
            if (entry.Values.WhoCiv == -2)
            { entry.Values.WhoCiv = who; }
            if (entry.Values.WhomCiv == -2)
            { entry.Values.WhomCiv = whom; }
            world.NetworkDecisions?.ScenarioStateChanged();
        }
        return true;
    }
    private static bool Selector(int stored, int actual) => stored == actual || stored == -2;
}
