using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

/// <summary>N03 §§2–4. Each machine owns one player capability. Only the host advances global time.</summary>
public sealed partial class NetworkTurns : LocalGameplaySession, INetworkMovement
{
    private enum Stage
    {
        Round, Events, Scan, Announce, Wait, Notice, Upkeep, RunUpkeep, Movement, Human, AutoplayEnd, Finish,
        BeginRound, AfterGlobal, Retirement, CheckOutcome, EndSent, Reports, Close, PublishActor, SentTurn, Global, AIProduction, BeginProduction,
        LocalProduction, LocalUpkeep, ClientNotices, BeginAI, BeginHuman, SentMovement,
        ProductionBegin, ProductionEnd, ReportProduction, WaitProduction, CheckProduction,
        AIMovement, WaitAI, WaitMovement, WaitHuman, CheckHuman, FinishRound,
        PublishLocal, ClientIntroduction, ClientPrompt
    }
    private Stage stage;
    private readonly MessageInbox inbox;
    private readonly NetworkLobby lobby;
    private readonly NetworkWorldImage image;
    private readonly byte[] events = new byte[50000];
    private readonly Func<int, ParticipantId> recipient;
    private readonly UnitTurnReset reset;
    private readonly StartingPositions starts;
    private readonly MovementDispatchInputs inputs;
    private readonly HumanTurnNotices notices;
    private HumanMovementPhaseHost? human;
    private int actor, next;
    private bool stopped, granted;
    private readonly int[] turnEnded = new int[8];
    private bool Finished => turnEnded[actor] != 0;
    private void EndRemoteTurn(int civilization) => turnEnded[civilization] = unchecked(turnEnded[civilization] + 1);
    private long rounds;
    private int resume;
    private bool takeover;
    public NetworkParley Parley { get; }
    public NetworkChat Chat { get; }
    private GameState World => runtime.World;
    private bool Host => World.Multiplayer.NetworkHost;
    private int Local => World.Multiplayer.LocalHuman;
    public string? WaitingFor => Joining ? "world transfer" : simultaneous ? stage switch
    {
        // N03 §6. The same 139 releases the initial production wait and
        // the human-movement wait after sending our completion.
        Stage.ProductionBegin when !Host && rounds != 0 => "other players",
        Stage.ProductionBegin or Stage.WaitProduction or Stage.CheckProduction or Stage.WaitAI => "production",
        Stage.WaitMovement => "AI movement",
        Stage.WaitHuman or Stage.CheckHuman => "other players",
        _ => null
    } : stage == Stage.Wait && !Stopped && !(Host ? Finished : granted)
        ? lobby.Players.FirstOrDefault(p => p.Active == 1 && p.Civilization == World.Multiplayer.NetworkTurnCiv)?.Name ?? "another player"
        : null;
    public override bool Stopped => stopped || failed;
    public override long CompletedRounds => rounds;
    protected override bool HasInputBoundary => !Finishing && !PendingDecision && !ExecutingCallback && !Parley.Active && !Joining && !Transferring && !ChoosingTimer && !Voting && human?.NeedsInput == true;
    internal override bool CanAdvance(CommandActor command) => base.CanAdvance(command) &&
        !ChoosingTimer && !Voting && !Joining && !Transferring && (callbackPrompt != null || !ExecutingCallback && !Parley.Active && (PendingDecision || EndSequence || MayContinue));
    private string Call => $"network/{World.Globals.Turn}/{actor}";

    public NetworkTurns(SessionRuntime runtime, GameplayRandom random, PresentationRandom cosmetic,
        SinglePlayerGameplayContent content, MovementDispatchInputs inputs, IBarbarianRansomText ransom,
        Func<Func<OperationContext>, SinglePlayerSessionPresentation> present, Func<int, ParticipantId> recipient,
        HallOfFame hall, MessageInbox inbox, NetworkLobby lobby, NetworkWorldImage image, Func<uint>? milliseconds = null)
        : base(RequireMode(runtime, GameMode.Tcp), random,
            content with { MapCompatibility = NetworkWorldImage.TileBytes(runtime, content.MapCompatibility) },
            inputs, ransom, present, recipient,
            new BufferedPreferenceWriter(), new(), hall, "network")
    {
        simultaneous = World.Multiplayer.Saved.Simultaneous;
        resume = World.Multiplayer.ResumeCiv;
        this.inbox = inbox;
        networkHall = hall;
        this.milliseconds = milliseconds ?? (() => unchecked((uint)Environment.TickCount));
        heartbeat = new(inbox, this.milliseconds);
        timer = CreateTimer();
        this.lobby = lobby;
        transfers = new(World, runtime.Process.Rules.Definitions, Gameplay.Stacks, Gameplay.Combat.Cession, Gameplay.Lifecycle.Revelation);
        Parley = new(runtime, lobby, inbox, () => GameTicks, ExecuteOffer, transfers, Gameplay.Stacks, Gameplay.Research.Reports, Synchronize);
        Chat = new(runtime, lobby, inbox, Parley);
        Drag = new(this);
        this.image = image;
        this.recipient = recipient;
        this.inputs = inputs;
        starts = content.Starts;
        notices = new(World, random, presentation.Rounds.CenterNotice);
        var life = Gameplay.Lifecycle;
        reset = new(World, runtime.Process.Rules.Definitions, life.Elimination, life.Incidents);
        Register(Advance, false);
        Register(EndTurn, true);
        RegisterDeparture(Quit, false);
        RegisterDeparture(Retire, true);
        runtime.BeginClientSession(random, cosmetic);
        runtime.AttachLocalGameplay(this);
        World.TurnLoopActive = true;
        World.MovementMode = MovementMode.MoveUnits;
        World.PlayerPhaseActive = false;
        World.NetworkMovement = this;
        World.NetworkDecisions = this;
        World.FlushTileBatch = FlushTiles;
        World.Globals.PlayerCiv = (sbyte)Local;
        World.Globals.TurnCiv = (sbyte)Local;
        World.Multiplayer.PlayerCount = lobby.Count;
        image.Data[23].Backing.AsSpan(0, events.Length).CopyTo(events);
        eventBindings.Remember(World.Events);
        image.Capture(runtime, events);
        Sections.AllocateMirror(image.Mirror, image.Data, Host);
        if (Host)
        {
            UnitTurnReset.RebuildPresence(World);
            SelectHostResume();
        }
        else
        {
            World.RemoteEntities = this;
            if (resume != Local || simultaneous)
            {
                Exhaust(Local, false);
            }
            stage = simultaneous ? Stage.ProductionBegin : Stage.Wait;
        }
        lobby.Registered = SendRunningProfile;
        lobby.RunningGame = DescribeGame;
        lobby.PlayingLoss = RecordLoss;
        inbox.Dispatch += Receive;
        inbox.DrawNext += DrawNext;
        inbox.Relayed += Parley.Observe;
        BeginHumanContact(effect =>
        {
            if (effect is { Route: TileSyncRoute.ClientBatch, Change: TileChange.Revelation tile })
            { Append([2, tile.Position.X, tile.Position.Y, StateConversion.EncodeCivilizations(tile.Civilizations), 1]); }
        });
        runtime.Publish();
    }

    public EncyclopediaContext? PrepareEncyclopedia() =>
        !Stopped && !Transferring && !Joining && Player is { } player && !runtime.ContentEditing
            ? EncyclopediaPreparation.Capture(runtime, player, null) : null;

    public void Synchronize() => Synchronize(false);
    private void Synchronize(bool priority)
    {
        image.Capture(runtime, events);
        // The zero human set is local to the autoplay helper. Do not transfer
        // the other seats to the host AI while this peer is still in production.
        if (autoplayRunning)
        { image.Data[1].Backing[35] = StateConversion.EncodeCivilizations(savedHumans); }
        image.SendTurnChanges(lobby.Count, priority, packet => inbox.Send(255, packet));
        PublishReactiveEvents();
    }

    void INetworkDecisions.Warming(WarmingNotice notice) =>
        SendText(255, notice == WarmingNotice.FearWarming ? 4 : 3, 0, 0, []);

    private void Receive(ushort sender, Message packet)
    {
        switch (packet.Header.Kind)
        {
            case >= 23 and <= 30 or >= 33 and <= 36 or 51 when !Host && sender == 0:
                image.ReceiveRules(runtime, packet);
                break;
            case 7 or 37 when sender != 0:
                ReceiveGuestEvents(sender, packet);
                break;
            case 37 when !Host && sender == 0:
                NetworkEvents.Receive(World.Events, incomingEvents ?? events, packet, standalonePool ? eventBindings : null);
                if (!standalonePool)
                { eventBindings.Remember(World.Events); }
                incomingEvents = null;
                standalonePool = false;
                break;
            case 46 when Host:
                QueueJoin(sender, NetworkPlayerInfo.Decode(packet));
                break;
            case 101 when !Host && sender == 0:
                Hold();
                break;
            case 102 when !Host && sender == 0:
                Continue();
                break;
            case 4 when !Host && sender == 0:
                World.Multiplayer.PlayerCount = lobby.Count;
                break;
            case 69 or 75 when Host:
                var placement = Messages.DecodeArguments(Messages.Encode(packet));
                if (AuthorizedSender(sender) || ExpulsionRequest(sender, placement))
                { DispatchOperations(ExecuteEntity(sender, placement)); }
                break;
            case 52 or 95 or 96 or 55 or 57 or 59 or 61 or 63 or 65 or 67 or 71 or 73 or 77 or 79 when Host && AuthorizedSender(sender):
                DispatchOperations(ExecuteEntity(sender, Messages.DecodeArguments(Messages.Encode(packet))));
                break;
            case 53 or 64 or 66 or 68 or 70 or 76 or 78 or 80 when !Host && sender == 0:
                results[packet.Header.Kind] = 1;
                break;
            case 72 or 74 or 97 or 98 when !Host && sender == 0:
                results[packet.Header.Kind] = Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0];
                break;
            case 56 or 58 or 60 or 62 when !Host && sender == 0:
                ReceiveResult(Messages.DecodeArguments(Messages.Encode(packet)));
                break;
            case 7 or 8 when !Host && sender == 0:
                pendingCalendar = null;
                ReceiveImage(packet);
                break;
            case 14 when sender == 0 && !Host && transfer == Transfer.None:
                AcceptTransfer();
                break;
            case 16 when Host && transfer == Transfer.Acks:
                awaited--;
                break;
            case 45 when Host:
                QuitPlayer(Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]);
                break;
            case >= 165 and <= 168:
                Parley.Disclosure(sender, Messages.DecodeArguments(Messages.Encode(packet)));
                break;
            case >= 128 and <= 134:
                Parley.Receive(sender, packet);
                break;
            case >= 112 and <= 118 or 122 or 124 or 125 or 154 or 163:
                ReceiveDrawing(packet);
                return;
            case 137:
                int deleted = Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0];
                if (deleted is >= 0 and < EntityLimits.Cities)
                { presentation.Units.CloseCity(new((ushort)deleted)); }
                break;
            case 135 or 136 or 138:
                RefreshCityWindow(packet);
                break;
            case 119:
                palaceAnswer = Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0];
                break;
            case 126:
                ReceiveAllyHelp(Messages.DecodeArguments(Messages.Encode(packet)));
                break;
            case 127:
                RefreshReport(Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]);
                return;
            case 120 or 121:
                // The desktop reads live status on each pump. A redraw alone
                // does not invalidate unrelated prepared city or advisor data.
                return;
            case 107 when !Host && sender == 0:
                ReceiveOutcome(Messages.DecodeArguments(Messages.Encode(packet)));
                break;
            case 106:
                var popup = Messages.DecodeArguments(Messages.Encode(packet));
                if (popup.Arguments[0] == 61)
                { Parley.Request(sender, popup.Arguments[3]); }
                else if (popup.Arguments[0] is 100 or 101)
                { Parley.Disclosure(sender, popup); }
                else if (popup.Arguments[0] is >= 95 and <= 97)
                { ReceiveExpulsion(popup); }
                else if (popup.Arguments[0] is 18 or 19 or 20 or 62 or 70 or 71 or 72 or 74 or 77 or 84)
                { ReceiveProduction(popup); }
                else if (popup.Arguments[0] == 99)
                { ReceiveTakenTechnology(popup); }
                else if (popup.Arguments[0] is >= 25 and <= 31 or 75 or 94)
                { ReceiveCapture(popup); }
                else if (popup.Arguments[0] is 23 or 24)
                { ReceivePalace(sender, popup); }
                else if (popup.Arguments[0] == 33 && ReadText(popup, 0, false, out _, out _))
                { ReceiveIncorruptible(); }
                else if (popup.Arguments[0] is 35 or 36)
                { ReceiveBribeQuestion(sender, popup); }
                else if (popup.Arguments[0] is >= 37 and <= 40)
                { SpyReport(popup); }
                else if (popup.Arguments[0] == 5 && sender == 0 && !Host && ReadText(popup, 0, false, out _, out _))
                { QueuePopup(() => new RemoteHistory(this)); }
                else if (popup.Arguments[0] is 15 or 16 or 17)
                { ReceiveDelivery(popup); }
                else if (popup.Arguments[0] == 21 && ReadText(popup, 3, false, out var drop, out _))
                {
                    QueuePopup(() => new EventText(new(Local,
                        new([$"A {drop[0]} {drop[1]} is paradropping near {drop[2]}."])), recipient));
                }
                else if (popup.Arguments[0] == 22 && ReadText(popup, 2, false, out var schism, out _))
                {
                    QueuePopup(() => new EventText(new(Local,
                        new([SinglePlayerLifecyclePresentation.SchismText(Current(), schism[0], schism[1])])), recipient));
                }
                else if (popup.Arguments[0] == 14 && sender == 0 && !Host)
                { ReceiveDestruction(popup); }
                else if (popup.Arguments[0] is 2 or 78 && sender == 0 && !Host)
                { ReceiveRaid(popup); }
                else if (popup.Arguments[0] is 3 or 4 && sender == 0 && !Host && ReadText(popup, 0, false, out _, out _))
                {
                    var warming = popup.Arguments[0] == 4 ? WarmingNotice.FearWarming : WarmingNotice.GlobalWarming;
                    QueuePopup(() => new EventText(new(Local,
                        new([SinglePlayerTurnPresentation.WarmingText(Current(), warming)])), recipient));
                }
                else if (popup.Arguments[0] is 6 or >= 11 and <= 13)
                { ReceiveShip(popup); }
                else if (popup.Arguments[0] is 0 or 1)
                { ReceiveDeparture(popup); }
                else if (popup.Arguments[0] is 56 or 57 or 80 or 98)
                { ReceiveWarNotice(popup); }
                else if (popup.Arguments[0] is 32 or >= 47 and <= 52)
                { ReceiveAnnouncement(popup); }
                else if (popup.Arguments[0] is >= 53 and <= 55)
                { ReceiveCombatResult(popup); }
                else if (popup.Arguments[0] is >= 58 and <= 60)
                { ReceiveCombatAlert(popup); }
                else if (popup.Arguments[0] is 41 or 42)
                { ReceiveNuclearNotice(popup); }
                else if (popup.Arguments[0] is 43 or 44)
                { ReceiveGovernmentNotice(popup); }
                else if (popup.Arguments[0] is 45 or 46)
                { ReceiveCombatTreaty(popup); }
                else if (popup.Arguments[0] == 34)
                { Deserted(popup); }
                else if (popup.Arguments[0] is >= 85 and <= 91)
                { CitySpyReport(popup); }
                else if (popup.Arguments[0] is 92 or 93)
                { ReceiveDevice(popup); }
                else if (popup.Arguments[0] == 79)
                { ReceiveLines(sender, popup); }
                else if (Host || sender != 0)
                { break; }
                else if (popup.Arguments[0] is >= 7 and <= 10)
                { ReceiveRetirement(popup.Arguments[0]); }
                else if (popup.Arguments[0] == 73)
                { DispatchOperations(Apollo(announceOnly: true)); }
                else if (popup.Arguments[0] == 63)
                { ReceiveNewPlayer(popup); }
                else if (popup.Arguments[0] == 83)
                { LostNotice(popup); }
                else
                { ReceiveVote(popup); }
                break;
            case 86 or 87 when Host:
                CountVote(Messages.DecodeArguments(Messages.Encode(packet)));
                break;
            case 152 or 153 or 155 or 157 or 158 or 159 or 160 or 161 or 164:
                ReceiveDecision(sender, packet);
                break;
            case 123:
                bribeAnswer = Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0];
                break;
            case 99 when Host:
                Bribe(sender, Messages.DecodeArguments(Messages.Encode(packet)));
                break;
            case 100:
                ReceiveCasualty(Messages.DecodeArguments(Messages.Encode(packet)));
                break;
            case 104:
                Chat.Receive(Messages.DecodeArguments(Messages.Encode(packet)));
                return;
            case 93 or 94 when sender == 0:
                heartbeat.Held = packet.Header.Kind == 93;
                break;
            case >= 108 and <= 111:
                ReceiveTimer(packet);
                break;
            case >= 81 and <= 85 when simultaneous:
                ReceiveLock(sender, Messages.DecodeArguments(Messages.Encode(packet)));
                break;
            case >= 139 and <= 143 when simultaneous:
                if (packet.Header.Kind == 139 && !Host && sender == 0)
                { CompleteHostCalendar(); }
                ReceivePhase(sender, packet);
                break;
            case 90 when Host && AuthorizedSender(sender):
                Stack(sender, Messages.DecodeArguments(Messages.Encode(packet)));
                break;
            case 91 when !Host && sender == 0:
                pendingStack = false;
                break;
            case 88 when Host && AuthorizedSender(sender):
                DispatchOperations(Apollo(announceOnly: false));
                break;
            case >= 144 and <= 151 when Host ? AuthorizedSender(sender) : sender == 0:
                DirectTile(Messages.DecodeArguments(Messages.Encode(packet)));
                break;
            case 89 when Host && AuthorizedSender(sender):
                ApplyTiles(Messages.DecodeArguments(Messages.Encode(packet)));
                break;
            case 21 or 92:
                // N02 differences patch live state. Re-encode pending local edits
                // before publishing any received runs over the section backing.
                image.Capture(runtime, events);
                int previousTurn = World.Globals.Turn;
                image.ReceiveDifferences(runtime, packet, () => RefreshCityWindow());
                if (World.Globals.Turn != previousTurn)
                {
                    pendingCalendar = !Host && sender == 0 && World.Events.Loaded &&
                        World.Globals.Turn == previousTurn + 1 ? new(World.Globals.Turn) : null;
                }
                break;
            case 105 when !simultaneous && !Host && sender == 0 && packet.Body.Count == 4:
                CompleteHostCalendar();
                ResetDrawings();
                World.Multiplayer.NetworkTurnCiv = unchecked((sbyte)packet.Body[0]);
                timer.Stop(true);
                break;
            case 22 when !Transferring && !Host && sender == 0 && stage == Stage.Wait && World.Multiplayer.NetworkTurnCiv == Local:
                granted = true;
                break;
            case 162 when Host:
                int completed = Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0];
                if (Owns(sender, completed))
                { EndRemoteTurn(completed); }
                break;
            default:
                return;
        }
        runtime.Publish();
    }

    private bool AuthorizedSender(ushort sender) => simultaneous ?
        lobby.Players.Any(p => p.Connection == sender && p.Active == 1 && p.Civilization > 0 && !pendingHumans.Contains(p.Civilization)) :
        stage == Stage.Wait && !Finished && sender == Destination;

    private ushort Destination => checked((ushort)lobby.Players[lobby.Mappings[actor]].Connection);

    private void Announce()
    {
        World.Globals.TurnCiv = (sbyte)actor;
        World.Multiplayer.NetworkTurnCiv = actor;
        var packet = new byte[20];
        Messages.InitializeHeader(packet, 105, 20);
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(16), actor);
        inbox.BroadcastControl(packet);
    }

    private void Exhaust(int civilization, bool cities)
    {
        foreach (ref var unit in World.Entities.Units.Scanned)
        {
            if (unit.Token.Occupied && unit.Owner.Value == civilization)
            {
                UnitMovement.Exhaust(World, runtime.Process.Rules.Definitions, ref unit);
            }
        }
        if (cities)
        {
            var records = World.Entities.Cities.Scanned;
            for (int i = records.Length - 1; i >= 0; i--)
            {
                if (records[i].Token.Occupied)
                {
                    records[i].Flags.Investigated = false;
                }
            }
        }
    }

    private void Register(string name, bool end)
    {
        string? Validate(CommandActor command) => end ? PlayerAdmission(command) :
            CanAdvance(command) ? null : "waiting_for_peer";
        runtime.RegisterCommand(new(new(1, name, end ? "End your network turn." : "Continue network play.",
            AccessClass.Player, new([]), SinglePlayerRoundHost.ResultSchema),
            (command, _, _) => new(Validate(command)),
            _ => new Scoped(this, context => Validate(context.Actor), context =>
            {
                if (end)
                {
                    UnitPlayerOrders.EndPlayerTurn(World, context.Process.Rules.Definitions);
                    World.PlayerPhaseActive = false;
                    inputHandled = true;
                }
                return new Segment(this);
            }, false)));
    }

    private CivilizationSet savedHumans;
    private bool autoplayRunning, escapePressed;

    public void AutoplayEscape()
    {
        if (World.Multiplayer.Saved.AutoplayActive || autoplayRunning)
        { escapePressed = true; }
    }

    private void BeginAutoplay()
    {
        autoplayRunning = true;
        savedHumans = World.Globals.HumanPlayers;
        World.Globals.HumanPlayers = default;
    }

    private IContinuation AutoplayMovement()
    {
        StartTimer();
        stage = Stage.AutoplayEnd;
        return new AiUnitPassOperation(Units.Ai.Begin(starts, inputs with { Viewers = inputs.Viewers with { SavedHumans = savedHumans } }, Call + "/autoplay"),
            recipient, presentation.Visit, presentation.Intelligence, presentation.Capture, presentation.Hut);
    }

    private void StopLocalTimer()
    {
        if (!Host || World.Multiplayer.Saved.TurnTimeLimit != 0)
        { timer.Stop(true); }
    }

    private IContinuation? Step()
    {
        if (stage is Stage.EndSent or Stage.Reports or Stage.Close ||
            EndSequence && stage is Stage.Wait or Stage.ProductionBegin or Stage.WaitAI or Stage.WaitMovement or Stage.Finish)
        { return OutcomeStep(); }
        if (stage == Stage.Retirement)
        { return CheckRetirement(); }
        if (stage == Stage.CheckOutcome)
        {
            if (World.PendingEndReason != EndReason.None)
            { return PublishOutcome(); }
            stage = Stage.Events;
        }
        if (stage == Stage.AutoplayEnd)
        {
            World.Globals.HumanPlayers = savedHumans;
            autoplayRunning = false;
            ref var settings = ref World.Multiplayer.Saved;
            if (escapePressed)
            {
                settings.AutoplayTurns = 1;
                escapePressed = false;
            }
            if (Host)
            {
                settings.AutoplayTurns = unchecked((short)(settings.AutoplayTurns - 1));
                if (settings.AutoplayTurns == 0)
                { settings.AutoplayActive = false; }
            }
            StopLocalTimer();
            stage = Stage.Finish;
        }
        if (simultaneous && stage != Stage.Human)
        {
            return SimultaneousStep();
        }
        switch (stage)
        {
            case Stage.Round:
                Synchronize();
                return Barrier(Stage.BeginRound, drain: true);
            case Stage.BeginRound:
                World.HumanWonders.Update(World);
                next = resume;
                if (resume != 0)
                { return CheckRetirement(); }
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
                    return Barrier(Stage.Scan, 5000);
                }
                goto case Stage.Scan;
            case Stage.Scan:
                ActivatePlayers(true);
                Synchronize();
                while (next < 8 && !World.Globals.CivsAlive.Contains(next))
                {
                    next++;
                }
                if (next >= 8)
                {
                    rounds++;
                    stage = Stage.Round;
                    return null;
                }
                actor = next++;
                stage = Stage.Announce;
                if (!takeover && resume != 0 && actor == resume)
                {
                    goto case Stage.Announce;
                }
                return new UnitTurnResetOperation(reset.Begin(actor, Call + "/reset"), recipient, presentation.Intelligence);
            case Stage.Announce:
                Synchronize();
                return Barrier(Stage.PublishActor, 5000, drain: true);
            case Stage.PublishActor:
                if (actor != Local && World.Globals.HumanPlayers.Contains(actor))
                {
                    // N03 §3 captures the slot before StartWhoseTurn, but the
                    // new-player popup consults the live mapping afterwards.
                    int slot = lobby.Mappings[actor];
                    inbox.ResetCount(22);
                    turnEnded[actor] = 0;
                    stage = Stage.Wait;
                    Announce();
                    inbox.ControlHeader(checked((ushort)lobby.Players[slot].Connection), 22);
                    AnnounceNewPlayer();
                    return null;
                }
                newPlayer[actor] = false;
                stage = Stage.PublishLocal;
                if (actor == Local && Introduction(actor) is { } intro)
                { return intro; }
                goto case Stage.PublishLocal;
            case Stage.PublishLocal:
                if (actor == Local)
                { PrepareLocalTimer(); }
                Announce();
                stage = Stage.Notice;
                goto case Stage.Notice;
            case Stage.Wait:
                if (Host)
                {
                    inbox.ResetCount(22);
                    inbox.ResetCount(107);
                    stage = Stage.Finish;
                    goto case Stage.Finish;
                }
                granted = false;
                inbox.ResetCount(22);
                World.Globals.PlayerCiv = (sbyte)Local;
                actor = Local;
                World.Globals.TurnCiv = (sbyte)actor;
                stage = Stage.Notice;
                if (actor == resume)
                {
                    goto case Stage.Notice;
                }
                return new UnitTurnResetOperation(reset.Begin(actor, Call + "/reset"), recipient, presentation.Intelligence);
            case Stage.Notice:
                if (!Host)
                { PrepareLocalTimer(); }
                stage = Stage.Upkeep;
                if (actor == Local && TurnPrompt() is { } prompt)
                { return prompt; }
                goto case Stage.Upkeep;
            case Stage.Upkeep:
                if (actor == Local && World.Multiplayer.Saved.AutoplayActive)
                { BeginAutoplay(); }
                stage = Stage.RunUpkeep;
                if (actor == Local && !autoplayRunning && resume == 0)
                { return new ThroneProgressOperation(recipient, Reports.Throne); }
                goto case Stage.RunUpkeep;
            case Stage.RunUpkeep:
                stage = Stage.Movement;
                // N03 §3 forces a reset on takeover for every actor, but
                // only the promoted ruler gets the extra upkeep gate.
                if (resume != 0 && World.Multiplayer.ResumeEvent == 0 && !(takeover && actor == Local))
                {
                    goto case Stage.Movement;
                }
                return Civilization.Begin(actor, recipient, presentation.Intelligence, Call + "/upkeep");
            case Stage.Movement:
                if (autoplayRunning)
                { return AutoplayMovement(); }
                if (actor != Local)
                {
                    stage = Stage.Finish;
                    return new AiUnitPassOperation(Units.Ai.Begin(starts, inputs, Call + "/ai"),
                        recipient, presentation.Visit, presentation.Intelligence, presentation.Capture, presentation.Hut);
                }
                if (!Host && (resume == 0 || World.Multiplayer.ResumeEvent != 0))
                {
                    Synchronize();
                }
                stage = Host ? Stage.Human : Stage.ClientIntroduction;
                return new HumanTurnNoticesOperation(notices.Begin(actor, Call + "/notices"), recipient,
                    c => Gameplay.BeginCouncil(c, recipient(c)));
            case Stage.ClientIntroduction:
                stage = Stage.Human;
                if (Introduction() is { } clientIntro)
                { return clientIntro; }
                goto case Stage.Human;
            case Stage.Human:
                if (human == null)
                {
                    StartTimer();
                    World.MovementMode = MovementMode.MoveUnits;
                }
                human ??= new(runtime, Units.Human.Begin(starts, inputs, Call + "/human"),
                    presentation.View, recipient, presentation.Visit, presentation.Intelligence, presentation.Capture, presentation.Hut);
                bool handled = inputHandled;
                inputHandled = false;
                return human.BeginSegment(handled);
            case Stage.Finish:
                if (Host)
                {
                    ClearResume();
                    Exhaust(actor, true);
                    if (World.PendingEndReason != EndReason.None)
                    { return PublishOutcome(); }
                    if (scheduled)
                    {
                        Depart();
                        return null;
                    }
                    World.Globals.TransientFlags.EndOfTurn = false;
                    stage = Stage.Scan;
                    goto case Stage.Scan;
                }
                Synchronize();
                SendCompletion();
                return Barrier(Stage.SentTurn);
            case Stage.SentTurn:
                ClearResume();
                Exhaust(Local, false);
                rounds++;
                stage = Stage.Wait;
                return null;
            default:
                throw new InvalidOperationException();
        }
    }

    // A phase must not repeat its sync or send when the transport yields.
    // The desktop continues pumping sockets while this child retains the flush.
    private PhaseBarrier Barrier(Stage after, uint timeout = 60000, bool drain = false)
    {
        stage = after;
        return new(inbox, milliseconds, timeout, drain);
    }

    private sealed class PhaseBarrier(MessageInbox queue, Func<uint> clock, uint timeout, bool drain) : IContinuation
    {
        private readonly PeerTransport.Flush? flush = timeout == 0 ? null : queue.BeginFlush(clock(), timeout);
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (flush != null && flush.Poll(clock()) == null || drain && (queue.Priority != 0 || queue.Ordinary != 0))
            { return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            return new();
        }
        public void Dispose() => flush?.Dispose();
    }

    private sealed class Segment(NetworkTurns owner) : IContinuation
    {
        private IContinuation? child;
        private bool remote;
        private OperationInput? deferredReply;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            // An off-turn decision belongs to this process and controller.
            // A reply accepted during migration must use the replacement host.
            if (remote && !owner.Stopped && (owner.Transferring || owner.Joining))
            {
                deferredReply ??= input;
                return new(CommandStatus.Pending) { ReadyToContinue = true };
            }
            if (deferredReply != null)
            {
                input = deferredReply;
                deferredReply = null;
            }
            while (!owner.Stopped)
            {
                if (owner.inbox.WaitingForFlush || owner.inbox.DispatchPaused)
                {
                    deferredReply = input;
                    return new(CommandStatus.Pending) { ReadyToContinue = true };
                }
                if (child == null && owner.callbackPrompt != null)
                {
                    // The callback also retains a private reply across a role change.
                    remote = true;
                    var pending = owner.ResumeCallback(context, input);
                    if (pending != null)
                    { return pending; }
                    break;
                }
                if (child == null && owner.decisions.TryDequeue(out var next))
                {
                    remote = true;
                    child = next();
                }
                child ??= owner.Step();
                if (child == null)
                {
                    break;
                }
                var result = child.Resume(context, input);
                if (!result.Status.Terminal())
                {
                    return result;
                }
                bool optional = remote || child is ThroneProgressOperation;
                child.Dispose();
                child = null;
                input = new();
                if (result.Status != CommandStatus.Completed && !(optional && result.Status == CommandStatus.Cancelled))
                {
                    owner.RequestStop();
                    return result;
                }
                if (remote)
                {
                    owner.Synchronize();
                    break;
                }
                if (owner.human is { } movement)
                {
                    if (movement.NeedsInput)
                    {
                        break;
                    }
                    owner.StopLocalTimer();
                    movement.Dispose();
                    owner.human = null;
                    owner.stage = Stage.Finish;
                }
            }
            context.Publish();
            return new(CommandStatus.Completed, new([
                new("input_required", new CommandValue.Boolean(owner.NeedsInput)),
                new("round_complete", new CommandValue.Boolean(owner.stage == Stage.Round)),
                new("session_stopped", new CommandValue.Boolean(owner.Stopped))]));
        }
        public void Dispose() => child?.Dispose();
    }

    public string? ConnectionFailure { get; private set; }

    public Action<Action>? ShowServerTimeout { get; set; }

    // Keep polling the provider while the desktop notice is up. The caller
    // retains this continuation even if an acknowledgement arrives meanwhile.
    private Func<bool> BeginServerTimeout(bool drain = false)
    {
        const string message = "Timed out waiting for the server.";
        System.Diagnostics.Trace.TraceWarning(message);
        bool dismissed = ShowServerTimeout == null;
        ShowServerTimeout?.Invoke(() => dismissed = true);
        return () =>
        {
            if (!dismissed)
            { return false; }
            World.TurnLoopActive = false;
            if (drain && (inbox.Priority != 0 || inbox.Ordinary != 0))
            { return false; }
            ConnectionFailure = message;
            RequestStop();
            return true;
        };
    }

    public override void RequestStop()
    {
        stopped = true;
        World.TurnLoopActive = false;
        human?.RequestStop();
    }
    protected override void DisposeRounds()
    {
        Drag.Stop();
        inbox.CancelFlush();
        callbackFlush?.Dispose();
        ReleaseCallbackBudget();
        callbackChild?.Dispose();
        callbackSteps?.Dispose();
        joinFlush?.Dispose();
        lobby.Registered = null;
        lobby.RunningGame = null;
        proposal?.Dispose();
        transferFlush?.Dispose();
        timer.Dispose();
        lobby.PlayingLoss = null;
        inbox.Dispatch -= Receive;
        inbox.DrawNext -= DrawNext;
        inbox.Relayed -= Parley.Observe;
        World.FlushTileBatch = null;
        World.NetworkMovement = null;
        World.NetworkDecisions = null;
        World.RemoteEntities = null;
        human?.Dispose();
    }
}
