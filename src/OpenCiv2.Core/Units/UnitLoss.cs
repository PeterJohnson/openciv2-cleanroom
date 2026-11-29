using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public interface IUnitLossEffects
{
    void UnitsChangedAt(MapPoint position);
    void RedrawTile(MapPoint position);
    /// <summary>State differences then flush when redraw is null; otherwise state and draw message, no flush.</summary>
    void SynchronizeLoss(MapPoint? redraw);
}

/// <summary>U01 §6 stack and cargo-aware deletion using the actual grouping and basic-deletion children.</summary>
public sealed partial class UnitLoss(GameState world, RuleTables rules, StackOperations stacks,
    UnitCargo cargo, UnitDeletion deletion, IUnitLossEffects effects)
{
    private void Authority()
    {
        if (world.Globals.Multiplayer >= GameMode.Tcp && !world.Multiplayer.NetworkHost)
        {
            throw new InvalidOperationException("Local unit loss requires authority; route through the session unit operation");
        }
    }

    private void Synchronize(bool sync, MapPoint? redraw = null)
    {
        if (sync && world.Globals.Multiplayer >= GameMode.Tcp)
        {
            effects.SynchronizeLoss(redraw);
        }
    }

    public void EraseStack(int slot, bool sync)
    {
        foreach (var check in EraseStackSteps(slot, sync))
        { CompleteCheck(check); }
    }

    internal void CompleteCheck(CivilizationCheck check) => deletion.CompleteCheck(check);

    internal IEnumerable<CivilizationCheck> EraseStackSteps(int slot, bool sync)
    {
        using var operation = BeginEraseStack(slot, sync);
        while (!operation.Completed)
        {
            if (operation.Advance() is { } check)
            { yield return check; }
        }
    }

    public void EraseWithCargo(int slot, bool sync)
    {
        foreach (var check in EraseWithCargoSteps(slot, sync))
        { CompleteCheck(check); }
    }

    internal IEnumerable<CivilizationCheck> EraseWithCargoSteps(int slot, bool sync)
    {
        using var operation = BeginEraseWithCargo(slot, sync);
        while (!operation.Completed)
        {
            if (operation.Advance() is { } check)
            { yield return check; }
        }
    }

    public void DestroyAndRedraw(int slot, bool sync)
    {
        foreach (var check in DestroyAndRedrawSteps(slot, sync))
        { CompleteCheck(check); }
    }

    internal IEnumerable<CivilizationCheck> DestroyAndRedrawSteps(int slot, bool sync)
    {
        using var operation = BeginDestroyAndRedraw(slot, sync);
        while (!operation.Completed)
        {
            if (operation.Advance() is { } check)
            { yield return check; }
        }
    }
}
