using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Session;

/// <summary>N03 §11 setup timer chooser, including custom input retries and autoplay.
/// No in-game vote, network traffic or timer scheduling occurs in this child.</summary>
public static class SetupTurnTimer
{
    public static bool Select(SessionRuntime runtime, ISetupTimerInteraction services, string? incomingText = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (runtime.Active)
        { throw new InvalidOperationException("Timer setup requires an inactive candidate"); }
        using var pin = runtime.PinWorld();
        ref var preferences = ref runtime.Process.MultiplayerPreferences;
        ref var live = ref runtime.World.Multiplayer.Saved;
        short original = preferences.Timer;
        string? produced = incomingText;
        while (true)
        {
            preferences.Timer = original;
            int modal = services.ChooseTimer(preferences.Timer);
            if (modal < 0)
            { return false; }
            preferences.Timer = unchecked((short)modal);
            switch (modal)
            {
                case 0:
                    live.TurnTimeLimit = 0;
                    break;
                case 1:
                    live.TurnTimeLimit = 30_000;
                    break;
                case 2:
                    live.TurnTimeLimit = 60_000;
                    break;
                case 3:
                    live.TurnTimeLimit = 120_000;
                    break;
                case 4:
                    live.TurnTimeLimit = 180_000;
                    break;
                case 5:
                    live.TurnTimeLimit = 300_000;
                    break;
                case 6:
                    while (true)
                    {
                        var reply = services.ChooseCustomTimer(preferences.CustomTimer);
                        if (!reply.Available)
                        { return false; }
                        modal = reply.ModalResult;
                        if (reply.Text is not null)
                        { produced = reply.Text; }
                        if (modal < 0)
                        { break; }
                        if (produced is null)
                        { throw new InvalidOperationException("Custom timer text was not produced"); }
                        int seconds = ClassicReader.ParseInteger(ClassicText.EncodeWindows1252(produced));
                        if (seconds < 0)
                        {
                            live.AutoplayActive = !live.AutoplayActive;
                            live.AutoplayTurns = unchecked((short)-seconds);
                        }
                        else if (seconds is >= 10 and <= 3600)
                        {
                            live.TurnTimeLimit = seconds * 1000;
                            break;
                        }
                    }
                    if (modal < 0)
                    { continue; }
                    break;
            }
            // The custom modal overwrites the original choice. Ordinary OK (0)
            // does not save the text, even though the chosen row was Custom (6).
            if (modal == 6)
            { preferences.CustomTimer = produced!; }
            return true;
        }
    }
}
