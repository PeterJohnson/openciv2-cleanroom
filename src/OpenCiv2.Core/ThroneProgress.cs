using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

/// <summary>P09 authored upgrade fragments. Null means absent; empty means present and empty.</summary>
public sealed record ThroneUpgradeText(string? Introduction, string? Selection);

public sealed record ThroneUpgradeState(int Civilization, bool Overlays, short Progress, OwnedList<byte> Room);

public enum ThroneUpgradeKind { Piece, Overlay }
public readonly record struct ThroneSelection(ThroneUpgradeKind Kind, int Index);
public sealed record ThroneRoomReport(int Civilization, short Progress, OwnedList<byte> Pieces, OwnedList<bool> Overlays);
public sealed record ThroneProgressResult(int Civilization, bool Awarded, short Progress, ThroneUpgrade? Upgrade);

/// <summary>P09 persistent throne progress using actual V08 score. F04 owns the old-turn
/// call; presentation does not calculate score or mutate the room.</summary>
public sealed class ThroneProgress(GameState world, CivilizationScore score)
{
    public int Threshold(int stage)
    {
        if (stage < 0)
        {
            return 1;
        }

        if (stage == int.MaxValue)
        { throw new ArgumentOutOfRangeException(nameof(stage), "The reference threshold loop cannot terminate at this stage"); }
        // No admitted operation interleaves with this query. Sum modulo 2^32 before signed
        // division; a wide, unwrapped final threshold would give different results.
        int triangular = unchecked((int)((long)stage * (stage + 1L) / 2));
        int sum = unchecked((7 - (byte)world.Globals.Difficulty) * triangular);
        return sum / 2 + 1;
    }

    public ThroneProgressResult Check(short accelerationSelection)
    {
        MapKnowledge.RequireLocal(world);
        int actor = world.Multiplayer.LocalHuman;
        if (world.Globals.Status.Scenario || world.Globals.Multiplayer == GameMode.Hotseat)
        { return Unchanged(); }
        bool palace = false;
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            ref var city = ref world.Entities.Cities.Storage[i];
            if (city.Token.Occupied && unchecked((sbyte)city.Owner.Value) == actor
                && BuildingQueries.HasBuilding(world, new((ushort)i), BuildingIds.Palace))
            { palace = true; break; }
        }
        if (!palace || world.Globals.Turn <= accelerationSelection * 20 + 1)
        { return Unchanged(); }
        int points = score.Calculate(actor);
        ref var civ = ref world.Civilizations[actor];
        // M6 298. After the simultaneous player's score check, the empty
        // ship record carries V07's displayed flight estimate. Keep this
        // publication local to the turn check, outside general V07 previews.
        if (world.Globals.Multiplayer == GameMode.Tcp && world.Multiplayer.Saved.Simultaneous &&
            !civ.SpaceshipFlags.Exists && !civ.SpaceshipFlags.Launched &&
            !((ReadOnlySpan<short>)civ.SpaceshipParts).ContainsAnyExcept((short)0))
        {
            civ.SpaceshipArrivalYear = unchecked((short)(civ.SpaceshipLaunchYear + world.Spaceship.FlightTime / 10));
        }
        if (points < Threshold(civ.ThroneRoomUpgrades + 1))
        { return Unchanged(); }
        civ.ThroneRoomUpgrades = unchecked((short)(civ.ThroneRoomUpgrades + 1));
        var upgrade = civ.ThroneRoomUpgrades <= 37 && world.Globals.GameOptions.Throne
            ? BeginUpgrade(world.Multiplayer.LocalHuman) : null;
        return new(actor, true, civ.ThroneRoomUpgrades, upgrade);
        ThroneProgressResult Unchanged() => new(actor, false, world.Civilizations[actor].ThroneRoomUpgrades, null);
    }

    public ThroneRoomReport View(int actor) => ReadRoom(world, actor);

    /// <summary>P09 read-only persistent room; no score service or progress calculation.</summary>
    public static ThroneRoomReport ReadRoom(GameState world, int actor)
    {
        MapKnowledge.RequireLocal(world);
        ref var civ = ref world.Civilizations[actor];
        byte overlays = civ.ThroneRoom[8];
        return new(actor, civ.ThroneRoomUpgrades, new(((ReadOnlySpan<byte>)civ.ThroneRoom)[..8].ToArray()),
            new(Enumerable.Range(0, 7).Select(i => (overlays & (1 << i)) != 0)));
    }
    public ThroneUpgrade? BeginUpgrade(int actor) => BeginUpgrade(world, actor);

    // P05 Q uses the same admission as an award without running the F04 score check.
    public static ThroneUpgrade? BeginUpgrade(GameState world, int actor)
    {
        MapKnowledge.RequireLocal(world);
        ref var room = ref world.Civilizations[actor].ThroneRoom;
        bool available = (room[8] & 127) != 127;
        for (int piece = 0; piece < 7; ++piece)
        {
            available |= room[piece] < 4;
        }

        return available ? new(world, actor) : null;
    }
}

/// <summary>P09 semantic draft. An accepted selection commits once; cancellation/disposal
/// do not consume a selector. Original paired-overlay pixel fallback is not a semantic action.</summary>
public sealed class ThroneUpgrade : IDisposable
{
    private readonly GameState world;
    private bool disposed;
    public int Civilization { get; }
    public bool Overlays { get; }
    public bool Completed { get; private set; }
    public ThroneSelection? Accepted { get; private set; }
    public bool ActorCurrent => world.Multiplayer.LocalHuman == Civilization;
    internal ThroneUpgrade(GameState world, int actor)
    {
        this.world = world;
        Civilization = actor;
        Overlays = true;
        for (int i = 0; i < 8; ++i)
        {
            Overlays &= world.Civilizations[actor].ThroneRoom[i] >= 4;
        }
    }
    private ThroneUpgrade(GameState world, ThroneUpgradeState saved)
    { this.world = world; Civilization = saved.Civilization; Overlays = saved.Overlays; }
    public bool CanCapture => !disposed && !Completed && ActorCurrent;
    public ThroneUpgradeState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Throne selection is not pending for its actor"); }
        ref var civ = ref world.Civilizations[Civilization];
        return new(Civilization, Overlays, civ.ThroneRoomUpgrades, new(((ReadOnlySpan<byte>)civ.ThroneRoom).ToArray()));
    }
    public static void ValidateState(ThroneUpgradeState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Civilization is < 0 or >= EntityLimits.Civilizations || saved.Room is not { Count: 10 })
        { throw new ArgumentException("Invalid retained throne selection"); }
    }
    public static ThroneUpgrade Restore(GameState world, ThroneUpgradeState saved)
    {
        ValidateState(saved);
        MapKnowledge.RequireLocal(world);
        ref var civ = ref world.Civilizations[saved.Civilization];
        if (world.Multiplayer.LocalHuman != saved.Civilization || civ.ThroneRoomUpgrades != saved.Progress
            || !((ReadOnlySpan<byte>)civ.ThroneRoom).SequenceEqual(saved.Room.ToArray()))
        { throw new InvalidDataException("Retained throne selection does not match its world"); }
        return new(world, saved);
    }
    public OwnedList<ThroneSelection> Choices()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        MapKnowledge.RequireLocal(world);
        if (Completed || !ActorCurrent)
        {
            return OwnedList<ThroneSelection>.Empty;
        }

        return Choices(world.Civilizations[Civilization].ThroneRoom, Overlays);
    }
    public static OwnedList<ThroneSelection> Choices(ThroneUpgradeState saved)
    { ValidateState(saved); return Choices(saved.Room.ToArray(), saved.Overlays); }
    private static OwnedList<ThroneSelection> Choices(ReadOnlySpan<byte> room, bool overlays)
    {
        List<ThroneSelection> choices = [];
        for (int i = 0; i < (overlays ? 7 : 8); ++i)
        {
            if (overlays ? (room[8] & (1 << i)) == 0 : room[i] < 4)
            { choices.Add(new(overlays ? ThroneUpgradeKind.Overlay : ThroneUpgradeKind.Piece, i)); }
        }
        return new(choices);
    }
    public bool Select(ThroneSelection selection)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!Choices().Contains(selection))
        {
            return false;
        }

        ref var room = ref world.Civilizations[Civilization].ThroneRoom;
        if (Overlays)
        {
            room[8] |= (byte)(1 << selection.Index);
        }
        else
        {
            ++room[selection.Index];
        }

        Accepted = selection;
        Completed = true;
        return true;
    }
    public void Cancel() { ObjectDisposedException.ThrowIf(disposed, this); Completed = true; }
    public void Dispose() { disposed = true; }
}
