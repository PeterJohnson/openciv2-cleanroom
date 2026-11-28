using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public enum HotseatHandoffPhase { Initial, Password, PassComputer, Introduction, Completed }
public sealed record HotseatHandoffDecision(HotseatHandoffPhase Phase, int Civilization, bool IncorrectPassword = false);
public sealed record HotseatHandoffReply(bool Accepted, string? Password = null);
public sealed record HotseatHandoffResult(int Civilization, bool PasswordAccepted, MapPoint? CenterAndCursor,
    bool RefreshViews, int? RemainingSeconds);
public sealed record HotseatHandoffState(int Civilization, HotseatHandoffPhase Phase, bool PasswordAccepted,
    bool IncorrectPassword, HotseatHandoffResult? Result);

/// <summary>N04 §5 with N01 §9 password checking. The parent owns roster admission,
/// concealment, input revocation and subsequent upkeep. This operation never binds
/// a frontend or reveals a view. In particular, a cancelled password still runs
/// the handoff's required state changes; its result does not authorize disclosure.
/// The current profile admits hotseat mode only, not dormant e-mail or network entry.</summary>
public sealed class HotseatHandoff
{
    private readonly GameState world;
    private readonly Func<MapPoint> cursor;
    public HotseatHandoff(GameState world, Func<MapPoint> cursor)
    { this.world = world ?? throw new ArgumentNullException(nameof(world)); this.cursor = cursor ?? throw new ArgumentNullException(nameof(cursor)); }
    public Operation Begin(int civilization) => new(this, new(civilization, HotseatHandoffPhase.Initial, false, false, null));
    public Operation Restore(HotseatHandoffState state) => new(this, state);

    public static void ValidateState(HotseatHandoffState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Civilization is < 1 or >= EntityLimits.Civilizations || !Enum.IsDefined(state.Phase)
            || (state.Phase == HotseatHandoffPhase.Completed) != (state.Result is not null)
            || state.IncorrectPassword && state.Phase != HotseatHandoffPhase.Password
            || state.PasswordAccepted && state.Phase is HotseatHandoffPhase.Initial or HotseatHandoffPhase.Password
            || state.Result is { } result && (result.Civilization != state.Civilization
                || result.PasswordAccepted != state.PasswordAccepted || !result.RefreshViews && result.RemainingSeconds is not null))
        { throw new ArgumentException("Invalid hotseat handoff state"); }
    }

    public sealed class Operation : IDisposable
    {
        private readonly HotseatHandoff owner;
        private HotseatHandoffState state;
        private bool disposed, faulted, advancing;
        public HotseatHandoffDecision? Pending { get; private set; }
        public HotseatHandoffResult? Result => state.Result;
        public bool Completed => Result is not null;
        public bool CanCapture => !disposed && !faulted && !advancing;
        public HotseatHandoffState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Hotseat handoff has no checkpoint boundary"); }
            return state;
        }
        internal Operation(HotseatHandoff owner, HotseatHandoffState state)
        {
            ValidateState(state);
            this.owner = owner;
            this.state = state;
            if (state.Phase is not (HotseatHandoffPhase.Initial or HotseatHandoffPhase.Completed))
            { Pending = new(state.Phase, state.Civilization, state.IncorrectPassword); }
        }
        private HotseatHandoffDecision Await(HotseatHandoffPhase phase, bool incorrect = false)
        {
            state = state with { Phase = phase, IncorrectPassword = incorrect };
            return Pending = new(phase, state.Civilization, incorrect);
        }
        public HotseatHandoffDecision? Resume(HotseatHandoffReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("Failed or active hotseat handoff cannot resume"); }
            if (Completed)
            { return null; }
            if (Pending is not null && reply is null)
            { return Pending; }
            if (Pending is null && reply is not null)
            { throw new ArgumentException("Hotseat reply requires a decision"); }
            if (state.Phase == HotseatHandoffPhase.Password && reply is { Accepted: true }
                && (reply.Password is null || reply.Password.Length > 31))
            { throw new ArgumentException("Password reply requires at most 31 UTF-16 code units"); }
            try
            {
                advancing = true;
                var world = owner.world;
                if (world.Globals.Multiplayer != GameMode.Hotseat)
                { throw new InvalidOperationException("Hotseat handoff requires hotseat mode"); }
                int civilization = state.Civilization;
                switch (state.Phase)
                {
                    case HotseatHandoffPhase.Initial:
                        world.Globals.PlayerCiv = (sbyte)civilization;
                        world.TurnLoopActive = true;
                        if (world.Multiplayer.Passwords.Pending[civilization])
                        { return Await(HotseatHandoffPhase.Password); }
                        state = state with { PasswordAccepted = true };
                        return Await(HotseatHandoffPhase.PassComputer);
                    case HotseatHandoffPhase.Password:
                        if (!reply!.Accepted)
                        { world.TurnLoopActive = false; }
                        else if (!string.Equals(reply.Password, world.Multiplayer.Saved.Passwords[civilization], StringComparison.Ordinal))
                        { world.TurnLoopActive = true; return Await(HotseatHandoffPhase.Password, true); }
                        else
                        {
                            world.Multiplayer.Passwords.Pending[civilization] = false;
                            state = state with { PasswordAccepted = true };
                        }
                        return Await(HotseatHandoffPhase.PassComputer);
                    case HotseatHandoffPhase.PassComputer:
                        // HOTSEATTURN's reply is informational, including dismissal. Capture
                        // the outgoing cursor only after it returns, under the live actor.
                        int outgoing = world.Multiplayer.LocalHuman;
                        if (outgoing is < 0 or >= EntityLimits.Civilizations)
                        { throw new InvalidOperationException("Outgoing hotseat actor has no saved-view slot"); }
                        world.Multiplayer.Saved.Centers[outgoing] = owner.cursor();
                        if (world.Multiplayer.Saved.Introduced[civilization] != 1)
                        { return Await(HotseatHandoffPhase.Introduction); }
                        Finish(world.Multiplayer.Saved.Centers[civilization]);
                        return null;
                    case HotseatHandoffPhase.Introduction:
                        MapPoint? center = null;
                        for (int i = 0; i < world.Entities.Cities.End; ++i)
                        {
                            ref readonly var city = ref world.Entities.Cities.Storage[i];
                            if (city.Token.Occupied && city.Owner.Value == civilization)
                            { center = city.Position; break; }
                        }
                        Finish(center); // No city means retaining both center and cursor, with no unit fallback.
                        return null;
                    default:
                        throw new InvalidOperationException("Unknown hotseat handoff phase");
                }
            }
            catch { faulted = true; throw; }
            finally { advancing = false; }
        }
        private void Finish(MapPoint? center)
        {
            var world = owner.world;
            world.Multiplayer.Saved.Introduced[state.Civilization] = 1;
            byte previous = unchecked((byte)world.Multiplayer.LocalHuman);
            world.Multiplayer.LocalHuman = state.Civilization;
            bool refresh = previous != world.Multiplayer.LocalHuman || world.Multiplayer.ResumeCiv != 0;
            int? seconds = refresh && world.Multiplayer.Saved.TurnTimeLimit != 0 ? world.Multiplayer.Saved.TurnTimeLimit / 1000 : null;
            state = state with
            {
                Phase = HotseatHandoffPhase.Completed,
                IncorrectPassword = false,
                Result = new(state.Civilization, state.PasswordAccepted, center, refresh, seconds)
            };
            Pending = null;
        }
        public void Dispose() { disposed = true; Pending = null; }
    }
}
