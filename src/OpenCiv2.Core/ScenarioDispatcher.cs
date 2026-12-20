using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum ScenarioDispatchPhase { Initial, Text, Completed, PreviouslyConsumed, Technology, Creation }

/// <summary>Owned S02 dispatch continuation at entry, supported child decisions or completion.
/// Restore requires the matching world/event image and retains the actual creation/grant child.</summary>
public sealed record ScenarioDispatchState(ulong EventIdentity, string Call, ScenarioDispatchPhase Phase,
    ScenarioText? Text, OwnedList<string> PresentationFailures)
{
    public ScenarioGrantState? Technology { get; init; }
    public ScenarioUnitCreationState? Creation { get; init; }
}

/// <summary>S02 §8 retained action dispatch with actual gameplay children. No early consumption
/// or recursion guard: each reached action and the final JustOnce flag are read live.</summary>
public sealed class ScenarioDispatcher(GameState world, ScenarioUnitActions units, ScenarioTerrain terrain,
    ScenarioCivilizationActions civilizations, ScenarioDestruction destruction, ScenarioPresentationActions presentation)
{
    private GameState World => world;
    private ScenarioUnitActions Units => units;
    private ScenarioTerrain Terrain => terrain;
    private ScenarioCivilizationActions Civilizations => civilizations;
    private ScenarioDestruction Destruction => destruction;
    private ScenarioPresentationActions Presentation => presentation;
    public Operation Begin(Event entry, string call) => new(this, entry, call);
    public Operation Restore(ScenarioDispatchState saved)
    {
        ValidateState(saved);
        var entry = world.Events.Collection.Find(saved.EventIdentity)
            ?? throw new ArgumentException("Scenario dispatch event is absent from the restored world");
        return new(this, entry, saved.Call, saved);
    }
    public static void ValidateState(ScenarioDispatchState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.EventIdentity == 0 || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || (saved.Phase == ScenarioDispatchPhase.Text) != (saved.Text is not null)
            || (saved.Phase == ScenarioDispatchPhase.Technology) != (saved.Technology is not null)
            || (saved.Phase == ScenarioDispatchPhase.Creation) != (saved.Creation is not null)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase is ScenarioDispatchPhase.Initial or ScenarioDispatchPhase.PreviouslyConsumed && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid scenario dispatch state"); }
        if (saved.Creation is { } creation)
        {
            ScenarioUnitActions.ValidateState(creation);
            if (creation.Phase != ScenarioUnitCreationPhase.Creation || creation.EventIdentity != saved.EventIdentity
                || creation.Call != saved.Call + "/create")
            { throw new ArgumentException("Invalid pending scenario creation"); }
        }
        if (saved.Technology is { } technology)
        {
            ScenarioCivilizationActions.ValidateGrantState(technology);
            if (!technology.Started || technology.Result is not null || technology.EventIdentity != saved.EventIdentity
                || technology.Call != saved.Call + "/technology")
            { throw new ArgumentException("Invalid pending scenario technology"); }
        }
        if (saved.Text is { } text && (text.Recipient is < 0 or >= EntityLimits.Civilizations
            || text.Lines is null || text.Lines.Any(line => line is null)))
        { throw new ArgumentException("Invalid retained scenario text"); }
    }
    public sealed class Operation : IDisposable
    {
        private readonly ScenarioDispatcher parent;
        private readonly Event entry;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private ScenarioUnitActions.CreateOperation? creation;
        private ScenarioTerrain.Operation? terrain;
        private ScenarioDestruction.Operation? destruction;
        private ScenarioCivilizationActions.GrantOperation? grant;
        private bool started, advancing, disposed, faulted;
        private int nextAction;
        public int? Result { get; private set; }
        public LifecycleDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        public bool CanCapture => !disposed && !faulted && !advancing && (creation?.CanCapture ?? true) && terrain is null
            && destruction is null && (grant?.CanCapture ?? true) && parent.World.Events.Collection.Contains(entry);
        internal Operation(ScenarioDispatcher parent, Event entry, string call, ScenarioDispatchState? saved = null)
        {
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.entry = entry;
            this.call = call;
            if (saved is null)
            { return; }
            started = saved.Phase != ScenarioDispatchPhase.Initial;
            nextAction = saved.Phase == ScenarioDispatchPhase.Text ? ScenarioActions.Order.TakeWhile(action => action != ScenarioAction.Text).Count() + 1
                : saved.Phase == ScenarioDispatchPhase.Technology ? ScenarioActions.Order.TakeWhile(action => action != ScenarioAction.GiveTechnology).Count() + 1
                : saved.Phase == ScenarioDispatchPhase.Creation ? ScenarioActions.Order.TakeWhile(action => action != ScenarioAction.CreateUnit).Count() + 1
                : saved.Phase == ScenarioDispatchPhase.Completed ? ScenarioActions.Order.Count : 0;
            Result = saved.Phase switch { ScenarioDispatchPhase.Completed => 1, ScenarioDispatchPhase.PreviouslyConsumed => 0, _ => null };
            Pending = saved.Text;
            if (saved.Technology is { } technology)
            { grant = parent.Civilizations.RestoreGrant(technology); Pending = grant.Pending; }
            if (saved.Creation is { } retained)
            {
                creation = parent.Units.Restore(retained);
                Pending = creation.Pending is { } pending ? new LifecycleContact(pending) : null;
            }
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
        }
        public ScenarioDispatchState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Scenario dispatch has no supported checkpoint boundary"); }
            var saved = new ScenarioDispatchState(entry.Identity, call, Result switch
            {
                0 => ScenarioDispatchPhase.PreviouslyConsumed,
                1 => ScenarioDispatchPhase.Completed,
                _ => creation is not null ? ScenarioDispatchPhase.Creation : grant is not null ? ScenarioDispatchPhase.Technology
                    : started ? ScenarioDispatchPhase.Text : ScenarioDispatchPhase.Initial
            }, Pending as ScenarioText, new(failures.Select(error => error.Message)))
            { Technology = grant?.Capture(), Creation = creation?.Capture() };
            ValidateState(saved);
            return saved;
        }
        public LifecycleDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed scenario event cannot resume"); }
            if (Result is not null)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                { return Pending; }
                // Text consumes its acknowledgment here; a mechanic keeps the complete reply.
                if (Pending is null || creation is null && terrain is null && destruction is null && grant is null)
                { answer = null; }
                Pending = null;
                advancing = true;
                return Pending = Advance(answer);
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private LifecycleDecision? Advance(ResearchReply? answer)
        {
            if (!started)
            {
                started = true;
                if (entry.Values.Actions.JustOnce && entry.Values.Actions.Consumed)
                { Result = 0; return null; }
            }
            while (true)
            {
                if (creation is not null)
                {
                    var pending = creation.Resume(answer);
                    answer = null;
                    if (!creation.Completed)
                    { return pending is null ? null : new LifecycleContact(pending); }
                    failures.AddRange(creation.PresentationFailures);
                    creation.Dispose();
                    creation = null;
                }
                else if (terrain is not null)
                {
                    var pending = terrain.Resume(answer);
                    answer = null;
                    if (terrain.Result is null)
                    { return pending; }
                    failures.AddRange(terrain.PresentationFailures);
                    terrain.Dispose();
                    terrain = null;
                }
                else if (destruction is not null)
                {
                    var pending = destruction.Resume(answer);
                    answer = null;
                    if (destruction.Result is null)
                    { return pending; }
                    failures.AddRange(destruction.PresentationFailures);
                    destruction.Dispose();
                    destruction = null;
                }
                else if (grant is not null)
                {
                    var pending = grant.Resume(answer?.Selected);
                    answer = null;
                    if (grant.Result is null)
                    { return pending; }
                    failures.AddRange(grant.PresentationFailures);
                    grant.Dispose();
                    grant = null;
                }
                if (nextAction == ScenarioActions.Order.Count)
                {
                    if (entry.Values.Actions.JustOnce)
                    {
                        entry.Values.Actions.Consumed = true;
                        parent.World.NetworkDecisions?.ScenarioStateChanged();
                    }
                    Result = 1;
                    return null;
                }
                var action = ScenarioActions.Order[nextAction++];
                if (!ScenarioActions.Enabled(entry.Values.Actions, action))
                { continue; }
                switch (action)
                {
                    case ScenarioAction.PlayWaveFile:
                        _ = parent.Presentation.Wave(entry);
                        break;
                    case ScenarioAction.PlayCdTrack:
                        _ = parent.Presentation.Cd(entry);
                        break;
                    case ScenarioAction.CreateUnit:
                        creation = parent.Units.BeginCreate(entry, call + "/create");
                        break;
                    case ScenarioAction.MoveUnit:
                        _ = parent.Units.Move(entry);
                        break;
                    case ScenarioAction.ChangeTerrain:
                        terrain = parent.Terrain.Begin(entry, call + "/terrain");
                        break;
                    case ScenarioAction.MakeAggression:
                        _ = parent.Civilizations.MakeAggression(entry);
                        break;
                    case ScenarioAction.ChangeMoney:
                        _ = ScenarioActions.ChangeMoney(parent.World, entry);
                        break;
                    case ScenarioAction.DestroyCivilization:
                        destruction = parent.Destruction.Begin(entry, call + "/destroy");
                        break;
                    case ScenarioAction.GiveTechnology:
                        grant = parent.Civilizations.BeginGrant(entry, call + "/technology");
                        break;
                    case ScenarioAction.Text:
                        if (parent.Presentation.Text(entry) is { } text)
                        { return text; }
                        break;
                    case ScenarioAction.SuppressWonderMovies:
                        parent.Presentation.SuppressWonders();
                        break;
                    default:
                        throw new InvalidOperationException("Unknown scenario action");
                }
            }
        }
        private void DisposeChildren()
        { creation?.Dispose(); terrain?.Dispose(); destruction?.Dispose(); grant?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
