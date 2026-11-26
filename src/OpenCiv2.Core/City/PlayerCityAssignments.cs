using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.City;

public enum CityAssignmentResult { Changed, NotControlled, NotAvailable, NotSpecialist, CityTooSmall }

/// <summary>C02 accepted resource-tile and citizen actions. The session admits a stable
/// city identity; C03 owns cached preparation and full recalculation after a change.
/// Painting and window state are not gameplay gates (P06).</summary>
public sealed class PlayerCityAssignments(GameState world, CityWorking working, CityEconomy economy)
{
    private bool Controlled(CitySlot city) => world.Entities.Cities.At(city).Owner.Value == world.Multiplayer.LocalHuman
        || world.Globals.RevealMap != 0;

    public CityAssignmentResult Tile(CitySlot slot, int index)
    {
        if (index is < 0 or > 20)
        { return CityAssignmentResult.NotAvailable; }
        if (!Controlled(slot))
        { return CityAssignmentResult.NotControlled; }
        economy.Calculate(slot, false);
        ref var city = ref world.Entities.Cities.At(slot);
        if (index == 20)
        { Reset(); }
        else if (city.WorkedTiles.Contains(index))
        {
            city.WorkedTiles = city.WorkedTiles.With(index, false);
            working.AdjustSpecialists(slot, 1);
        }
        else if (world.Calculation.Availability[index] != TileAvailability.None)
        { return CityAssignmentResult.NotAvailable; }
        else if (world.Calculation.SpecialistCount == 0)
        { Reset(); }
        else
        {
            city.WorkedTiles = city.WorkedTiles.With(index);
            working.AdjustSpecialists(slot, -1);
        }
        economy.Calculate(slot);
        return CityAssignmentResult.Changed;

        void Reset()
        {
            ref var value = ref world.Entities.Cities.At(slot);
            value.WorkedTiles = default;
            value.SpecialistCount = 0;
        }
    }

    public CityAssignmentResult Citizen(CitySlot slot, int index)
    {
        // Semantic citizen indices exclude negative/wrapped reference UI coordinates.
        if (index is < 0 or > short.MaxValue)
        { return CityAssignmentResult.NotAvailable; }
        if (!Controlled(slot))
        { return CityAssignmentResult.NotControlled; }
        economy.Calculate(slot, false);
        int size = world.Entities.Cities.At(slot).Size;
        int workers = size - world.Calculation.SpecialistCount;
        if (index < workers)
        { return CityAssignmentResult.NotSpecialist; }
        int position = index - workers;
        if (position >= world.Calculation.SpecialistCount)
        { return CityAssignmentResult.NotSpecialist; }
        var kind = working.Specialist(slot, position);
        if (size < 5 && kind == SpecialistKind.Entertainer)
        { return CityAssignmentResult.CityTooSmall; }
        kind = size < 5 || kind == SpecialistKind.Scientist ? SpecialistKind.Entertainer : kind + 1;
        working.SetSpecialist(slot, position, kind);
        economy.Calculate(slot);
        return CityAssignmentResult.Changed;
    }
}
