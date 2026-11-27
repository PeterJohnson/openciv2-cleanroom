using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

internal static class Fixture
{
    // Authored ordinary-game workload, not an original-game comparison capture.
    // Keep generated geography/tribes; provide developed cities and actual AI workers.
    public static byte[] Develop(byte[] bytes, int count)
    {
        var saved = ClassicFiles.DecodeStoredSave(bytes);
        var globals = StateConversion.ToLive(saved.Globals);
        var alive = globals.CivsAlive;
        var owners = Enumerable.Range(1, 7).Where(alive.Contains).ToArray();
        if (owners.Length != 7 || count % 7 != 0) throw new InvalidDataException("Seven-civilization fixture required");
        int human = globals.SavedCurrentCiv;
        var geometry = new Geometry(saved.Map.Header.Width, saved.Map.Header.Height);
        var positions = new List<MapPoint>();
        foreach (var point in Enumerable.Range(0, geometry.Area).Select(geometry.Coordinates))
        {
            if (point.Y < 4 || point.Y >= geometry.Height - 4 || point.X < 4 || point.X >= geometry.Width - 4
                || saved.Map.Tiles[geometry.TileIndex(point)!.Value].Terrain is not (Terrain.Grassland or Terrain.Plains)
                || positions.Any(p => Math.Abs(p.X - point.X) + Math.Abs(p.Y - point.Y) < 6)) continue;
            positions.Add(point);
            if (positions.Count == count) break;
        }
        if (positions.Count != count) throw new InvalidDataException("Not enough separated city locations");
        var cities = positions.Select((point, slot) =>
        {
            byte owner = (byte)owners[slot % owners.Length];
            var city = new City
            {
                Token = new((uint)slot + 1),
                Position = point,
                Owner = new(owner),
                Founder = new(owner),
                Size = 8,
                Name = "Workload " + slot,
                KnownTo = alive,
                Production = UnitTypeIds.Warriors,
                Flags = new() { TradeDirty = true },
                FoodBox = 20
            };
            foreach (int building in new[] { BuildingIds.Temple, BuildingIds.Colosseum, BuildingIds.Cathedral, BuildingIds.Barracks, BuildingIds.Granary, BuildingIds.Aqueduct })
                city.Improvements = city.Improvements.With(building);
            if (slot < 7) city.Improvements = city.Improvements.With(BuildingIds.Palace);
            return StateConversion.ToStored(city);
        }).ToArray();
        var units = cities.SelectMany((city, slot) => new[] { UnitTypeIds.Warriors, UnitTypeIds.Engineers }.Select((type, i) => new StoredUnit
        {
            Token = new((uint)(slot * 2 + i + 1)),
            Owner = city.Owner,
            Type = new((byte)type),
            X = city.X,
            Y = city.Y,
            Home = new((ushort)slot),
            Visibility = StateConversion.EncodeCivilizations(alive)
        })).ToArray();
        globals.CityEnd = (short)cities.Length; globals.UnitEnd = (short)units.Length;
        globals.ActiveUnit = new((ushort)Array.FindIndex(units, u => u.Owner.Value == human)); globals.MovingUnit = null;
        globals.Turn = 100; globals.Year = (short)Calendar.Year(100, globals, new(), OpenCiv2.Formats.Content.GameplayContent.Builtin.Values.Calendar);
        globals.Status.Won = globals.Status.Scored = false; globals.BarbarianActivity = 0; globals.Rules.NoRestart = true;
        for (int i = 0; i < RuleLimits.Wonders; ++i) globals.WonderCity[i] = -1;
        var civs = saved.Civilizations.Select((stored, owner) =>
        {
            var civ = StateConversion.ToLive(stored);
            civ.CityCount = (short)cities.Count(c => c.Owner.Value == owner); civ.TotalCitySize = (short)(civ.CityCount * 8);
            civ.MilitaryCount = civ.CityCount; civ.Gold = 10000; civ.Government = Government.Monarchy;
            civ.TaxRate = 3; civ.ScienceRate = 4; civ.UnitsActive = civ.UnitsInProduction = default;
            civ.ContinentCities = civ.ContinentCitySize = default; civ.ContinentMilitary = civ.ContinentAttack = default;
            civ.UnitsActive[UnitTypeIds.Warriors] = civ.UnitsActive[UnitTypeIds.Engineers] = checked((byte)civ.CityCount);
            civ.UnitsInProduction[UnitTypeIds.Warriors] = checked((byte)civ.CityCount);
            foreach (int advance in new[] { AdvanceIds.Monarchy, AdvanceIds.Writing, AdvanceIds.Construction, AdvanceIds.CeremonialBurial,
                AdvanceIds.Mysticism, AdvanceIds.Monotheism, AdvanceIds.Theology, AdvanceIds.Explosives })
            {
                if (!civ.Advances.Contains(advance)) { civ.Advances = civ.Advances.With(advance); civ.NumAdvances++; }
            }
            if (owner % 2 != 0)
                foreach (int advance in new[] { AdvanceIds.Electronics, AdvanceIds.Gunpowder, AdvanceIds.Radio, AdvanceIds.Refrigeration, AdvanceIds.Railroad })
                    if (!civ.Advances.Contains(advance)) { civ.Advances = civ.Advances.With(advance); civ.NumAdvances++; }
            return StateConversion.PreserveOpaque(StateConversion.ToStored(civ), stored);
        }).ToArray();
        var tiles = saved.Map.Tiles.Select((stored, index) =>
        {
            var tile = StateConversion.ToLive(stored);
            tile.Features &= ~(MapFeatures.Unit | MapFeatures.CitySite); tile.Owner = null; tile.Claimant = 0; tile.RevealedTo = alive;
            int city = positions.IndexOf(geometry.Coordinates(index));
            if (city >= 0) { tile.Features |= MapFeatures.CitySite | MapFeatures.Unit; tile.Owner = cities[city].Owner.Value; }
            return StateConversion.PreserveOpaque(StateConversion.ToStored(tile), stored) with { RadiusOther = 0 };
        }).ToArray();
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Globals = StateConversion.PreserveOpaque(StateConversion.ToStored(globals), saved.Globals),
            Civilizations = new(civs),
            Cities = new(cities),
            Units = new(units),
            Eliminations = new(),
            Map = saved.Map with { Tiles = new(tiles), Remembered = new(saved.Map.Remembered.Select(_ => new OwnedList<byte>(tiles.Select(t => t.Features)))) }
        });
    }
}
