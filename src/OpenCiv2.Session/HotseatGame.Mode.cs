using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed record HotseatModeStatus(bool Enabled, bool EverCheated, bool Scenario, int Passwords);

public sealed partial class HotseatGame
{
    // P05's external menu-mode input defaults to absent. No gameplay command,
    // player lease, package declaration or unprotected roster supplies it.
    public HotseatModeStatus? ModeStatus(IPlayerClient player)
    {
        if (!MayConfigure(player) || effects.MenuModeOverride?.Invoke() != true)
        { return null; }
        var world = runtime.World;
        return new(world.Globals.GameOptions.CheatMode, world.Globals.Status.Cheated,
            world.Globals.Status.Scenario, Enumerable.Range(0, EntityLimits.Civilizations)
                .Count(c => world.Multiplayer.Passwords.Present[c]));
    }

    public bool ToggleMode(IPlayerClient player, HotseatModeStatus expected, bool confirmed)
    {
        RequireRunning();
        if (ModeStatus(player) is not { Passwords: 0 } status || expected != status)
        { return false; }
        bool first = !status.Enabled && !status.EverCheated;
        if (first && !confirmed)
        { return false; }
        runtime.SinglePlayerRecorder?.Invalidate();
        advancing = true;
        try
        {
            var world = runtime.World;
            if (first)
            { world.Globals.Status.Cheated = true; }
            world.Globals.GameOptions.CheatMode = !status.Enabled;
            effects.StopHumanTimer();
            ref var live = ref world.Multiplayer.Saved;
            if (world.Globals.GameOptions.CheatMode)
            {
                live.CheatTurnTime = live.TurnTimeLimit;
                live.TurnTimeLimit = 0;
            }
            else
            {
                live.TurnTimeLimit = live.CheatTurnTime;
                effects.ResumeHumanTimer();
            }
            runtime.Publish();
            return true;
        }
        catch { FailClosed("hotseat_mode_change_failed"); throw; }
        finally { advancing = false; }
    }
}
