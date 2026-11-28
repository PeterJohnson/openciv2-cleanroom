using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>N04 §7 / V08 §7 local departure, retaining actual reports and V01 removal.
/// A remaining participant keeps the round alive. Network departure belongs to N01/N03.</summary>
public sealed class HotseatDepartureOperation(bool retire, HallOfFame hall, CivilizationRemoval removal,
    Func<int, ParticipantId> recipient, string call, GameReportServices? services = null,
    Func<EmissaryIntelligence, InteractionSpec>? intelligence = null) : IContinuation
{
    private enum Stage { Confirm, Reports, Departure, Removal, Tail, Done }
    private Stage stage;
    private bool asked;
    private CivilizationSet savedHumans;
    private IContinuation? child;
    private OperationStep? completed;
    private string failure = "";

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (completed is not null)
        { return completed; }
        var world = context.World;
        while (true)
        {
            if (world.Globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat))
            { return Finish(CommandStatus.Failed, "local_departure_required"); }
            switch (stage)
            {
                case Stage.Confirm:
                    if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout || asked && input.Choice == 0)
                    { return Finish(CommandStatus.Cancelled, "cancelled"); }
                    if (!asked || input.Kind != OperationInputKind.Choice || input.Choice is null)
                    {
                        asked = true;
                        return new(CommandStatus.AwaitingInteraction,
                            Interaction: new(retire ? "Retire from this game?" : "Quit this game?", null, null, new([0, 1]))
                            { Options = new([new(0, "Keep playing"), new(1, retire ? "Retire" : "Quit game")]) });
                    }
                    if (retire)
                    { child = new EndGameReports(hall, services); }
                    stage = Stage.Reports;
                    input = new();
                    break;
                case Stage.Reports:
                case Stage.Removal:
                    if (child is not null)
                    {
                        var result = child.Resume(context, input);
                        if (!result.Status.Terminal())
                        { return result; }
                        if (result.Status == CommandStatus.Failed && failure.Length == 0)
                        { failure = result.Code; }
                        child.Dispose();
                        child = null;
                    }
                    stage = stage == Stage.Reports ? Stage.Departure : Stage.Tail;
                    input = new();
                    break;
                case Stage.Departure:
                    // Read mode and membership after the actual retained reports.
                    if (world.Globals.Multiplayer == GameMode.SinglePlayer)
                    {
                        StopAudio(context);
                        DisableDisplay(context);
                        return Finish();
                    }
                    savedHumans = world.Globals.HumanPlayers;
                    world.Globals.HumanPlayers = world.Multiplayer.HotseatParticipants;
                    context.Effect("game.cursor.reset", new([]));
                    int local = world.Multiplayer.LocalHuman;
                    if (world.Globals.HumanPlayers.With(local, false).Count == 0)
                    {
                        world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(local, false);
                        DisableDisplay(context);
                        StopAudio(context);
                        stage = Stage.Tail;
                    }
                    else
                    {
                        child = new CivilizationRemovalOperation(removal.Begin(local, 0, 0, call), recipient, intelligence);
                        stage = Stage.Removal;
                    }
                    break;
                case Stage.Tail:
                    world.PlayerPhaseActive = false;
                    world.Multiplayer.PlayerHasQuit = true;
                    if (world.Globals.Multiplayer == GameMode.Hotseat)
                    {
                        world.Multiplayer.HotseatParticipants = world.Globals.HumanPlayers;
                        world.Globals.HumanPlayers = savedHumans;
                    }
                    context.Effect("hotseat.player.departed", new([]));
                    return Finish();
                default:
                    throw new InvalidOperationException("Departure already finished");
            }
        }
    }

    private void DisableDisplay(OperationContext context)
    {
        // The local display-close child stops this owner's loop. The shared tail
        // deliberately does not: another participant can continue after removal.
        context.World.PlayerPhaseActive = context.World.TurnLoopActive = false;
        context.Effect("game.closed", new([new("retired", new CommandValue.Boolean(retire))]));
    }
    private static void StopAudio(OperationContext context) => context.Effect("game.audio.stopped", new([]));
    private OperationStep Finish(CommandStatus? status = null, string? code = null)
    {
        stage = Stage.Done;
        return completed = new(status ?? (failure.Length == 0 ? CommandStatus.Completed : CommandStatus.Failed), Code: code ?? failure);
    }
    public void Dispose() { child?.Dispose(); child = null; }
}
