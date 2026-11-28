using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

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
    private bool faulted, disposed;
    private string failure = "";
    public bool Quit { get; private set; }

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        { throw new InvalidOperationException("A failed hotseat turn entry cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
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
                        { child = new GlobalTurnOperation(global.Begin(-1, call), recipient, intelligence); }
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
                            noHumans = OutcomeText.Notice("All human civilizations have been eliminated.");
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
    }
    private OperationStep Finish(OperationContext context)
    {
        context.Publish();
        return completed = new(failure.Length == 0 ? CommandStatus.Completed : CommandStatus.Failed, Code: failure);
    }
    public void Dispose() { disposed = true; child?.Dispose(); child = null; }
}
