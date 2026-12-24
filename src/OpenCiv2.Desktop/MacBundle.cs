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

        return Path.Combine(contents.FullName, "Resources");
    }

    internal static bool HasProvider(string decoder, string probe) =>
        OperatingSystem.IsMacOS() && File.Exists(decoder) && File.Exists(probe);

    internal static AppBuilder UseBundleName(this AppBuilder builder) =>
        Resources() is null ? builder : builder.With(new MacOSPlatformOptions { DisableSetProcessName = true });
}
