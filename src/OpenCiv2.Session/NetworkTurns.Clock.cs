using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    // The desktop owns windows. A headless driver can subscribe to the same close sequence.
    public event Action? CloseTimerWindows;
    public event Action? TurnAnnounced;
    public bool ShowTurnPrompts { get; set; } = true;
    public bool ReviewCasualties { get; private set; }
    public void ReviewedCasualties() => ReviewCasualties = false;
    // N02 §10. A queued popup's 1200-tick wait begins only when the
    // participant sees it. Ordinary gameplay decisions have no such timer.
    private TimedPopup? popup;
    private void QueuePopup(Func<IContinuation> create) =>
        decisions.Enqueue(() => new TimedPopup(this, create()));

    private sealed class TimedPopup(NetworkTurns session, IContinuation operation) : IContinuation
    {
        private InteractionSpec? window;
        private int opened;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            var step = operation.Resume(context, input);
            if (step.Interaction != null)
            {
                opened = session.GameTicks;
                window = step.Interaction;
                session.popup = this;
            }
            return step;
        }
        public void Poll()
        {
            if (window != null && unchecked(session.GameTicks - opened) > 1200)
            {
                session.runtime.ExpireTurnPrompt(window);
                window = null;
            }
        }
        public void Dispose()
        {
            if (session.popup == this)
            { session.popup = null; }
            operation.Dispose();
        }
    }

    private InteractionSpec? turnWindow;
    private int openedAt;
    private IContinuation? TurnPrompt() => ShowTurnPrompts && !World.Multiplayer.Saved.AutoplayActive ? new TurnNotice(this) : null;

    // N03 Show intro(c). Only the sequential host retains a fixed actor across the dialog.
    private IContinuation? Introduction(int? actor = null)
    {
        ref var settings = ref World.Multiplayer.Saved;
        if (!ShowTurnPrompts || settings.AutoplayActive || settings.Introduced[actor ?? Local] != 0)
        { return null; }
        return new CivilizationIntroduction(this, actor);
    }

    private sealed class CivilizationIntroduction(NetworkTurns session, int? actor) : IContinuation
    {
        private bool shown;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            int civilization = actor ?? session.Local;
            if (shown)
            {
                session.World.Multiplayer.Saved.Introduced[civilization] = 1;
                return new();
            }
            var player = session.Player!.ObserveSinglePlayer()!;
            string advances = WorldEntry.StartingAdvanceList(session.World, session.runtime.Process.Rules, civilization);
            string message = $"In the Beginning\n\n{player.RulerTitle} {player.Ruler}, you lead the {player.Civilization}.";
            if (advances.Length != 0)
            { message += $"\n\nStarting advances: {advances.TrimEnd(' ', ',')}."; }
            shown = true;
            return new(CommandStatus.AwaitingInteraction, Interaction: new(message, session.recipient(civilization), null, new([0]))
            { Options = new([new(0, "Continue")]) });
        }
        public void Dispose() { }
    }

    private sealed class TurnNotice(NetworkTurns session) : IContinuation
    {
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (session.turnWindow != null)
            {
                session.ReviewCasualties = input.Kind == OperationInputKind.Choice && input.Choice == 1;
                session.turnWindow = null;
                return new();
            }
            var log = session.World.Casualties[session.Local];
            int delta = unchecked(log.Count - log.Reported);
            bool losses = session.Host ? log.Reported < log.Count : delta > 0;
            if (losses)
            { log.Reported = log.Count; }
            var player = session.Player!.ObserveSinglePlayer()!;
            string message = $"{player.RulerTitle} {player.Ruler}, it is your turn.";
            if (session.simultaneous)
            { message += " Other players may move at the same time."; }
            if (losses)
            { message += delta == 1 ? " You lost one unit." : $" You lost {delta} units."; }
            if (session.World.Globals.GameOptions.Sound)
            { session.TurnAnnounced?.Invoke(); }
            session.openedAt = session.GameTicks;
            session.turnWindow = new(message, session.recipient(session.Local), null, new(losses ? [0, 1] : [0]))
            { Options = new(losses ? [new(0, "Continue"), new(1, "Review casualties")] : [new(0, "Continue")]) };
            return new(CommandStatus.AwaitingInteraction, Interaction: session.turnWindow);
        }
        public void Dispose() => session.turnWindow = null;
    }
    private readonly Func<uint> milliseconds;
    private int GameTicks => (int)Arithmetic.GameTicksFromMilliseconds(milliseconds());
    private readonly Heartbeat heartbeat;
    private readonly TurnTimer timer;
    private Callback? pending;
    private CommandId? expiredFounding;
    private Stage? watching;
    public int LostHeartbeats { get; private set; }
    // Stop retains seconds for Resume. A finished player cannot use
    // those seconds. A later 109 can still start the peer's countdown.
    // The simultaneous host prepares its next caption only after production
    // and AI movement. Until then even a global report can hold the old time.
    private bool WaitingWithStoppedTimer => !timer.Registered && timer.Seconds != 0 &&
        (simultaneous && Host
            ? stage is not (Stage.Notice or Stage.Human or Stage.AutoplayEnd)
            : stage is Stage.Wait or Stage.ProductionBegin or Stage.WaitHuman or Stage.CheckHuman);
    public string TimerText => !Stopped && timer.Shown && World.Multiplayer.Saved.TurnTimeLimit != 0 && !WaitingWithStoppedTimer
        ? $"Time remaining  {timer.Seconds / 60}:{timer.Seconds % 60:00}" : "";

    private sealed class Callback(uint due, Action fire) : IDisposable
    {
        private bool active = true;
        public void Dispose() => active = false;
        public void Run(uint now)
        {
            if (active && unchecked((int)(now - due)) >= 0)
            {
                active = false;
                fire();
            }
        }
    }

    private TurnTimer CreateTimer()
    {
        static void Ignore()
        { }
        return new(World, new(() => (uint)GameTicks,
            (delay, fire) => pending = new(unchecked(milliseconds() + (uint)delay), fire),
            () => CloseTimerWindows?.Invoke(), Ignore, Ignore, Ignore, Ignore, runtime.Publish, runtime.Publish, _ => runtime.Publish(),
            signal => inbox.Header(255, 109u + (uint)signal)));
    }

    // N03 §§3–6. Initialize the local caption before the notice, without
    // starting a callback, changing blink or sending an early 109.
    private void PrepareLocalTimer()
    {
        if (World.Multiplayer.Saved.TurnTimeLimit != 0)
        { timer.Seconds = TimerSeconds; }
    }

    private void StartTimer()
    {
        if (World.Multiplayer.Saved.TurnTimeLimit != 0)
        {
            timer.Shown = true;
            timer.Start(true);
        }
    }

    private void ReceiveTimer(Message packet)
    {
        switch (packet.Header.Kind)
        {
            case 108:
                int limit = Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0];
                World.Multiplayer.Saved.TurnTimeLimit = limit;
                timer.Shown = limit != 0;
                if (timer.Shown)
                {
                    timer.Start(true);
                }
                break;
            case 109:
                if (World.Multiplayer.Saved.TurnTimeLimit != 0)
                {
                    timer.Shown = true;
                }
                timer.Start();
                break;
            case 110:
                timer.Stop();
                break;
            case 111:
                timer.Resume();
                break;
        }
    }

    /// <summary>Current NAMECITY editor contents for this clock sample only.</summary>
    public readonly record struct FoundingDraft(CommandCorrelation Command, InteractionId Interaction, string Text);

    /// <summary>N03 §§8–10. Called on the desktop lane even when an interaction owns input.</summary>
    public void PumpClock(FoundingDraft? draft = null)
    {
        if (Stopped)
        {
            return;
        }
        // Unexpected server loss also ends the guest's running-join wait.
        // A planned handoff replaces the connection, and final reports can finish offline.
        if (!Host && lostTotal != 0 && !Transferring && !Finishing)
        {
            CheckPlayers();
            return;
        }
        Drag.Poll();
        popup?.Poll();
        if (turnWindow != null && unchecked(GameTicks - openedAt) > 1200)
        { runtime.ExpireTurnPrompt(turnWindow); }
        Parley.Poll();
        PollCallbacks();
        if (Transferring)
        {
            TransferStep();
            return;
        }
        if (Joining)
        {
            if (Host)
            { AdvanceJoin(); }
            return;
        }
        if (ChoosingTimer)
        { return; }
        if (Voting)
        {
            PollVote();
            return;
        }
        // A guest can complete its final reports after the host closes its socket.
        if (Finishing)
        { return; }
        CheckPlayers();
        if (!inbox.WaitingForFlush && !PendingDecision && !ExecutingCallback && !Parley.Active && Host && !scheduled && admissions.Count != 0 && !runtime.HasPendingCommands &&
            stage is Stage.Human or Stage.Wait or Stage.WaitHuman or Stage.Round)
        {
            BeginJoin();
            return;
        }
        if (Stopped || Host && stage == Stage.Wait && Finished)
        {
            return;
        }
        bool moving = World.PlayerPhaseActive;
        pending?.Run(milliseconds());
        if (moving && !World.PlayerPhaseActive)
        {
            inputHandled = true;
            runtime.CloseExpiredCouncil();
            expiredFounding = runtime.LocalFoundingAtExpiry();
            runtime.Publish();
        }
        if (expiredFounding is { } id && (World.PlayerPhaseActive || !runtime.CloseExpiredFounding(id, draft)))
        { expiredFounding = null; }
        if (stage != Stage.Wait && (Host || stage is not (Stage.ProductionBegin or Stage.WaitAI or Stage.WaitMovement)))
        {
            watching = null;
            return;
        }
        ushort destination = Host ? Destination : (ushort)0;
        if (watching != stage)
        {
            watching = stage;
            heartbeat.Begin(destination);
        }
        else if (heartbeat.Missed(destination))
        {
            int watched = Host ? actor : lobby.Players[0].Civilization;
            if (watched is >= 1 and <= 7)
            { EndRemoteTurn(watched); }
            if (!Host)
            {
                LostHeartbeats = unchecked(LostHeartbeats + 1);
                RecordLoss(0);
                CheckPlayers();
                return;
            }
            runtime.Publish();
        }
    }
}

public sealed partial class SessionRuntime
{
    internal CommandId? LocalFoundingAtExpiry()
    {
        foreach (var record in state.Commands.Values)
        {
            if (record.Request.Name == LocalGameplaySession.Found && !record.Update.Status.Terminal()
                && record.PlayerActor is { } actor && actor.Civilization.Value == World.Multiplayer.LocalHuman)
            { return record.Update.Correlation.Command; }
        }
        return null;
    }

    // C01 creates the city before NAMECITY. Finish only the local command that
    // crossed the deadline, including its later visit. Never replace a queued
    // reply, run creation again or answer a nested lifecycle decision.
    internal bool CloseExpiredFounding(CommandId id, NetworkTurns.FoundingDraft? draft)
    {
        if (!state.Commands.TryGetValue(id.Value, out var record) || record.Update.Status.Terminal()
            || record.Actor.Civilization.Value != World.Multiplayer.LocalHuman)
        { return false; }
        if (record.Update.Interaction is { } prompt && state.LocalGameplay?.RetainedFounding(record.Continuation) is { } founding)
        {
            if (founding.Pending is FoundingDecision.Name name)
            {
                // P04 publishes the edit when the modal completes. Match the
                // ordinary reply's rune limit and never reuse another prompt's edit.
                string text = draft is { Text: not null } edit && edit.Command == record.Update.Correlation
                    && edit.Interaction == prompt.Id && edit.Text.EnumerateRunes().Count() <= name.MaximumLength
                    ? edit.Text : name.InitialName;
                QueueInput(state, record, new(OperationInputKind.Timeout, 0, Text: text));
            }
            else if (founding.Pending is FoundingDecision.Window)
            { QueueTimeout(record, prompt); }
        }
        return true;
    }

    internal void ExpireTurnPrompt(InteractionSpec prompt)
    {
        foreach (var record in state.Commands.Values)
        {
            if (record.Update.Interaction is { } interaction && ReferenceEquals(interaction.Spec, prompt))
            {
                QueueTimeout(record, interaction);
                return;
            }
        }
    }
}
