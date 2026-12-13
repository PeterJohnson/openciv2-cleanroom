using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

/// <summary>F04 turn entry at admission, an ordinary S02 text/technology/creation decision or completion.
/// The matching world/RNG and owning command state must be restored separately.</summary>
public sealed record SinglePlayerTurnEntryState(short AccelerationSelection, string Call, int Stage,
    string Failure, bool Quit, bool Completed, ScenarioTriggerOperationState? Trigger)
{
    public GlobalTurnOperationState? Global { get; init; }
}

/// <summary>F04 §3 entry to one local civilization round. Actual global/outcome/event children
/// finish in order; the caller then owns civilization upkeep/movement and resume-field clearing.</summary>
public sealed class SinglePlayerTurnEntryOperation(GlobalTurn global, Func<ScenarioTriggers> events,
    HallOfFame hall, Func<int, ParticipantId> recipient, short accelerationSelection, string call,
    Func<EmissaryIntelligence, InteractionSpec>? intelligence = null, GameReportServices? reports = null) : IContinuation
{
    private IContinuation? child;
    private ScenarioTriggers? triggers;
    private OperationStep? completed;
    private int stage;
    private string failure = "";
    private bool faulted, disposed, advancing;
    public bool Quit { get; private set; }
    public bool CanCapture => !faulted && !disposed && !advancing && !string.IsNullOrEmpty(call)
        && (completed is not null || stage == 0 && child is null || child is ScenarioTriggerOperation { CanCapture: true } or GlobalTurnOperation { CanCapture: true });
    public SinglePlayerTurnEntryState Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!CanCapture)
        { throw new InvalidOperationException("Turn entry has no supported checkpoint boundary"); }
        return new(accelerationSelection, call, stage, failure, Quit, completed is not null,
            (child as ScenarioTriggerOperation)?.Capture())
        { Global = (child as GlobalTurnOperation)?.Capture() };
    }
    private static (EventTrigger Kind, string Suffix) Pass(int stage) => stage switch
    {
        3 => (EventTrigger.Turn, "/events/turn"),
        4 => (EventTrigger.TurnInterval, "/events/interval"),
        5 => (EventTrigger.RandomTurn, "/events/random"),
        6 => (EventTrigger.ReceivedTechnology, "/events/technology"),
        _ => throw new ArgumentException("Invalid turn-entry event phase")
    };
    public static void ValidateState(SinglePlayerTurnEntryState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (string.IsNullOrEmpty(saved.Call) || saved.Failure is null)
        { throw new ArgumentException("Incomplete turn-entry state"); }
        if (saved.Global is { } global)
        {
            GlobalTurnOperation.ValidateState(global);
            if (saved.Trigger is not null || saved.Stage != 1 || saved.Completed || saved.Quit || saved.Failure.Length != 0
                || global.Global.Call != saved.Call || global.Global.AccelerationSelection != saved.AccelerationSelection)
            { throw new ArgumentException("Invalid global turn-entry checkpoint"); }
        }
        else if (saved.Trigger is { } trigger)
        {
            ScenarioTriggerOperation.ValidateState(trigger);
            var pass = Pass(saved.Stage);
            if (saved.Completed || saved.Quit || trigger.CompletionPublished || trigger.Trigger.Dispatch is null
                || trigger.Trigger.Trigger != pass.Kind || trigger.Trigger.Call != saved.Call + pass.Suffix)
            { throw new ArgumentException("Turn-entry event state does not match its pass"); }
        }
        else if (saved.Completed ? saved.Stage != (saved.Quit ? 2 : 7)
            : saved.Stage != 0 || saved.Quit || saved.Failure.Length != 0)
        { throw new ArgumentException("Invalid turn-entry checkpoint boundary"); }
    }
    public static SinglePlayerTurnEntryOperation Restore(GlobalTurn global, Func<ScenarioTriggers> events,
        HallOfFame hall, Func<int, ParticipantId> recipient, SinglePlayerTurnEntryState saved,
        Func<EmissaryIntelligence, InteractionSpec>? intelligence = null, GameReportServices? reports = null)
    {
        ValidateState(saved);
        var restored = new SinglePlayerTurnEntryOperation(global, events, hall, recipient,
            saved.AccelerationSelection, saved.Call, intelligence, reports)
        { stage = saved.Stage, failure = saved.Failure, Quit = saved.Quit };
        if (saved.Trigger is { } trigger)
        {
            restored.triggers = events();
            ArgumentNullException.ThrowIfNull(restored.triggers);
            restored.child = ScenarioTriggerOperation.Restore(restored.triggers, trigger, recipient, intelligence);
        }
        if (saved.Global is { } retained)
        { restored.child = GlobalTurnOperation.Restore(global, recipient, retained, intelligence, reports?.Throne); }
        if (saved.Completed)
        { restored.completed = restored.Completion(); }
        return restored;
    }
    private OperationStep Completion() => new(failure.Length == 0 ? CommandStatus.Completed : CommandStatus.Failed, Code: failure);
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        { throw new InvalidOperationException("A failed turn entry cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            advancing = true;
            if (context.World.Globals.Multiplayer != GameMode.SinglePlayer)
            { throw new InvalidOperationException("This turn-entry workflow requires single-player mode"); }
            ArgumentException.ThrowIfNullOrEmpty(call);
            while (true)
            {
                if (child is null)
                {
                    var world = context.World;
                    switch (stage++)
                    {
                        case 0:
                            world.HumanWonders.Update(world);
                            if (world.Multiplayer.ResumeCiv == 0)
                            { child = new GlobalTurnOperation(global.Begin(accelerationSelection, call), recipient, intelligence, reports?.Throne, reports?.HistorianText); }
                            break;
                        case 1:
                            child = new TurnOpeningOperation(hall, reports);
                            break;
                        case 2:
                            if (!world.Events.Loaded || world.Multiplayer.ResumeCiv != 0 && world.Multiplayer.ResumeEvent == 0)
                            { stage = 6; break; }
                            triggers = events();
                            ArgumentNullException.ThrowIfNull(triggers);
                            child = new ScenarioTriggerOperation(triggers.BeginTurn(world.Globals.Turn, call + "/events/turn"), recipient, intelligence);
                            break;
                        case 3:
                            child = new ScenarioTriggerOperation(triggers!.BeginInterval(world.Globals.Turn, call + "/events/interval"), recipient, intelligence);
                            break;
                        case 4:
                            child = new ScenarioTriggerOperation(triggers!.BeginRandom(call + "/events/random"), recipient, intelligence);
                            break;
                        case 5:
                            child = new ScenarioTriggerOperation(triggers!.BeginTechnology(call + "/events/technology"), recipient, intelligence);
                            break;
                        default:
                            return Finish(context);
                    }
                    input = new();
                    if (child is null)
                    { continue; }
                }
                var result = child.Resume(context, input);
                if (!result.Status.Terminal())
                { return result; }
                if (result.Status == CommandStatus.Failed && failure.Length == 0)
                { failure = result.Code; }
                if (child is TurnOpeningOperation opening)
                { Quit = opening.Quit; }
                child.Dispose();
                child = null;
                if (Quit)
                { return Finish(context); }
            }
        }
        catch { faulted = true; Release(); context.Publish(); throw; }
        finally { advancing = false; }
    }
    private OperationStep Finish(OperationContext context)
    {
        context.Publish();
        return completed = Completion();
    }
    private void Release() { child?.Dispose(); child = null; }
    public void Dispose() { disposed = true; Release(); }
}
