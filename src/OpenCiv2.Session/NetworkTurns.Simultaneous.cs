using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    // N03 §§5–6. The loop is chosen once at entry. Production and movement use
    // the same eight counters but the host clears them at two separate barriers.
    private readonly bool simultaneous;
    private readonly int[] phaseDone = new int[8];
    private int completionIndex;

    // N03 §5 requires another normal poll after the idle wait returns.
    // Yield to the dispatcher instead of running packet handlers inside a command.
    private sealed class CompletionPoll(MessageInbox queue) : IContinuation
    {
        private readonly ulong before = queue.OrdinaryPolls;
        public OperationStep Resume(OperationContext context, OperationInput input) =>
            queue.OrdinaryPolls == before ? new(CommandStatus.Pending) { ReadyToContinue = true } : new();
        public void Dispose() { }
    }

    private bool AllHumansDone(out int index)
    {
        for (index = 1; index < 8; index++)
        {
            if (World.Globals.CivsAlive.Contains(index) &&
                World.Globals.HumanPlayers.Contains(index) && phaseDone[index] == 0)
            {
                return false;
            }
        }
        return true;
    }

    // §8 idle callbacks gate their own scan on the matching receipt count.
    // The subsequent §5 poll uses the parent's retained index, even on loss.
    private bool Complete() => lobby.Count < 2 || AllHumansDone(out completionIndex);

    // Provisional N01 §8 / N03 §8 interaction (M6 ledger 64). If the only
    // other connections are choosing or deferred until the next round,
    // nobody can send the receipt that would dismiss the idle window.
    private bool WaitForReceipt(uint kind) => inbox.Received(kind) == 0 && lobby.Count >= 2 &&
        lobby.Players.Any(p => p.Connection != 0 && p.Active == 1 && p.Civilization > 0 &&
            !pendingHumans.Contains(p.Civilization));

    private bool MayContinue => stage switch
    {
        Stage.Wait => Host ? Finished : granted && inbox.Received(22) != 0,
        Stage.ProductionBegin => inbox.Received(139) != 0,
        Stage.WaitProduction => !WaitForReceipt(140) && AllHumansDone(out _),
        Stage.WaitHuman => !WaitForReceipt(143) && (AllHumansDone(out _) || lobby.Count < 2),
        Stage.WaitAI => inbox.Received(141) != 0,
        Stage.WaitMovement => inbox.Received(142) != 0,
        _ => true
    };

    private void ReceivePhase(ushort sender, Message packet)
    {
        switch (packet.Header.Kind)
        {
            // 139, 141 and 142 are count-only signals. The waiting
            // client consumes them when it enters the corresponding phase.
            case 140 or 143 when Host:
                int civilization = Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0];
                if (!Owns(sender, civilization))
                {
                    return;
                }
                phaseDone[civilization] = unchecked(phaseDone[civilization] + 1);
                if (packet.Header.Kind == 143)
                {
                    Exhaust(civilization, false);
                }
                break;
        }
    }

    private bool Owns(ushort sender, int civilization) => civilization is >= 1 and <= 7 &&
        lobby.Players.Any(player => player.Active == 1 && player.Connection == sender &&
            player.Civilization == civilization);

    private void StartActor(int civilization)
    {
        actor = civilization;
        World.Globals.TurnCiv = (sbyte)actor;
        World.Multiplayer.NetworkTurnCiv = actor;
    }

    private bool NextAI()
    {
        while (next < 8)
        {
            int civilization = next++;
            if (World.Globals.CivsAlive.Contains(civilization) && !World.Globals.HumanPlayers.Contains(civilization))
            {
                StartActor(civilization);
                return true;
            }
        }
        return false;
    }

    private IContinuation? SimultaneousStep()
    {
        switch (stage)
        {
            case Stage.Round:
                ActivatePlayers(false);
                locks.Reset();
                stage = Stage.Global;
                return new UnitTurnResetOperation(reset.Begin(UnitTurnReset.ExhaustAll, Call + "/exhaust"),
                    recipient, presentation.Intelligence);
            case Stage.Global:
                Synchronize();
                return Barrier(Stage.BeginRound, drain: true);
            case Stage.BeginRound:
                World.HumanWonders.Update(World);
                next = 0;
                if (resume != 0)
                {
                    return CheckRetirement();
                }
                stage = Stage.AfterGlobal;
                return new GlobalTurnOperation(Global.Begin(runtime.Process.OrdinaryPreferences.AcceleratedStart, Call), recipient, presentation.Intelligence,
                    Reports.Throne, Reports.HistorianText);
            case Stage.AfterGlobal:
                Synchronize();
                return Barrier(Stage.Retirement);
            case Stage.Events:
                if (AdvanceEvents() is { } child)
                { return child; }
                if (World.Events.Loaded && (resume == 0 || World.Multiplayer.ResumeEvent != 0))
                {
                    Synchronize();
                    return Barrier(Stage.AIProduction, 5000);
                }
                stage = Stage.AIProduction;
                goto case Stage.AIProduction;
            case Stage.AIProduction:
                if (next == 0)
                { ActivatePlayers(true); }
                Synchronize();
                if (NextAI())
                {
                    return Civilization.Begin(actor, recipient, presentation.Intelligence, Call + "/ai-upkeep");
                }
                return Barrier(Stage.BeginProduction);
            case Stage.BeginProduction:
                inbox.ResetCounts();
                Array.Clear(phaseDone);
                inbox.ControlHeader(255, 139);
                goto case Stage.ProductionBegin;
            case Stage.ProductionBegin:
                if (!Host)
                {
                    inbox.ResetCount(22);
                    inbox.ResetCount(139);
                    PrepareLocalTimer();
                    return Barrier(Stage.LocalProduction, 0, drain: true);
                }
                goto case Stage.LocalProduction;
            case Stage.LocalProduction:
                StartActor(Local);
                if (!Host && World.Multiplayer.Saved.AutoplayActive)
                {
                    BeginAutoplay();
                    if (resume != 0 && World.Multiplayer.ResumeEvent == 0)
                    { goto case Stage.ReportProduction; }
                }
                if (!Host && resume != 0 && World.Multiplayer.ResumeEvent == 0)
                { return Barrier(Stage.ClientNotices); }
                stage = Stage.LocalUpkeep;
                if (resume == 0 && (Host || !autoplayRunning))
                { return new ThroneProgressOperation(recipient, Reports.Throne); }
                goto case Stage.LocalUpkeep;
            case Stage.LocalUpkeep:
                stage = Stage.ProductionEnd;
                return Civilization.Begin(Local, recipient, presentation.Intelligence, Call + "/upkeep");
            case Stage.ProductionEnd:
                if (autoplayRunning)
                { goto case Stage.ReportProduction; }
                Synchronize();
                if (Host)
                {
                    phaseDone[Local]++;
                    stage = Stage.WaitProduction;
                    return null;
                }
                return Barrier(Stage.ClientNotices);
            case Stage.ClientNotices:
                stage = Stage.ReportProduction;
                return StartNotices();
            case Stage.ReportProduction:
                inbox.SendControl(0, Messages.EncodeArguments(140, [Local, 0, 0, 0, 0, 0], [], 0));
                stage = Stage.WaitAI;
                return null;
            case Stage.WaitProduction:
                stage = Stage.CheckProduction;
                return new CompletionPoll(inbox);
            case Stage.CheckProduction:
                if (!Complete())
                { return new CompletionPoll(inbox); }
                inbox.ResetCount(140);
                Synchronize();
                return Barrier(Stage.BeginAI);
            case Stage.BeginAI:
                inbox.ControlHeader(255, 141);
                next = 0;
                stage = Stage.AIMovement;
                if (resume != 0)
                {
                    goto case Stage.AIMovement;
                }
                return new UnitTurnResetOperation(reset.Begin(UnitTurnReset.All, Call + "/reset"),
                    recipient, presentation.Intelligence);
            case Stage.AIMovement:
                if (NextAI())
                {
                    return new AiUnitPassOperation(Units.Ai.Begin(starts, inputs, Call + "/ai"),
                        recipient, presentation.Visit, presentation.Intelligence, presentation.Capture, presentation.Hut);
                }
                Array.Clear(phaseDone);
                Array.Clear(newPlayer);
                completionIndex = 8;
                Synchronize();
                inbox.ControlHeader(255, 142);
                return Barrier(Stage.BeginHuman);
            case Stage.BeginHuman:
                stage = Stage.PublishLocal;
                if (Introduction() is { } intro)
                { return intro; }
                goto case Stage.PublishLocal;
            case Stage.PublishLocal:
                PrepareLocalTimer();
                StartActor(Local);
                stage = Stage.Notice;
                if (TurnPrompt() is { } prompt)
                { return prompt; }
                goto case Stage.Notice;
            case Stage.Notice:
                if (World.Multiplayer.Saved.AutoplayActive)
                {
                    BeginAutoplay();
                    return AutoplayMovement();
                }
                stage = Stage.Human;
                return StartNotices();
            case Stage.WaitAI:
                inbox.ResetCount(141);
                // N03 §6 restores humans only after a successful AI pass.
                if (autoplayRunning)
                { return AutoplayMovement(); }
                stage = Stage.WaitMovement;
                return null;
            case Stage.WaitMovement:
                inbox.ResetCount(142);
                StartActor(Local);
                stage = Stage.ClientPrompt;
                if (Introduction() is { } clientIntro)
                { return clientIntro; }
                goto case Stage.ClientPrompt;
            case Stage.ClientPrompt:
                stage = Stage.Human;
                return TurnPrompt() ?? Step();
            case Stage.Finish:
                Synchronize();
                World.Globals.TransientFlags.EndOfTurn = false;
                if (Host)
                {
                    ClearResume();
                    phaseDone[Local]++;
                }
                else
                {
                    SendCompletion();
                }
                return Barrier(Stage.SentMovement);
            case Stage.SentMovement:
                if (Host)
                { stage = Stage.WaitHuman; }
                else
                {
                    ClearResume();
                    rounds++;
                    Exhaust(Local, false);
                    stage = Stage.ProductionBegin;
                }
                return null;
            case Stage.WaitHuman:
                stage = Stage.CheckHuman;
                return new CompletionPoll(inbox);
            case Stage.CheckHuman:
                if (!Complete())
                { return new CompletionPoll(inbox); }
                inbox.ResetCount(143);
                CheckPlayers();
                Exhaust(completionIndex, true);
                if (ResynchronizationPending)
                {
                    ResynchronizationPending = false;
                    if (lobby.Count > 1 && SendWorld())
                    { return Barrier(Stage.FinishRound); }
                    ResynchronizationFailure = "Could not send the world at the end of the turn.";
                }
                goto case Stage.FinishRound;
            case Stage.FinishRound:
                if (World.PendingEndReason != EndReason.None)
                { return PublishOutcome(); }
                rounds++;
                stage = Stage.Round;
                if (scheduled)
                {
                    Depart();
                }
                return null;
            default:
                throw new InvalidOperationException("Unknown simultaneous phase");
        }
    }

    private IContinuation StartNotices() => new HumanTurnNoticesOperation(notices.Begin(Local, Call + "/notices"),
        recipient, c => Gameplay.BeginCouncil(c, recipient(c)));
}
