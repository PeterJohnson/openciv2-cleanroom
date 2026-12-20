using System.Text;
using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed record NetworkQuestion(int Kind, string Sender, string Description);

public sealed partial class NetworkTurns
{
    private MultiplayerOptions? proposal;
    private bool timerVote;
    private int priorLimit;
    private short priorChoice;
    public bool Voting => timerVote || proposal != null;
    public NetworkQuestion? Question { get; private set; }
    public string? VoteNotice { get; private set; }
    public int TimerSeconds => World.Multiplayer.Saved.TurnTimeLimit / 1000;
    public bool CanEditOptions => Host ? CanPropose : CanSave && Question == null;
    public bool CanPropose => Host && CanSave && !Voting && lobby.Players.All(p => p.Active == 0 || p.Civilization > 0);
    public MultiplayerOptionChoices CurrentOptions => new(runtime.Process.MultiplayerPreferences.ClearChatNewGame,
        runtime.Process.MultiplayerPreferences.ClearChatBoot, World.Multiplayer.Saved.DoubleProduction, World.Multiplayer.Saved.DoubleMovement);

    private void BroadcastVote(int kind, params string[] text)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(string.Concat(text.Select(t => t + "\0")));
        var packet = Messages.EncodeArguments(106, [kind, text.Length, 0, 0, 0, 0], bytes, 0);
        if (kind is >= 64 and <= 69)
        { inbox.BroadcastControl(packet); }
        else
        { inbox.Send(255, packet); }
    }

    private void ReceiveVote(ArgumentMessage message)
    {
        int kind = message.Arguments[0];
        if (kind is 64 or 67)
        {
            var text = Encoding.Latin1.GetString(message.Payload.ToArray()).Split('\0');
            if (message.Arguments[1] == 2 && text.Length >= 3)
            {
                Question = new(kind, text[0], text[1]);
                VoteNotice = null;
            }
        }
        else if (kind is 65 or 66 or 68 or 69)
        {
            // Units (27) can arrive before MultiOptionsChange (51), or
            // priority dispatch can reverse them. Approval follows both.
            // The host already transformed the bytes. Only mark the table.
            if (kind == 69)
            { runtime.Process.Rules.DoubleMovementApplied = World.Multiplayer.Saved.DoubleMovement; }
            Question = null;
            VoteNotice = ResultNotice(kind);
        }
    }

    private static string ResultNotice(int kind) => kind switch
    {
        65 => "Timer change rejected.",
        66 => "Timer change approved.",
        68 => "Multiplayer options rejected.",
        _ => "Multiplayer options approved."
    };

    public bool ReplyVote(NetworkQuestion question, bool accept)
    {
        if (Host || !ReferenceEquals(Question, question))
        { return false; }
        if (!inbox.Send(0, Messages.EncodeArguments(question.Kind == 64 ? 86u : 87u, [accept ? 1 : 2, 0, 0, 0, 0, 0], [], 0)))
        {
            VoteNotice = "Could not send your vote. Please try again.";
            return false;
        }
        // An accepted queue entry counts as a reply. N03 counts duplicates.
        Question = null;
        VoteNotice = null;
        return true;
    }

    private void CountVote(ArgumentMessage message)
    {
        // N03 §11 counts replies, even a second reply from the same player.
        ref var vote = ref World.Multiplayer.Vote;
        vote.Pending = unchecked(vote.Pending - 1);
        if (message.Arguments[0] == 2)
        { vote.Status = -1; }
    }

    private sealed class Channel(NetworkTurns owner) : IOptionVoteChannel, IOptionBroadcaster
    {
        public void Begin(OptionProposal value) => owner.BroadcastVote(67, value.Sender, value.Description);
        public OptionVoteProgress Poll()
        {
            var vote = owner.World.Multiplayer.Vote;
            return new(vote.Pending, vote.Status);
        }
        public void Cancel() { }
        public void Dispose() { }
        public void Rejected() => owner.BroadcastVote(68);
        public void Accepted() => owner.BroadcastVote(69);
        public void Units() => owner.inbox.BroadcastControl(Messages.EncodeArguments(27, [0, 0, 0, 0, 0, 0],
            owner.image.Rules!.Encode(27, owner.runtime.Process.Rules.Definitions), 0));
        public void Options(bool production, bool movement, bool simultaneous) =>
            owner.inbox.BroadcastControl(NetworkWorldImage.OptionsPacket(owner.runtime));
    }

    public bool ProposeOptions(MultiplayerOptionChoices choices, IFileStorage preferences)
    {
        if (!CanEditOptions)
        { return false; }
        VoteNotice = null;
        var channel = new Channel(this);
        proposal = new(runtime, 0, choices, new(preferences, () => (uint)GameTicks,
            () => lobby.Players[0].Name, () => ", ", enabled => enabled ? "Double production" : "Normal production",
            enabled => enabled ? "Double land movement" : "Normal land movement",
            channel, notice => VoteNotice = ResultNotice(notice == "PMCHANGEYES" ? 69 : 68), _ => { }), channel, this);
        PollVote();
        return true;
    }

    public bool ChoosingTimer { get; private set; }

    public bool BeginTimerChange()
    {
        if (!CanPropose)
        { return false; }
        ChoosingTimer = true;
        escapePressed = false;
        VoteNotice = null;
        timer.Stop(true);
        runtime.Publish();
        return true;
    }

    public void CancelTimerChange()
    {
        if (!ChoosingTimer)
        { return; }
        ChoosingTimer = false;
        if (Stopped || !Host)
        { return; }
        timer.Resume(true);
        CompleteTimerChange();
    }

    public bool SubmitTimer(string text)
    {
        if (!ChoosingTimer || Stopped || !Host)
        { return false; }
        // The desktop's single field also represents the no-limit row.
        int? seconds = text.Trim() == "0" ? 0 : NetworkStart.ParseTimer(runtime, text);
        if (!seconds.HasValue)
        { return false; }
        StartTimerVote(seconds.Value);
        return true;
    }

    public bool ProposeTimer(int seconds)
    {
        if (seconds != 0 && seconds is < 10 or > 3600 || !BeginTimerChange())
        { return false; }
        StartTimerVote(seconds);
        return true;
    }

    private void StartTimerVote(int seconds)
    {
        ChoosingTimer = false;
        ref var preference = ref runtime.Process.MultiplayerPreferences.Timer;
        priorChoice = preference;
        preference = seconds switch { 0 => 0, 30 => 1, 60 => 2, 120 => 3, 180 => 4, 300 => 5, _ => 6 };
        priorLimit = World.Multiplayer.Saved.TurnTimeLimit;
        World.Multiplayer.Saved.TurnTimeLimit = seconds * 1000;
        timerVote = true;
        if (lobby.Count < 2)
        {
            FinishTimerVote(true, false);
            return;
        }
        World.Multiplayer.Vote = new(lobby.Count - 1, 0, (uint)GameTicks);
        BroadcastVote(64, lobby.Players[0].Name, seconds == 0 ? "No limit" : $"{seconds / 60:00}:{seconds % 60:00}");
        runtime.Publish();
    }

    private void FinishTimerVote(bool accept, bool announce)
    {
        timerVote = false;
        if (!accept)
        {
            runtime.Process.MultiplayerPreferences.Timer = priorChoice;
            World.Multiplayer.Saved.TurnTimeLimit = priorLimit;
        }
        if (announce)
        {
            int kind = accept ? 66 : 65;
            BroadcastVote(kind);
            VoteNotice = ResultNotice(kind);
        }
        if (accept)
        {
            int limit = World.Multiplayer.Saved.TurnTimeLimit;
            timer.Shown = limit != 0;
            if (timer.Shown)
            { timer.Start(true); }
            inbox.BroadcastControl(Messages.EncodeArguments(108, [limit, 0, 0, 0, 0, 0], [], 0));
        }
        else
        { timer.Resume(true); }
        CompleteTimerChange();
    }

    private void CompleteTimerChange()
    {
        if (World.Multiplayer.Saved.AutoplayActive)
        {
            World.PlayerPhaseActive = false;
            inputHandled = true;
        }
        runtime.Publish();
    }

    public void CancelVote()
    {
        if (timerVote)
        { FinishTimerVote(false, true); }
        proposal?.Cancel();
        proposal = null;
        runtime.Publish();
    }

    private void PollVote()
    {
        if (proposal != null && proposal.Poll() != null)
        {
            proposal.Dispose();
            proposal = null;
            runtime.Publish();
        }
        if (!timerVote)
        { return; }
        ref var vote = ref World.Multiplayer.Vote;
        if (!World.Multiplayer.Handoff && unchecked(GameTicks - (int)vote.PopupTick) < 2401 &&
            vote.Pending != 0 && vote.Status != -1)
        { return; }
        vote.PopupTick = (uint)GameTicks;
        FinishTimerVote(vote.Pending == 0 && vote.Status != -1, true);
    }
}
