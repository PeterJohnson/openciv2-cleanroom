using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

/// <summary>S03 §7 explicit parameter/map edits. No first-contact, region or economic recalculation.</summary>
public sealed class ScenarioParameterEditor(GameState world, CalendarValues calendar)
{
    private static readonly CivilizationSet Everyone = Enumerable.Range(0, EntityLimits.Civilizations)
        .Aggregate(default(CivilizationSet), (set, civilization) => set.With(civilization));
    public ObjectEditResult Apply(ScenarioWorldEditKind kind, int value = 0, string? text = null)
    {
        bool numeric = kind is >= ScenarioWorldEditKind.TechnologyParadigm and <= ScenarioWorldEditKind.MaximumTurns
            or >= ScenarioWorldEditKind.ObjectiveCivilization and <= ScenarioWorldEditKind.DecisiveDefeat;
        if (!Enum.IsDefined(kind) || !numeric && value != 0 || (kind == ScenarioWorldEditKind.Name) != (text is not null)
            || text is not null && (text.Contains('\0') || text.EnumerateRunes().Count() > 24)
            || kind == ScenarioWorldEditKind.ObjectiveCivilization && value is < 0 or >= EntityLimits.Civilizations)
        { return ObjectEditResult.InvalidChoice; }
        bool mapEdit = kind is >= ScenarioWorldEditKind.AssignUnowned and <= ScenarioWorldEditKind.Cover;
        if (mapEdit && !world.Map.Allocated)
        {
            return ObjectEditResult.Unavailable;
        }

        if (kind == ScenarioWorldEditKind.Reveal)
        {
            foreach (ref readonly var city in world.Entities.Cities.Scanned)
            {
                if (city.Token.Occupied && world.Map.Geometry.TileIndex(city.Position) is null)
                {
                    return ObjectEditResult.Unavailable;
                }
            }
        }

        ref var settings = ref world.Scenario;
        short stored = unchecked((short)value);
        switch (kind)
        {
            case ScenarioWorldEditKind.Refresh:
                break;
            case ScenarioWorldEditKind.TechnologyParadigm:
                settings.TechnologyParadigm = stored;
                break;
            case ScenarioWorldEditKind.YearIncrement:
                settings.YearIncrement = stored;
                break;
            case ScenarioWorldEditKind.StartYear:
                settings.StartYear = stored;
                break;
            case ScenarioWorldEditKind.MaximumTurns:
                settings.MaximumTurns = stored;
                break;
            case ScenarioWorldEditKind.Name:
                settings.Name = text!;
                break;
            case ScenarioWorldEditKind.RevolutionRestriction:
                settings.Flags.RevolutionRestriction = !settings.Flags.RevolutionRestriction;
                break;
            case ScenarioWorldEditKind.ObjectiveVictory:
                settings.Flags.ObjectiveVictory = !settings.Flags.ObjectiveVictory;
                break;
            case ScenarioWorldEditKind.WonderObjectives:
                settings.Flags.WonderObjectives = !settings.Flags.WonderObjectives;
                break;
            case ScenarioWorldEditKind.ObjectiveCivilization:
                settings.ObjectiveCiv = stored;
                break;
            case ScenarioWorldEditKind.DecisiveVictory:
            case ScenarioWorldEditKind.MarginalVictory:
            case ScenarioWorldEditKind.MarginalDefeat:
            case ScenarioWorldEditKind.DecisiveDefeat:
                settings.VictoryThresholds[(int)kind - (int)ScenarioWorldEditKind.DecisiveVictory] = stored;
                break;
            case ScenarioWorldEditKind.GovernmentLock:
                settings.Flags.GovernmentLock = !settings.Flags.GovernmentLock;
                break;
            case ScenarioWorldEditKind.NoConquestTechnology:
                settings.Flags.NoConquestTechnology = !settings.Flags.NoConquestTechnology;
                break;
            case ScenarioWorldEditKind.NoPollution:
                settings.Flags.NoPollution = !settings.Flags.NoPollution;
                break;
            case ScenarioWorldEditKind.HistoricalAi:
                settings.Flags.HistoricalAi = !settings.Flags.HistoricalAi;
                break;
            default:
                EditMap(kind);
                break;
        }
        // Entering or returning to the parameter editor prepares the date from the live turn.
        world.Globals.Year = unchecked((short)Calendar.Year(world.Globals.Turn, world.Globals, settings, calendar));
        return ObjectEditResult.Applied;
    }
    private void EditMap(ScenarioWorldEditKind kind)
    {
        var map = world.Map;
        for (int i = 0; i < map.Tiles.Length; ++i)
        {
            ref var tile = ref map.Tiles[i];
            bool occupied = (tile.Features & (MapFeatures.Unit | MapFeatures.CitySite)) != 0;
            switch (kind)
            {
                case ScenarioWorldEditKind.AssignUnowned:
                    tile.Owner ??= 0;
                    break;
                case ScenarioWorldEditKind.ClearEmptyOwners:
                    if (!occupied)
                    {
                        tile.Owner = null;
                    }

                    break;
                case ScenarioWorldEditKind.Reveal:
                    tile.RevealedTo = Everyone;
                    for (int civ = 1; civ < EntityLimits.Civilizations; ++civ)
                    {
                        map.RememberedLayer(civ)[i] = tile.Features;
                    }

                    break;
                case ScenarioWorldEditKind.Cover:
                    tile.RevealedTo = occupied && tile.Owner is < EntityLimits.Civilizations
                        ? CivilizationSet.Only(tile.Owner.Value) : default;
                    break;
            }
        }
        if (kind == ScenarioWorldEditKind.Reveal)
        {
            foreach (ref var city in world.Entities.Cities.Scanned)
            {
                if (!city.Token.Occupied)
                {
                    continue;
                }

                city.KnownTo = Everyone;
                for (int civ = 0; civ < EntityLimits.Civilizations; ++civ)
                {
                    city.RememberedSize[civ] = unchecked((byte)city.Size);
                }

                map.TileAt(city.Position).RevealedTo = Everyone;
            }
            world.Scenario.Flags.WholeMapReveal = true;
        }
        else if (kind == ScenarioWorldEditKind.Cover)
        {
            world.Scenario.Flags.WholeMapReveal = false;
        }
    }
}
