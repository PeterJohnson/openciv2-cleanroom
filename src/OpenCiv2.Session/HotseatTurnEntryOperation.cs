using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

/// <summary>N04 turn-entry locals at admission, a retained S02 decision, the final
/// no-humans notice or completion. World, RNGs and host command authority are separate.</summary>
public sealed record HotseatTurnEntryState(string Call, int Stage, string Failure,
    bool Quit, bool Completed, ScenarioTriggerOperationState? Trigger, InteractionSpec? NoHumans);

/// <summary>N04 §4 local round opening: actual global advancement, retirement,
/// roster-aware outcomes and four S02 passes before the civilization scan.
/// The parent owns initial roster publication, concealment, cleanup and upkeep.
/// Admission is hotseat; a genuine pending decision may transition to mode 0.</summary>
public sealed class HotseatTurnEntryOperation(GlobalTurn global, Func<ScenarioTriggers> events,
    HallOfFame hall, Func<int, ParticipantId> recipient, string call,
    Func<EmissaryIntelligence, InteractionSpec>? intelligence = null, GameReportServices? reports = null) : IContinuation
{
    private IContinuation? child;
    private ScenarioTriggers? triggers;
    private OperationStep? completed;
    private InteractionSpec? noHumans;
    private int stage;
    private bool faulted, disposed, advancing;
    private string failure = "";
    public bool Quit { get; private set; }

    public bool CanCapture => !faulted && !disposed && !advancing && !string.IsNullOrEmpty(call)
        && (completed is not null || stage == 0 && child is null
            || stage == 4 && child is null && noHumans is not null
            || child is ScenarioTriggerOperation { CanCapture: true });
    internal bool CanCaptureEvent => CanCapture && child is ScenarioTriggerOperation;

    public HotseatTurnEntryState Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!CanCapture)
        { throw new InvalidOperationException("Hotseat turn entry has no supported checkpoint boundary"); }
        return new(call, stage, failure, Quit, completed is not null,
            (child as ScenarioTriggerOperation)?.Capture(), stage == 4 ? noHumans : null);
    }

    private static (EventTrigger Kind, string Suffix) Pass(int stage) => stage switch
    {
        6 => (EventTrigger.Turn, "/events/turn"),
        7 => (EventTrigger.TurnInterval, "/events/interval"),
        8 => (EventTrigger.RandomTurn, "/events/random"),
        9 => (EventTrigger.ReceivedTechnology, "/events/technology"),
        _ => throw new ArgumentException("Invalid hotseat turn-entry event phase")
    };

    public static void ValidateState(HotseatTurnEntryState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (string.IsNullOrEmpty(saved.Call) || saved.Failure is null)
        { throw new ArgumentException("Incomplete hotseat turn-entry state"); }
        if (saved.Trigger is { } trigger)
        {
            ScenarioTriggerOperation.ValidateState(trigger);
            var pass = Pass(saved.Stage);
            if (saved.Completed || saved.Quit || saved.NoHumans is not null || trigger.CompletionPublished
                || trigger.Trigger.Dispatch is null || trigger.Trigger.Trigger != pass.Kind
                || trigger.Trigger.Call != saved.Call + pass.Suffix)
            { throw new ArgumentException("Hotseat turn-entry event state does not match its pass"); }
        }
        else if (saved.NoHumans is not null)
        {
            if (saved.Stage != 4 || saved.Completed || saved.Quit || saved.NoHumans != NoHumansNotice())
            { throw new ArgumentException("Invalid hotseat no-humans notice state"); }
        }
        else if (saved.Completed ? saved.Quit ? saved.Stage is not (3 or 5) : saved.Stage is not (6 or 10)
            : saved.Stage != 0 || saved.Quit || saved.Failure.Length != 0)
        { throw new ArgumentException("Invalid hotseat turn-entry checkpoint boundary"); }
    }

    public static HotseatTurnEntryOperation Restore(GlobalTurn global, Func<ScenarioTriggers> events,
        HallOfFame hall, Func<int, ParticipantId> recipient, HotseatTurnEntryState saved,
        Func<EmissaryIntelligence, InteractionSpec>? intelligence = null, GameReportServices? reports = null)
    {
        ValidateState(saved);
        var restored = new HotseatTurnEntryOperation(global, events, hall, recipient, saved.Call, intelligence, reports)
        { stage = saved.Stage, failure = saved.Failure, Quit = saved.Quit, noHumans = saved.NoHumans };
        if (saved.Trigger is { } trigger)
        {
            restored.triggers = events();
            ArgumentNullException.ThrowIfNull(restored.triggers);
            restored.child = ScenarioTriggerOperation.Restore(restored.triggers, trigger, recipient, intelligence);
        }
        if (saved.Completed)
        { restored.completed = restored.Completion(); }
        return restored;
    }

    private static InteractionSpec NoHumansNotice() => OutcomeText.Notice("All human civilizations have been eliminated.");
    private OperationStep Completion() => new(failure.Length == 0 ? CommandStatus.Completed : CommandStatus.Failed, Code: failure);

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted || advancing)
        { throw new InvalidOperationException("A failed hotseat turn entry cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            advancing = true;
            var world = context.World;
            if (stage == 0 ? world.Globals.Multiplayer != GameMode.Hotseat
                : world.Globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat))
            { throw new InvalidOperationException("Hotseat turn entry requires a local game"); }
            ArgumentException.ThrowIfNullOrEmpty(call);
            while (true)
            {
                if (child is not null)
                {
                    var result = child.Resume(context, input);
                    if (!result.Status.Terminal())
                    { return result; }
                    if (result.Status == CommandStatus.Failed && failure.Length == 0)
                    { failure = result.Code; }
                    bool quit = child is HotseatOutcomeOperation { Quit: true };
                    child.Dispose();
                    child = null;
                    input = new();
                    if (quit)
                    { Quit = true; return Finish(context); }
                }
                switch (stage++)
                {
                    case 0:
                        world.HumanWonders.Update(world);
                        if (world.Multiplayer.ResumeCiv == 0)
                        { child = new GlobalTurnOperation(global.Begin(-1, call), recipient, intelligence, reports?.Throne, reports?.HistorianText); }
                        break;
                    case 1:
                        child = new ScheduledRetirementOperation(reports?.Calendar);
                        break;
                    case 2:
                        if (world.PendingEndReason != EndReason.None)
                        { child = new HotseatOutcomeOperation(hall, reports); }
                        break;
                    case 3:
                        if (world.Globals.Multiplayer == GameMode.Hotseat && world.Globals.HumanPlayers.Count == 0)
                        {
                            noHumans = NoHumansNotice();
                            return new(CommandStatus.AwaitingInteraction, Interaction: noHumans);
                        }
                        stage = 5;
                        break;
                    case 4:
                        if (!OutcomeText.Acknowledged(input))
                        { stage = 4; return new(CommandStatus.AwaitingInteraction, Interaction: noHumans); }
                        // The selected exit survives roster changes while this notice was pending.
                        Quit = true;
                        return Finish(context);
                    case 5:
                        if (!world.Events.Loaded || world.Multiplayer.ResumeCiv != 0 && world.Multiplayer.ResumeEvent == 0)
                        { return Finish(context); }
                        triggers = events();
                        ArgumentNullException.ThrowIfNull(triggers);
                        child = new ScenarioTriggerOperation(triggers.BeginTurn(world.Globals.Turn, call + "/events/turn"), recipient, intelligence);
                        break;
                    case 6:
                        child = new ScenarioTriggerOperation(triggers!.BeginInterval(world.Globals.Turn, call + "/events/interval"), recipient, intelligence);
                        break;
                    case 7:
                        child = new ScenarioTriggerOperation(triggers!.BeginRandom(call + "/events/random"), recipient, intelligence);
                        break;
                    case 8:
                        child = new ScenarioTriggerOperation(triggers!.BeginTechnology(call + "/events/technology"), recipient, intelligence);
                        break;
                    default:
                        return Finish(context);
                }
                input = new();
            }
        }
        catch { faulted = true; child?.Dispose(); child = null; context.Publish(); throw; }
        finally { advancing = false; }
    }
    private OperationStep Finish(OperationContext context)
    {
        context.Publish();
        return completed = Completion();
    }
    public void Dispose() { disposed = true; child?.Dispose(); child = null; }
}
