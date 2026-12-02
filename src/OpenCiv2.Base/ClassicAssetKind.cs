namespace OpenCiv2.Base;

/// <summary>Semantic S04 source-image selections shared by trusted host contracts and
/// classic image adapters. Values retain the existing OC2GFX01 encoding.</summary>
public enum ClassicAssetKind
{
    Technology, City, CityMiscellaneous, Flag, Building, Cursor, Explosion,
    Terrain, TerrainOverlay, Coast, TerrainMiscellaneous, Unit
}

public readonly record struct ClassicAssetTarget(ClassicAssetKind Kind, int Cell);
