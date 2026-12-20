namespace OpenCiv2.MapRendering;

public enum SentryAppearance { Greyscale, Silhouette }
public enum MapColorCorrection { Normal, HighContrast, Greyscale }

/// <summary>P01/P02 local presentation preferences. They never enter the session.</summary>
public readonly record struct MapDisplay(bool Bare = false, bool Grid = false, bool CityRadius = false,
    bool Ownership = false, bool ReducedMotion = false, bool FollowActive = false,
    SentryAppearance Sentry = SentryAppearance.Greyscale, MapColorCorrection Color = MapColorCorrection.Normal,
    bool HideCityNames = false, bool HideUnits = false)
{
    internal bool ShowsUnits => !Bare && !HideUnits;

    // The labor grid fills its panel independently of the world camera.
    // Cap individual features at world size, with a native-size floor when
    // zoomed far out. Terrain and connected networks still span each tile.
    internal float? CityFeatureScale { get; private init; }

    public static MapDisplay CityWorkMap(MapColorCorrection color, double worldZoom, double tileZoom) =>
        new(Color: color, HideCityNames: true, HideUnits: true)
        {
            CityFeatureScale = (float)Math.Min(1, Math.Max(1, worldZoom) / tileZoom)
        };
}
