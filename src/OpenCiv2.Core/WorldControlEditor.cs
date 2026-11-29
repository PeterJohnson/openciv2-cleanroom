using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

/// <summary>S03 §3 view choices. A civilization view may name any slot, including barbarians
/// and civilizations that are not alive. Cancellation is not a view choice.</summary>
public abstract record EditorMapView
{
    public sealed record Normal : EditorMapView;
    public sealed record All : EditorMapView;
    public sealed record Civilization(CivilizationSlot Slot) : EditorMapView;
}

/// <summary>S03 §§2–3's accepted human-control and map-view mutations. The host owns editor
/// authority, draft cancellation, client rebinding and redraw. These operations neither start
/// a turn nor change explored terrain, remembered features, unit orders or player workspaces.</summary>
public sealed class WorldControlEditor(GameState world)
{
    /// <summary>Alive nonbarbarian choices in slot order. No Human is a separate accepted
    /// choice, represented by null in SetHuman; the picker has no default.</summary>
    public OwnedList<CivilizationSlot> Humans => new(Enumerable.Range(1, EntityLimits.Civilizations - 1)
        .Where(world.Globals.CivsAlive.Contains).Select(slot => new CivilizationSlot((byte)slot)));

    /// <summary>S03 §3's default, calculated from the current view state without mutation.</summary>
    public EditorMapView DefaultView => world.Globals.RevealMap == 0 && world.Globals.ViewCiv < 0
        ? new EditorMapView.All() : new EditorMapView.Normal();

    public ObjectEditResult SetHuman(CivilizationSlot? selected)
    {
        if (selected is not { } civilization)
        {
            world.Globals.HumanPlayers = default;
            world.PlayerPhaseActive = false;
            return ObjectEditResult.Applied;
        }
        if (civilization.Value is 0 or >= EntityLimits.Civilizations)
        {
            return ObjectEditResult.InvalidChoice;
        }
        if (!world.Globals.CivsAlive.Contains(civilization.Value))
        {
            return ObjectEditResult.Unavailable;
        }
        world.Globals.HumanPlayers = CivilizationSet.Only(civilization.Value);
        world.Globals.PlayerCiv = world.Globals.TurnCiv = (sbyte)civilization.Value;
        world.Multiplayer.LocalHuman = civilization.Value;
        return ObjectEditResult.Applied;
    }

    /// <summary>Accepts only the offered semantic choices. Invalid/nonoffered numeric modal
    /// results are rejected under X01 rather than emulating unchecked original returns.</summary>
    public ObjectEditResult SetView(EditorMapView selected)
    {
        ArgumentNullException.ThrowIfNull(selected);
        switch (selected)
        {
            case EditorMapView.All:
                world.Globals.RevealMap = 1;
                world.Globals.ViewCiv = -1;
                break;
            case EditorMapView.Normal:
                world.Globals.RevealMap = 0;
                world.Globals.ViewCiv = -1;
                break;
            case EditorMapView.Civilization civilization when civilization.Slot.Value < EntityLimits.Civilizations:
                world.Globals.RevealMap = 0;
                world.Globals.ViewCiv = (sbyte)civilization.Slot.Value;
                world.Multiplayer.LocalHuman = civilization.Slot.Value;
                world.Globals.HumanPlayers = CivilizationSet.Only(civilization.Slot.Value);
                break;
            default:
                return ObjectEditResult.InvalidChoice;
        }
        return ObjectEditResult.Applied;
    }

    /// <summary>S03 §2 ASCII shortcut. Its dispatcher owns the single-player/cheat gates;
    /// unlike SetView, this changes only RevealMap.</summary>
    public void ToggleReveal() => world.Globals.RevealMap = world.Globals.RevealMap == 0 ? (byte)1 : (byte)0;
}
