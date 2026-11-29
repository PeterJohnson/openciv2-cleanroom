using OpenCiv2.Base;
namespace OpenCiv2.Contracts;

public enum TerrainWorldEditKind { Prepare = 0, Features = 1, Terrain = 2 }
[Flags]
public enum EditorTerrainFeatures { None = 0, Irrigation = 1, Mine = 2, Road = 4, Railroad = 8, Fortress = 16, Airbase = 32, Pollution = 64 }
/// <summary>S03 §4 accepted action. Null ChainTerrain selects the final irrigation-chain terrain (repeat).
/// Prepare commits only that terrain choice; cancelling a later draft does not undo it.</summary>
public sealed record TerrainWorldEdit(TerrainWorldEditKind Kind, ulong Revision, MapPoint Position, int? ChainTerrain = null, int Value = 0);
public sealed record EditorTerrainType(int Value, string Name);
public sealed record WorldEditorTerrain(ulong Revision, MapPoint Position, int OriginalTerrain, bool Ocean,
    EditorTerrainFeatures Features, OwnedList<EditorTerrainType> Chain, OwnedList<EditorTerrainType> Types);
