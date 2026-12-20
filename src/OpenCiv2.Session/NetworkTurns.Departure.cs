using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private bool reportsClosed;
    public bool GameClosed => Stopped && (World.Multiplayer.PlayerHasQuit || reportsClosed);

    private void RegisterDeparture(string name, bool retire) => runtime.RegisterCommand(new(
        new(1, name, retire ? "Retire after reviewing the game reports." : "Leave this network game after confirmation.",
            AccessClass.Player, new([]), new([])),
        (actor, _, _) => new(PlayerAdmission(actor)), _ => new Scoped(this,
            context => PlayerAdmission(context.Actor), _ => new Departure(this, retire), false)));

    private void ReceiveDeparture(ArgumentMessage message)
    {
        if (!ReadText(message, 4, false, out var names, out _))
        { return; }
        string text = message.Arguments[0] == 0
            ? $"{names[1]} {names[2]} has left the game. The {names[3]} have retired."
            : $"{names[1]} {names[2]} has left the game. The computer will play the {names[3]}.";
        QueuePopup(() => new EventText(new(Local, new([text])), recipient));
    }

    // V08 §7. Capture names before V01 can remove the civilization. A guest
    // waits for host removal and the normal N03 completion before QuitRequest.
    private IEnumerable<IContinuation> Leave(bool retire)
    {
        if (retire)
        { yield return new EndGameReports(networkHall, Reports); }
        timer.Stop(false);
        Parley.Close();
        Chat.Close();
        var rules = runtime.Process.Rules;
        SendText(255, World.Multiplayer.Saved.KillOnRetirement ? 0 : 1, 0, 0,
            [CivilizationText.Adjective(World, rules, Local), CivilizationText.Title(World, rules, Local),
             CivilizationText.Leader(World, rules, Local), CivilizationText.Plural(World, rules, Local)]);
        Current().Effect("game.cursor.reset", new([]));
        if (World.Globals.HumanPlayers.With(Local, false).Count == 0)
        { lobby.RequestNation(Local, 0, unlock: true); }
        else
        {
            yield return new CivilizationRemovalOperation(Gameplay.Lifecycle.Civilizations.Begin(Local, 0, 0,
                Call + "/departure"), recipient, presentation.Intelligence);
        }
        World.PlayerPhaseActive = false;
        World.Multiplayer.PlayerHasQuit = true;
        if (Host)
        {
            ClearResume();
            Depart();
            yield break;
        }
        Synchronize();
        inbox.Send(0, Messages.EncodeArguments(simultaneous ? 143u : 162u, [Local, 0, 0, 0, 0, 0], [], 0));
        yield return new PhaseBarrier(inbox, milliseconds, 60000, false);
        ClearResume();
        inbox.Send(0, Messages.EncodeArguments(45, [Local, 0, 0, 0, 0, 0], [], 0));
        yield return new PhaseBarrier(inbox, milliseconds, 60000, false);
        RequestStop();
    }

    private sealed class Departure(NetworkTurns owner, bool retire) : IContinuation
    {
        private IEnumerator<IContinuation>? steps;
        private IContinuation? child;
        private string failure = "";

        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (steps == null)
            {
                if (owner.Transferring || input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout ||
                    input.Kind == OperationInputKind.Choice && input.Choice == 0)
                { return new(CommandStatus.Cancelled, Code: "cancelled"); }
                if (input.Kind != OperationInputKind.Choice || input.Choice != 1)
                {
                    return new(CommandStatus.AwaitingInteraction, Interaction: DepartureDisplay.Confirm(retire,
                        context.World.Globals.HumanPlayers.Count, network: true));
                }
                steps = owner.Leave(retire).GetEnumerator();
                input = new();
            }
            while (child != null || steps.MoveNext())
            {
                child ??= steps.Current;
                var result = child.Resume(context, input);
                if (!result.Status.Terminal())
                { return result; }
                if (result.Status == CommandStatus.Failed && failure.Length == 0)
                { failure = result.Code; }
                child.Dispose();
                child = null;
                input = new();
            }
            return new(failure.Length == 0 ? CommandStatus.Completed : CommandStatus.Failed, Code: failure);
        }

        public void Dispose()
        {
            child?.Dispose();
            steps?.Dispose();
        }
    }
}
