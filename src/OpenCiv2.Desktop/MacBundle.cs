using Avalonia;

/// <summary>Locate resources relative to the running apphost, including after a Finder move.</summary>
internal static class MacBundle
{
    internal static string? Resources()
    {
        if (!OperatingSystem.IsMacOS())
        { return null; }

        var executable = new DirectoryInfo(AppContext.BaseDirectory);
        var contents = executable.Parent;
        if (executable.Name != "MacOS" || contents?.Name != "Contents" || !File.Exists(Path.Combine(contents.FullName, "Info.plist")))
        { return null; }

        string resources = Path.Combine(contents.FullName, "Resources");
        // Only the folder distribution opts in. Never interpret a path from
        // the marker or search neighbouring folders for a broken standalone app.
        if (File.Exists(Path.Combine(resources, "ExternalGraphics")) && contents.Parent?.Parent is { } installation)
        {
            return Path.Combine(installation.FullName, "OpenCiv2 Graphics");
        }
        return resources;
    }

    internal static bool HasProvider(string decoder, string probe) =>
        OperatingSystem.IsMacOS() && File.Exists(decoder) && File.Exists(probe);

    internal static AppBuilder UseBundleName(this AppBuilder builder) =>
        Resources() is null ? builder : builder.With(new MacOSPlatformOptions { DisableSetProcessName = true });
}
