using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public enum LocalPasswordChangePhase { OldPassword, NewPassword, IncorrectPassword, PasswordChanged, Completed }

/// <summary>N01 §9 local Change Password. Secret replies stay outside command/replay records.
/// Missing prompt output is rejected; only an explicit accepted empty string clears a password.</summary>
public sealed class LocalPasswordChange
{
    private readonly GameState world;
    private readonly int civilization;
    private readonly Action resumeTimer;
    private readonly string previous;
    public LocalPasswordChangePhase Phase { get; private set; }

    public LocalPasswordChange(GameState world, int civilization, Action stopTimer, Action resumeTimer)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(stopTimer);
        ArgumentNullException.ThrowIfNull(resumeTimer);
        if (civilization is < 1 or >= EntityLimits.Civilizations)
        { throw new ArgumentOutOfRangeException(nameof(civilization)); }
        this.world = world;
        this.civilization = civilization;
        this.resumeTimer = resumeTimer;
        stopTimer();
        previous = world.Multiplayer.Saved.Passwords[civilization];
        Phase = previous.Length == 0 ? LocalPasswordChangePhase.NewPassword : LocalPasswordChangePhase.OldPassword;
    }

    public void Reply(bool accepted, string? password = null)
    {
        if (Phase == LocalPasswordChangePhase.Completed)
        { throw new InvalidOperationException("Password change is complete"); }
        if (Phase is LocalPasswordChangePhase.OldPassword or LocalPasswordChangePhase.NewPassword)
        {
            LocalPasswordCheck.Validate(accepted, password);
            if (!accepted)
            { Finish(); return; }
            if (Phase == LocalPasswordChangePhase.OldPassword)
            {
                Phase = string.Equals(previous, password, StringComparison.Ordinal)
                    ? LocalPasswordChangePhase.NewPassword : LocalPasswordChangePhase.IncorrectPassword;
                return;
            }
            var passwords = world.Multiplayer.Saved.Passwords.ToArray();
            passwords[civilization] = password!;
            world.Multiplayer.Saved.Passwords = new(passwords);
            if (password!.Length != 0)
            { Phase = LocalPasswordChangePhase.PasswordChanged; return; }
        }
        Finish();
    }

    private void Finish()
    {
        MultiplayerOperations.RefreshPasswordFlags(ref world.Multiplayer);
        world.Multiplayer.Passwords.Pending[civilization] = false;
        Phase = LocalPasswordChangePhase.Completed;
        resumeTimer();
    }
}
