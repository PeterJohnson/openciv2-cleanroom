using System.Security.Cryptography;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;

internal sealed record DesktopBase(ContentMode Mode, string Directory)
{
    internal static DesktopBase Parse(string value) => value switch
    {
        "default" => new(ContentMode.GameDefault, ""),
        "openciv2" => new(ContentMode.OpenCiv2, ""),
        _ => new(ContentMode.Classic, Path.GetFullPath(value))
    };
}

internal static class DesktopBases
{
    internal static DesktopBase? Sound, Articles;
    private static (DesktopBase Sound, DesktopBase Articles) Resolve(ArtworkPreferences preferences, bool launch) =>
        (launch && Sound is not null ? Sound : new(preferences.Sound, preferences.Installation),
         launch && Articles is not null ? Articles : new(preferences.Articles, preferences.Installation));

    internal static ClassicGameplayResources Install(ClassicGameplayResources game, ResolvedPack? package)
    {
        var choice = Resolve(SeamApp.GraphicsPreferences?.Artwork ?? new(), true);
        var articles = package is not null && !DesktopEncyclopedia.Bundled(package.Manifests.Last().Pack)
            ? new DesktopBase(ContentMode.GameDefault, "") : choice.Articles;
        return game.WithBases(Capture(choice.Sound, articles, game.Context.Extension));
    }

    private static BaseFile Read(string key, string folder, string path, int limit)
    {
        try
        {
            var storage = new ClassicStorage(folder);
            using var input = storage.OpenReadStream(storage.Working, path, out _);
            if (input is null)
            { return new(key, null, storage.EntryExists(Path.Combine(storage.Working, path))); }
            if (input.Length > limit)
            { return new(key, null, true); }
            byte[] bytes = new byte[checked((int)input.Length)];
            input.ReadExactly(bytes);
            return input.ReadByte() == -1 ? new(key, new(bytes)) : new(key, null, true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        { return new(key, null, true); }
    }

    internal static ClassicBases Capture(DesktopBase sound, DesktopBase articles, string extension)
    {
        var s = (ClassicBase)sound.Mode;
        var a = (ClassicBase)articles.Mode;
        int remaining = ClassicBases.AudioLimit;
        List<BaseFile> files = [];
        foreach (string key in ClassicBases.Keys(s, a))
        {
            if (ClassicBases.Effects.Contains(key))
            {
                var file = Read(key, sound.Directory, "SOUND\\" + key, remaining);
                remaining -= file.Bytes?.Count ?? 0;
                files.Add(file);
            }
            else
            {
                files.Add(extension.Length is > 0 and <= 16 && extension.All(char.IsAsciiLetterOrDigit)
                    ? Read(key, articles.Directory, key + "." + extension, ClassicBases.ArticleLimit) : new(key, null, true));
            }
        }
        return new(s, a, new(files), new([]));
    }

    internal static OwnedList<byte>? Effect(ClassicGameplayResources game, string scenario, string leaf)
    {
        var bases = game.Bases;
        var present = Lookup(game, scenario, leaf);
        if (present is not null && (scenario != game.MediaHome || bases?.Overrides.Contains(leaf) == true))
        { return present; }
        if (bases?.Sound == ClassicBase.OpenCiv2)
        { return null; }
        if (bases?.Sound == ClassicBase.Classic)
        {
            var file = bases.Files.Single(f => f.Key == leaf);
            return file.Failed ? new([]) : file.Bytes;
        }
        return present ?? Lookup(game, game.MediaHome, leaf);
    }

    internal static OwnedList<byte>? Lookup(ClassicGameplayResources game, string directory, string leaf)
    {
        string path = directory.TrimEnd('/', '\\') + "\\SOUND\\" + leaf;
        return game.Waves.FirstOrDefault(w => StringComparer.OrdinalIgnoreCase.Equals(w.Path, path))?.Bytes;
    }

    internal static string Status(BaseFile file)
    {
        if (file.Failed)
        { return "unreadable or over limit"; }
        if (file.Bytes is not { } bytes)
        { return "missing"; }
        if (bytes.Count == 0)
        { return "empty"; }
        if (ClassicBases.Effects.Contains(file.Key))
        {
            try
            { _ = WaveAudio.Decode(bytes.ToArray()); }
            catch (InvalidDataException) { return "invalid WAV"; }
        }
        else if (bytes.Contains((byte)0) || !bytes.Contains((byte)'@'))
        { return "check sections"; }
        return "available";
    }

    internal static IEnumerable<string> Inventory(ClassicBases bases) => bases.Files.Select(file =>
        $"{file.Key} · installation · {Status(file)} · " + (file.Bytes is null ? "-" : Convert.ToHexString(SHA256.HashData(file.Bytes.ToArray()))));

    internal static string Inspect(ArtworkPreferences value, bool launch = false, string? scenario = null)
    {
        var choice = Resolve(value, launch);
        var bases = Capture(choice.Sound, choice.Articles, "TXT");
        if (scenario is null)
        { return Describe(bases); }
        var local = Capture(new(ContentMode.Classic, scenario), new(ContentMode.Classic, scenario), "TXT");
        var present = local.Files.Where(f => f.Bytes != null || f.Failed).Select(f => f.Key + " " + Status(f));
        return Describe(bases) + "\nScenario · " + string.Join(", ", present.DefaultIfEmpty("no unit WAV or TXT articles found"));
    }

    internal static string Summary(ClassicGameplayResources game)
    {
        List<string> notes = [];
        var sources = new Dictionary<string, List<string>>();
        int count = 0;
        foreach (string key in ClassicBases.Effects)
        {
            var data = Effect(game, game.ScenarioDirectory, key);
            if (data is null)
            { continue; }
            count++;
            string layer = game.Bases?.Overrides.Contains(key) == true ? "Package or editor" :
                game.ScenarioDirectory != game.MediaHome && Lookup(game, game.ScenarioDirectory, key) != null ? "Scenario" :
                game.Bases?.Sound == ClassicBase.Classic ? "Installation" : "Game";
            if (!sources.TryGetValue(layer, out var keys))
            { sources[layer] = keys = []; }
            keys.Add(Path.GetFileNameWithoutExtension(key));
            string status = Status(new(key, data));
            if (status != "available")
            { notes.Add(key + " " + status + " · silent"); }
        }
        if (game.Encyclopedia.SeparateScenarioDirectory)
        {
            if (game.Encyclopedia.ScenarioDescribePresent == false)
            { notes.Add("Scenario DESCRIBE absent · descriptions and advance facts restricted"); }
            else if (game.Encyclopedia.ScenarioDescribePresent == true)
            { notes.Add("Scenario DESCRIBE"); }
            if (game.Encyclopedia.ScenarioPediaPresent == true)
            { notes.Add("Scenario PEDIA · standard advance facts suppressed"); }
        }
        notes.AddRange(sources.Select(pair => pair.Key + " · " + string.Join(", ", pair.Value)));
        return Describe(game.Bases) + "\n" + count + " WAV selections · other cues use matching free effects where available. " + string.Join(", ", notes);
    }

    private static string Describe(ClassicBases? bases)
    {
        if (bases is null)
        { return "Original captured sound and Civilopedia"; }
        List<string> lines = [$"Sound · {Name(bases.Sound)}    Civilopedia · {Name(bases.Articles)}"];
        int sounds = 0, failed = 0;
        foreach (var f in bases.Files)
        {
            string status = Status(f);
            if (!ClassicBases.Effects.Contains(f.Key))
            { lines.Add(f.Key + " " + status); }
            else if (status == "available")
            { sounds++; }
            else if (f.Failed)
            { failed++; }
            else if (status != "missing")
            { lines.Add(f.Key + " " + status + " · silent"); }
        }
        if (failed > 0)
        { lines.Add($"{failed} unreadable or over-limit effects · silent. Check the installation and SOUND folder."); }
        if (bases.Sound == ClassicBase.Classic)
        { lines.Insert(1, $"{sounds}/{ClassicBases.Effects.Count} installed WAVs · missing cues use matching free effects if available"); }
        return string.Join("\n", lines);
    }
    private static string Name(ClassicBase mode) => mode == ClassicBase.GameDefault ? "Game default" : mode.ToString();
}
