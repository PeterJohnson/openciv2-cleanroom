using OpenCiv2.IO.Native;
using OpenCiv2.Network;

namespace OpenCiv2.Platform.Native;

/// <summary>N01 §6. Only immediate, locally installed scenario folders may be selected by ServerPath.</summary>
public sealed record NetworkScenarioFolder(string DirectoryPath, string SelectedPath)
{
    private const string ClassicPrefix = @"\SCENARIO\";

    public static string Home(string storage) => Path.Combine(Path.GetFullPath(storage), "scenarios");

    // Only for a new local host. A promoted client relays the received path.
    public static NetworkGamePath Advertise(NetworkGamePath local)
    {
        if (local.Subdirectory.Length == 0)
        { return local; }
        var path = local with { Subdirectory = ClassicPrefix + local.Subdirectory };
        _ = path.Packet();
        return path;
    }

    public static bool IsInstalled(string storage, ClassicStorage source)
    {
        // Working is canonical, including the extended path prefix on Windows.
        string home = Home(storage);
        return Directory.Exists(home) && Path.GetDirectoryName(source.Working) is string parent &&
            ClassicStorage.PathEqual(parent, new ClassicStorage(home).Working);
    }

    public static NetworkScenarioFolder? Find(string storage, NetworkGamePath request)
    {
        string home = Home(storage);
        // Original Windows hosts include this installation-relative prefix
        // on restored campaigns. Keep the original ServerPath intact for relay.
        string name = request.Subdirectory;
        if (name.StartsWith(ClassicPrefix, StringComparison.OrdinalIgnoreCase))
        { name = name[ClassicPrefix.Length..]; }
        if (!Directory.Exists(home) || name.Length == 0 || request.Filename.Length == 0 ||
            name.IndexOfAny(['/', '\\', ':', '\0']) >= 0 ||
            request.Filename.IndexOfAny(['/', '\\', ':', '\0']) >= 0)
        { return null; }

        // Match local directory entries only. Never open a save named by the
        // server. Its basename selects at most an installed briefing text.
        var matches = new DirectoryInfo(home).EnumerateDirectories()
            .Where(d => ClassicStorage.PathEqual(d.Name, name) &&
                (d.Attributes & FileAttributes.ReparsePoint) == 0).Take(2).ToArray();
        if (matches.Length != 1)
        { return null; }
        var directory = matches[0];
        string stem = Path.GetFileNameWithoutExtension(request.Filename);
        if (stem.Length == 0 || stem.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        { return null; }
        var texts = directory.EnumerateFiles().Where(f => ClassicStorage.PathEqual(f.Name, stem + ".TXT") ||
            ClassicStorage.PathEqual(f.Name, "RULES.TXT")).ToArray();
        if (texts.Any(f => (f.Attributes & FileAttributes.ReparsePoint) != 0) ||
            texts.Select(f => f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != texts.Length)
        { return null; }
        string? briefing = texts.FirstOrDefault(f => ClassicStorage.PathEqual(f.Name, stem + ".TXT"))?.FullName;
        string selected = Path.ChangeExtension(briefing ?? Path.Combine(directory.FullName, "SCENARIO"), ".SCN");
        if (selected.Length >= 260)
        { return null; }
        return new(directory.FullName, selected) { HasBriefing = briefing != null };
    }

    public bool HasBriefing { get; init; }
}
