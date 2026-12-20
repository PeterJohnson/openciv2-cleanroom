using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Units;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    // N03 §§5–6. The loop is chosen once at entry. Production and movement use
    // the same eight counters but the host clears them at two separate barriers.
    private readonly bool simultaneous;
    private readonly int[] phaseDone = new int[8];
    private bool production, aiMovement, humanMovement;
    private int completionIndex;

    private bool Complete(out int index)
    {
        index = completionIndex;
        if (lobby.Count < 2)
        {
            return true;
        }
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

    private bool MayContinue => stage switch
    {
        Stage.Wait => Host ? finished : granted,
        Stage.ProductionBegin => production,
        Stage.WaitProduction or Stage.WaitHuman => Complete(out _),
        Stage.WaitAI => aiMovement,
        Stage.WaitMovement => humanMovement,
        _ => true
    };

    private void ReceivePhase(ushort sender, Message packet)
    {
        switch (packet.Header.Kind)
        {
            case 139 when !Host && sender == 0:
                production = true;
                break;
            case 141 when !Host && sender == 0:
                aiMovement = true;
                break;
            case 142 when !Host && sender == 0:
                humanMovement = true;
                break;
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
                locks.Reset();
                stage = Stage.Global;
                return new UnitTurnResetOperation(reset.Begin(UnitTurnReset.ExhaustAll, Call + "/exhaust"),
                    recipient, presentation.Intelligence);
            case Stage.Global:
                Synchronize();
                World.HumanWonders.Update(World);
                next = 0;
                stage = Stage.Events;
                if (resume != 0)
                {
                    goto case Stage.Events;
                }
                return new GlobalTurnOperation(Global.Begin(0, Call), recipient, presentation.Intelligence,
                    Reports.Throne, Reports.HistorianText);
            case Stage.Events:
                if (AdvanceEvents() is { } child)
                { return child; }
                stage = Stage.AIProduction;
                goto case Stage.AIProduction;
            case Stage.AIProduction:
                Synchronize();
                if (NextAI())
                {
                    return Civilization.Begin(actor, recipient, presentation.Intelligence, Call + "/ai-upkeep");
                }
                inbox.ResetCounts();
                Array.Clear(phaseDone);
                inbox.Header(255, 139);
                goto case Stage.ProductionBegin;
            case Stage.ProductionBegin:
                production = false;
                StartActor(Local);
                stage = Stage.ProductionEnd;
                return Civilization.Begin(Local, recipient, presentation.Intelligence, Call + "/upkeep");
            case Stage.ProductionEnd:
                Synchronize();
                if (Host)
                {
                    phaseDone[Local]++;
                    stage = Stage.WaitProduction;
                    return null;
                }
                stage = Stage.ReportProduction;
                return StartNotices();
            case Stage.ReportProduction:
                inbox.Send(0, Messages.EncodeArguments(140, [Local, 0, 0, 0, 0, 0], [], 0));
                stage = Stage.WaitAI;
                return null;
            case Stage.WaitProduction:
                Synchronize();
                inbox.Header(255, 141);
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
                completionIndex = 8;
                Synchronize();
                inbox.Header(255, 142);
                StartActor(Local);
                stage = Stage.Notice;
                if (TurnPrompt() is { } prompt)
                { return prompt; }
                goto case Stage.Notice;
            case Stage.Notice:
                stage = Stage.Human;
                return StartNotices();
            case Stage.WaitAI:
                aiMovement = false;
                stage = Stage.WaitMovement;
                return null;
            case Stage.WaitMovement:
                humanMovement = false;
                StartActor(Local);
                stage = Stage.Human;
                return TurnPrompt() ?? Step();
            case Stage.Finish:
                ClearResume();
                Synchronize();
                World.Globals.TransientFlags.EndOfTurn = false;
                if (Host)
                {
                    phaseDone[Local]++;
                    stage = Stage.WaitHuman;
                }
                else
                {
                    inbox.Send(0, Messages.EncodeArguments(143, [Local, 0, 0, 0, 0, 0], [], 0));
                    rounds++;
                    Exhaust(Local, false);
                    stage = Stage.ProductionBegin;
                }
                return null;
            case Stage.WaitHuman:
                Complete(out completionIndex);
                Exhaust(completionIndex, true);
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
