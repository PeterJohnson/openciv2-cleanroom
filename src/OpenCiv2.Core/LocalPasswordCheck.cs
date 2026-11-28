using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public enum LocalPasswordResult { Accepted, Incorrect, Cancelled }

/// <summary>N01 §9 case-sensitive local check shared by setup and hotseat handoff.
/// The caller presents each prompt after setting the game-active flag.</summary>
public static class LocalPasswordCheck
{
    public static bool Matches(GameState world, int civilization, string password) =>
        string.Equals(password, world.Multiplayer.Saved.Passwords[civilization], StringComparison.Ordinal);

    public static void Validate(bool accepted, string? password)
    {
        if (accepted && (password is null || password.Length > 31))
        { throw new ArgumentException("Password reply requires at most 31 UTF-16 code units"); }
    }
    public static LocalPasswordResult Reply(GameState world, int civilization, bool accepted, string? password)
    {
        Validate(accepted, password);
        if (!accepted)
        { world.TurnLoopActive = false; return LocalPasswordResult.Cancelled; }
        if (!Matches(world, civilization, password!))
        { world.TurnLoopActive = true; return LocalPasswordResult.Incorrect; }
        world.Multiplayer.Passwords.Pending[civilization] = false;
        return LocalPasswordResult.Accepted;
    }
}
