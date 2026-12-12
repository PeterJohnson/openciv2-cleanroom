using OpenCiv2.Formats;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Session;

public sealed record HotseatTimerChoice(short Choice, string? Custom = null, string? Error = null);

public sealed partial class HotseatGame
{
    public HotseatTimerChoice? PendingTimer { get; private set; }
    public bool CanChangeTimer => CanSave && runtime.World.Multiplayer.NetworkHost && runtime.World.Multiplayer.PlayerCount <= 1;

    public void BeginTimerChange()
    {
        RequireRunning();
        if (!CanChangeTimer)
        { throw new InvalidOperationException("Only a local host at human input can change the timer."); }
        runtime.SinglePlayerRecorder?.Invalidate();
        session.TimerChangeActive = true;
        effects.StopHumanTimer();
        PendingTimer = new(runtime.Process.MultiplayerPreferences.Timer);
        runtime.Publish();
    }

    // N03 §§10–11. PlayerCount counts connections, not the local human roster.
    // Network proposal/vote callers cannot enter this local chooser.
    public void AnswerTimer(HotseatTimerChoice expected, bool accepted, int choice, string? text)
    {
        RequireRunning();
        ArgumentNullException.ThrowIfNull(expected);
        if (!ReferenceEquals(expected, PendingTimer))
        { throw new InvalidOperationException("Stale timer prompt."); }
        ref var live = ref runtime.World.Multiplayer.Saved;
        ref var preferences = ref runtime.Process.MultiplayerPreferences;
        if (expected.Custom is not null)
        {
            if (!accepted)
            { PendingTimer = new(preferences.Timer); return; }
            int seconds;
            try
            { seconds = ClassicReader.ParseInteger(ClassicText.EncodeWindows1252(text ?? "")); }
            catch (ArgumentException) { seconds = 0; }
            if (seconds < 0)
            {
                live.AutoplayActive = !live.AutoplayActive;
                live.AutoplayTurns = unchecked((short)-seconds);
                runtime.Publish();
            }
            if (seconds is < 10 or > 3600)
            { PendingTimer = expected with { Error = "Enter a duration from 10 to 3600 seconds." }; return; }
            live.TurnTimeLimit = seconds * 1000;
            preferences.Timer = 6;
        }
        else if (accepted)
        {
            if (choice == 6)
            { PendingTimer = new(6, preferences.CustomTimer); return; }
            live.TurnTimeLimit = choice switch
            {
                0 => 0,
                1 => 30000,
                2 => 60000,
                3 => 120000,
                4 => 180000,
                5 => 300000,
                _ => throw new ArgumentOutOfRangeException(nameof(choice))
            };
            preferences.Timer = (short)choice;
        }
        PendingTimer = null;
        session.TimerChangeActive = false;
        if (!accepted)
        { effects.ResumeHumanTimer(); }
        else if (live.TurnTimeLimit != 0)
        { effects.StartHumanTimer(); }
        if (live.AutoplayActive)
        { runtime.World.PlayerPhaseActive = false; }
        runtime.Publish();
    }
}
