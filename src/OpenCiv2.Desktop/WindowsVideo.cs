internal static class WindowsVideo
{
    internal static string Tool(string name) => OperatingSystem.IsWindows() ? name + ".exe" : name;

    internal static bool Installed(string directory) => OperatingSystem.IsWindows()
        && File.Exists(Path.Combine(directory, Tool("ffmpeg")))
        && File.Exists(Path.Combine(directory, Tool("ffprobe")));
}
