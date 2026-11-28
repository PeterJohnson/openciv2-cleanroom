using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats;

/// <summary>Opaque classic records, rebound to a separately restored world. Semantic world fields
/// are not converted through F06 to capture this adapter state.</summary>
public sealed record RecordCompatibilityState(StoredGlobals Globals, OwnedList<StoredCivilization> Civilizations,
    ScenarioParameters? Scenario, MultiplayerRecord? Multiplayer, OwnedList<KeyValuePair<UnitToken, StoredUnit>> Units,
    OwnedList<KeyValuePair<CityToken, StoredCity>> Cities, MapCompatibilityState? Map)
{
    public static RecordCompatibilityState Capture(RecordCompatibility source, WorldLifetime lifetime, MapStorage map)
    {
        if (source.For(lifetime) is null)
        { throw new ArgumentException("Opaque records belong to another world"); }
        return new(source.Globals, new(source.Civilizations), source.Scenario, source.Multiplayer,
            new(source.Units.OrderBy(p => p.Key.Value)), new(source.Cities.OrderBy(p => p.Key.Value)), source.Map?.Capture(map));
    }

    public RecordCompatibility Restore(GameState world)
    {
        if (Civilizations.Count != EntityLimits.Civilizations)
        { throw new ArgumentException("Invalid opaque civilization records"); }
        var result = new RecordCompatibility(world.Lifetime) { Globals = Globals, Scenario = Scenario, Multiplayer = Multiplayer };
        for (int i = 0; i < Civilizations.Count; ++i)
        { result.Civilizations[i] = Civilizations[i]; }
        foreach (var entry in Units)
        { result.Units.Add(entry.Key, entry.Value); }
        foreach (var entry in Cities)
        { result.Cities.Add(entry.Key, entry.Value); }
        if (Map is not null)
        { result.Map = new(world.Map, Map); }
        result.Attach(world.Lifetime);
        return result;
    }
}
