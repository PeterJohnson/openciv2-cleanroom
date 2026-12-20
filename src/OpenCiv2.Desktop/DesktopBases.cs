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
        "openciv2" or "modern" => new(ContentMode.OpenCiv2, ""),
        _ => new(ContentMode.Classic, Path.GetFullPath(value))
    };
}

internal static class DesktopBases
{
    internal static DesktopBase? Sound, Articles, Music;

    internal static ClassicSaveExclusions SaveExclusions(string path)
    {
        if (!DesktopRuleSelection.IsClassicSave(path) || SeamApp.GraphicsPreferences?.Artwork is not { } value)
        { return ClassicSaveExclusions.None; }
        return (value.SaveArtwork ? 0 : ClassicSaveExclusions.Artwork) |
            (value.SaveSound ? 0 : ClassicSaveExclusions.Sound) |
            (value.SaveArticles ? 0 : ClassicSaveExclusions.Articles) |
            (value.SaveRules ? 0 : ClassicSaveExclusions.Rules);
    }
    internal static DesktopBase MusicSource(ArtworkPreferences value, bool launch) =>
        launch && Music is not null ? Music : new(value.Music, value.Installation);
    private static (DesktopBase Sound, DesktopBase Articles) Resolve(ArtworkPreferences preferences, bool launch) =>
        (launch && Sound is not null ? Sound : new(preferences.Sound, preferences.Installation),
         launch && Articles is not null ? Articles : new(preferences.Articles, preferences.Installation));

    internal static ClassicGameplayResources Install(ClassicGameplayResources game, ResolvedPack? package)
    {
        var choice = Resolve(SeamApp.GraphicsPreferences?.Artwork ?? new(), true);
        var articles = package is not null && !DesktopEncyclopedia.Bundled(package.Manifests.Last().Pack)
            ? new DesktopBase(ContentMode.GameDefault, "") : choice.Articles;
        var bases = Capture(choice.Sound, articles, game.Context.Extension);
        if (game.Context.ModernBase is not null && game.Context.UsesLocal(ClassicSaveExclusions.Sound))
        {
            // A loose save has a single physical directory. Its local WAVs still
            // precede the selected base, even when they share the home identity.
            bases = bases.Prefer(ClassicBases.Effects.Where(leaf =>
                Lookup(game, game.ScenarioDirectory, leaf) is { } bytes && !DesktopStockMedia.IsStockWave(bytes)).ToArray());
        }
        return game.WithBases(bases);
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
        if (game.Context.UsesLocal(ClassicSaveExclusions.Sound) && present is not null && (scenario != game.MediaHome || bases?.Overrides.Contains(leaf) == true))
        { return present; }
        if (bases?.Sound == ClassicBase.OpenCiv2)
        { return null; }
        if (bases?.Sound == ClassicBase.Classic)
        {
            var file = bases.Files.Single(f => f.Key == leaf);
            return file.Failed ? new([]) : file.Bytes;
        }
        return game.Context.UsesLocal(ClassicSaveExclusions.Sound) ? present ?? Lookup(game, game.MediaHome, leaf) : null;
    }

    internal static OwnedList<byte>? Lookup(ClassicGameplayResources game, string directory, string leaf)
    {
        string path = directory.TrimEnd('/', '\\') + "\\SOUND\\" + leaf;
        return game.Waves.FirstOrDefault(w => StringComparer.OrdinalIgnoreCase.Equals(w.Path, path))?.Bytes;
    }

    private static string WaveStatus(OwnedList<byte> bytes)
    {
        if (bytes.Count == 0)
        { return "empty"; }
        try
        { _ = WaveAudio.Decode(bytes.ToArray()); }
        catch (InvalidDataException) { return "invalid WAV"; }
        return "available";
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
            return WaveStatus(bytes);
        }
        else if (bytes.Contains((byte)0) || !bytes.Contains((byte)'@'))
        { return "check sections"; }
        return "available";
    }

    internal static IEnumerable<string> Inventory(ClassicBases bases) => bases.Files.Select(file =>
        $"{file.Key} · installation · {Status(file)} · " + (file.Bytes is null ? "-" : Convert.ToHexString(SHA256.HashData(file.Bytes.ToArray()))));

    internal static string Inspect(ArtworkPreferences value, bool launch = false, string? scenario = null, string? saveBase = null)
    {
        var choice = Resolve(value, launch);
        var bases = Capture(choice.Sound, choice.Articles, "TXT");
        var music = MusicSource(value, launch);
        string tracks = music.Mode == ContentMode.Classic
            ? $"Classic · {new DesktopMusicSource(music).Tracks.Length} tracks found in Music"
            : "Modern";
        string report = Describe(bases) + $"\nMusic · {tracks}";
        if (saveBase is not null)
        {
            bool LocalRules(string path) => Directory.Exists(path) && new ClassicStorage(path).Exists("", "RULES.TXT");
            string rules = value.SaveRules && scenario is not null && LocalRules(scenario) ? "RULES.TXT beside the save" :
                string.IsNullOrWhiteSpace(saveBase) ? "Modern" :
                LocalRules(saveBase) ? "Selected data folder" : "Missing RULES.TXT in the selected data folder";
            var ignored = new[] { value.SaveArtwork ? null : "artwork", value.SaveSound ? null : "sound effects",
                value.SaveArticles ? null : "Civilopedia", value.SaveRules ? null : "rules" }.OfType<string>().ToArray();
            if (ignored.Length > 0)
            { report += "\nIgnoring files beside the save · " + string.Join(", ", ignored); }
            report = $"Rules · {rules}\nClassic saves cannot verify which rules were used.\n" + report;
        }
        if (scenario is null)
        { return saveBase is not null ? report : report + "\nNew world rules and text · " + (value.Game == ContentMode.Classic ? "Classic" : "Modern"); }
        var local = Capture(new(saveBase is null || value.SaveSound ? ContentMode.Classic : ContentMode.OpenCiv2, scenario),
            new(saveBase is null || value.SaveArticles ? ContentMode.Classic : ContentMode.OpenCiv2, scenario), "TXT");
        var present = local.Files.Where(f => f.Bytes != null || f.Failed).Select(f => f.Key + " " + Status(f));
        return report + "\nScenario · " + string.Join(", ", present.DefaultIfEmpty("no unit WAV or TXT articles found")) + "\nEvent sounds are checked at scenario setup.";
    }

    // Only aggregate results are public. Never reveal action names, triggers, targets or paths.
    internal static string EventSummary(ClassicGameplayResources game, OpenCiv2.Core.State.EventCollection? events, bool restored)
    {
        if (events is null)
        { return ""; }
        var statuses = new Dictionary<string, int>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < events.Count; ++i)
        {
            var action = events.At(i);
            if (!action.Values.Actions.PlayWaveFile)
            { continue; }
            var name = action.Strings[OpenCiv2.Core.ScenarioPresentationActions.WaveNameField];
            if (!name.Present || !seen.Add(name.Value))
            { continue; }
            ClassicGameplayWave? Find(string directory) =>
                game.Waves.FirstOrDefault(w => w.Path == directory + "\\SOUND\\" + name.Value);
            var local = Find(game.ScenarioDirectory);
            bool scenario = game.ScenarioDirectory != game.MediaHome && local?.Bytes is not null;
            var selected = scenario ? local : Find(game.MediaHome);
            string result;
            if (selected?.Bytes is not { } bytes)
            { result = (selected?.ReadFailure ?? "missing") + " · silent"; }
            else
            {
                string layer = scenario ? "scenario" : DesktopStockMedia.IsStockWave(bytes) ? "matching free fallback" :
                    restored ? "captured fallback" : game.ScenarioDirectory == game.MediaHome ? "home" : "home fallback";
                string status = selected.ReadFailure ?? (restored && bytes.Count == 0 ? "empty or failed capture" : WaveStatus(bytes));
                result = layer + (status == "available" ? "" : " " + status + " · silent");
            }
            statuses[result] = statuses.GetValueOrDefault(result) + 1;
        }
        return statuses.Count == 0 ? "" : "\nEvent sounds · " +
            string.Join(", ", statuses.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Value} {p.Key}"));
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
            string layer = !game.Context.UsesLocal(ClassicSaveExclusions.Sound) ? "Installation" : game.Bases?.Overrides.Contains(key) == true
                ? (game.Context.ModernBase is not null ? "Save folder or editor" : "Package or editor") :
                game.ScenarioDirectory != game.MediaHome && Lookup(game, game.ScenarioDirectory, key) != null ? "Scenario" :
                game.Bases?.Sound == ClassicBase.Classic ? "Installation" : "Game";
            if (!sources.TryGetValue(layer, out var keys))
            { sources[layer] = keys = []; }
            keys.Add(Path.GetFileNameWithoutExtension(key));
            string status = Status(new(key, data));
            if (status != "available")
            { notes.Add(key + " " + status + " · silent"); }
        }
        if (game.Encyclopedia.SeparateScenarioDirectory || game.Context.ModernBase is not null &&
            (game.Encyclopedia.ScenarioDescribePresent == true || game.Encyclopedia.ScenarioPediaPresent == true))
        {
            if (game.Encyclopedia.ScenarioDescribePresent == false)
            { notes.Add("Scenario DESCRIBE absent · descriptions and advance facts restricted"); }
            else if (game.Encyclopedia.ScenarioDescribePresent == true)
            { notes.Add("Scenario DESCRIBE"); }
            if (game.Encyclopedia.ScenarioPediaPresent == true)
            { notes.Add("Scenario PEDIA · standard advance facts suppressed"); }
        }
        notes.AddRange(sources.Select(pair => pair.Key + " · " + string.Join(", ", pair.Value)));
        string skipped = game.Context.Exclusions == ClassicSaveExclusions.None ? "" : $"Base only · {game.Context.Exclusions}\n";
        return (game.Context.ModernBase is null ? "" : "Modern game data\n") + skipped + Describe(game.Bases) + "\n" + count + " WAV selections · other cues use matching free effects where available. " + string.Join(", ", notes);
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
    private static string Name(ClassicBase mode) => mode switch
    {
        ClassicBase.GameDefault => "Game default",
        ClassicBase.OpenCiv2 => "Modern",
        _ => mode.ToString()
    };
}
