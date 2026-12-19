using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopBaseChecks
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) { throw new InvalidOperationException(detail); }
    }

    internal static void Saved(string path, string choice)
    {
        byte[] bytes = File.ReadAllBytes(path);
        var game = DesktopSinglePlayerSaveCodec.Recognizes(bytes) ? DesktopSinglePlayerSaveCodec.Decode(bytes).Resources : DesktopHotseatSaveCodec.Decode(bytes).Resources;
        var bases = game.Bases!;
        static ClassicBase Mode(char c) => c switch { 'c' => ClassicBase.Classic, 'o' => ClassicBase.OpenCiv2, 'd' => ClassicBase.GameDefault, _ => throw new ArgumentException() };
        Check(bases.Sound == Mode(choice[1]) && bases.Articles == Mode(choice[2]), "wrong selection");
        Check(game.Artwork!.Selection.Sources.Any(s => s.Source.StartsWith("installation/", StringComparison.Ordinal)) == (choice[0] == 'c'), "wrong artwork");
        int Marker(string leaf)
        {
            var data = DesktopBases.Effect(game, game.ScenarioDirectory, leaf);
            return data is null ? 0 : (int)(32768 * WaveAudio.Decode(data.ToArray()).Samples[0]);
        }
        Check(Marker("LARGEXPL.WAV") == 3001, "scenario override");
        Check(Marker("BIGGUN.WAV") == (choice[1] switch { 'd' => 2002, 'c' => 4002, _ => 0 }), "unmodified base effect");
        Check(game.Encyclopedia.ScenarioDescribePresent == true && game.Encyclopedia.ScenarioPediaPresent == true, "scenario policy");
        Console.WriteLine(choice + " " + DesktopBases.Summary(game));
        foreach (var row in DesktopBases.Inventory(bases)) { Console.WriteLine(row); }
    }

    internal static async Task Run(string output)
    {
        var home = Directory.CreateDirectory(Path.Combine(output, "home")).FullName;
        var install = Directory.CreateDirectory(Path.Combine(output, "install")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(output, "profile")).FullName;
        var prefs = new GraphicsPreferences(profile);
        var modern = new ArtworkPreferences();
        Check(!modern.RequiresInstallation() && modern.NewWorldDirectory == "", "fresh profile uses bundled content");
        foreach (ArtworkPreferences selection in new[]
        {
            modern with { Mode = ArtworkMode.Classic }, modern with { Sound = ContentMode.Classic },
            modern with { Articles = ContentMode.Classic }, modern with { Music = ContentMode.Classic },
            modern with { Game = ContentMode.Classic }
        })
        {
            foreach (string invalid in new[] { "", install, Path.Combine(output, "missing") })
            {
                string result = await prefs.SelectArtwork(selection with { Installation = invalid }, true);
                Check(result.Contains("RULES.TXT", StringComparison.Ordinal) && prefs.Artwork == modern, "classic source needs installation");
            }
        }
        File.WriteAllText(Path.Combine(install, "RuLeS.TxT"), "@UNITS\n");
        Directory.CreateDirectory(Path.Combine(profile, "settings"));
        File.WriteAllText(Path.Combine(profile, "settings", "artwork.oc2data"), System.Text.Json.JsonSerializer.Serialize(
            new { Mode = 0, Installation = install, Sound = 2, Articles = 0 }));
        var legacy = new GraphicsPreferences(profile);
        legacy.LoadArtwork();
        Check(legacy.Artwork == new ArtworkPreferences(Installation: install, Sound: ContentMode.Classic), "existing profile migration");
        for (int flags = 0; flags < 32; flags++)
        {
            ContentMode Choice(int bit) => (flags & bit) != 0 ? ContentMode.Classic : ContentMode.OpenCiv2;
            var selection = new ArtworkPreferences((flags & 1) != 0 ? ArtworkMode.Classic : ArtworkMode.HD,
                install, Choice(2), Choice(4), Choice(8), Choice(16));
            await prefs.SelectArtwork(selection, true);
            var loaded = new GraphicsPreferences(profile);
            loaded.LoadArtwork();
            Check(loaded.Artwork == selection && loaded.Artwork.NewWorldDirectory == ((flags & 16) != 0 ? install : ""),
                "independent base preferences " + flags);
        }
        var saved = new ArtworkPreferences(ArtworkMode.HD, install, ContentMode.Classic, ContentMode.OpenCiv2, ContentMode.Classic);
        await prefs.SelectArtwork(saved, true);
        var next = saved with { Sound = ContentMode.OpenCiv2, Articles = ContentMode.Classic, Music = ContentMode.OpenCiv2, Game = ContentMode.Classic };
        await prefs.SelectArtwork(next, false);
        Check(prefs.Artwork == next, "temporary draft");
        var reload = new GraphicsPreferences(profile);
        reload.LoadArtwork();
        Check(reload.Artwork == saved, "only saved defaults on restart");
        prefs.Installed();
        Check(prefs.Artwork == saved, "one-game choice expires on installation");
        var source = DesktopBase.Parse(install);
        var none = DesktopBase.Parse("default");
        var directory = Directory.CreateDirectory(Path.Combine(install, "sound")).FullName;
        File.WriteAllBytes(Path.Combine(directory, "BigGun.WaV"), DesktopEditorChecks.EventWave());
        Directory.CreateDirectory(Path.Combine(directory, "HELISHOT.WAV"));
        var sound = DesktopBases.Capture(source, none, "TXT");
        Check(sound.Files.Count == 35 && sound.Files.Single(f => f.Key == "HELISHOT.WAV").Failed, "non-regular file blocks fallback");
        Check(sound.Files.Single(f => f.Key == "BIGGUN.WAV").Bytes!.Count > 0, "sound-only installation");
        Directory.Move(directory, directory + "-offline");
        var index = Path.Combine(install, "describe.txt");
        File.WriteAllText(index, "@@UNIT_INDEX\n0\n1\n-2\n@@A\nIsland chart\n@@B\n\n@END\n");
        File.WriteAllText(Path.Combine(install, "pedia.txt"), "@PEDIAUNITFACTS\n" + string.Concat(Enumerable.Repeat("^Installed eyes\n", 15)));
        var bases = DesktopBases.Capture(none, source, "TXT");
        Check(bases.Files.Count == 2, "only article files selected");
        File.WriteAllText(index, "@@UNIT_INDEX\n-3\n-2\n");
        var broken = DesktopBases.Capture(none, source, "TXT");
        Directory.Move(install, install + "-offline");
        reload.LoadArtwork();
        Check(reload.ArtworkDiagnostic.Contains("moved", StringComparison.Ordinal), "moved directory diagnosed");
        Check(!reload.Artwork.RequiresInstallation(), "moved directory disables every classic selection");
        await reload.SelectArtwork(new(), true);
        reload.LoadArtwork();
        Check(reload.Artwork == new ArtworkPreferences(), "forget clears choices");
        var original = ClassicGameplayResources.WithoutClassicFiles(home, new(home, home, home), "GAME", home, home);
        var game = original.WithBases(bases);
        var bytes = ClassicGameplayResourcesCodec.Encode(game);
        Check(bytes.AsSpan().IndexOf(System.Text.Encoding.Unicode.GetBytes(install)) < 0, "profile path leaked");
        var restored = ClassicGameplayResourcesCodec.Decode(bytes);
        var stock = ClassicRulesContent.Builtin.Rules.Definitions;
        var rules = stock with { Units = new(stock.Units.Select((u, i) => i == 0 ? u with { Abilities = new() { SeeTwo = true }, Attack = 19 } : u)) };
        var observer = new ClientIdentity(new(11), new(1), new(1), new(1), new(1));
        var context = new EncyclopediaContext(observer, rules, new([]), false, null, null, new([]));
        var book = DesktopEncyclopedia.Select(context, restored);
        EncyclopediaPage Read(EncyclopediaPages collection, int index) => collection.Prepare(collection.Link(EncyclopediaKind.Unit, index).TopicId!);
        var unit = Read(book, 0);
        Check(unit.Description!.Contains("Island chart", StringComparison.Ordinal) && unit.AuthoredFacts.Single().Contains("Installed eyes", StringComparison.Ordinal) && unit.Rows.Any(row => row.Value == "19"), "active unit facts with installed article");
        Check(string.IsNullOrWhiteSpace(Read(book, 1).Description), "empty article remains empty");
        var twins = rules with { Units = new(rules.Units.Select((u, i) => i <= 1 ? u with { Identity = new("foreign." + i, unit.Topic.Name) } : u)) };
        var other = DesktopEncyclopedia.Select(context with { Rules = twins }, restored);
        Check(Read(other, 0).Topic.Id != Read(other, 1).Topic.Id && Read(other, 0).Description!.Contains("does not match", StringComparison.Ordinal) && Read(other, 0).AuthoredFacts.Count == 0, "duplicate names cannot rebind incompatible subjects");
        try { _ = DesktopEncyclopedia.Select(context, original.WithBases(broken)); throw new InvalidOperationException("malformed index accepted"); }
        catch (ContentException) { }
        Check(DesktopBases.Effect(original.WithBases(sound), home, "HELISHOT.WAV")?.Count == 0, "invalid installed cue blocks substitution");
        Check(DesktopBases.Effect(original.WithBases(sound), home, "EXTRA1.WAV") == null, "missing cue eligible for matching free effect");
        Check(ReferenceEquals(ClassicContent.Builtin, DesktopPackageMedia.Capture(ClassicContent.Builtin, original.WithBases(sound))), "installed inputs not exported");
        Console.WriteLine("32 content combinations, installation requirements, migration, article compatibility and capture checks passed");
    }
}
