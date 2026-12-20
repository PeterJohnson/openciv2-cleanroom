using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

/// <summary>Actual F05/F06 ordinary desktop capsules with captured S04 media.
/// The caller supplies classic text data; only five allowlisted text files are copied.
/// WAVs and assertions are authored here, not original-game behavior observations.</summary>
internal static class DesktopOrdinaryReplayChecks
{
    internal static void Run(string content, string output, AssetAtlas atlas, PinnedFonts fonts, string? returnedMap)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Directory.CreateDirectory(output);
        var checks = new List<string>(); var provenance = new Dictionary<string, string>();
        StartupInputs(Path.GetFullPath(output)); checks.Add("frozen-startup-inputs");
        EncyclopediaInputs(Path.GetFullPath(output)); checks.Add("frozen-encyclopedia-inputs");
        var text = new Dictionary<string, byte[]>(); var sourceStorage = new ClassicStorage(content);
        foreach (string leaf in new[] { "RULES.TXT", "LABELS.TXT", "CITY.TXT", "CITYPREF.TXT", "GAME.TXT" })
        {
            using var input = sourceStorage.OpenReadStream(sourceStorage.Working, leaf, out string actual);
            if (input is null) { continue; }
            using var bytes = new MemoryStream(); input.CopyTo(bytes); text[leaf] = bytes.ToArray();
            provenance[actual] = Convert.ToHexStringLower(SHA256.HashData(text[leaf]));
        }
        foreach (bool custom in new[] { false, true })
            foreach (string kind in new[] { "generated", "loaded-home", "loaded-child", "loaded-outside", "setup-random", "setup-custom", "setup-premade" })
            {
                string tag = kind + "-" + custom;
                string root = Path.GetFullPath(Path.Combine(output, tag));
                if (Directory.Exists(root)) { Directory.Delete(root, true); }
                string home = Path.Combine(root, "source", "home"), saves = Path.Combine(root, "saves");
                string scenario = kind == "loaded-child" ? Path.Combine(home, "campaign")
                    : kind == "loaded-outside" ? Path.Combine(root, "source", "outside") : home;
                foreach (string directory in new[] { home, scenario }.Distinct())
                {
                    Directory.CreateDirectory(Path.Combine(directory, "SOUND"));
                    Directory.CreateDirectory(Path.Combine(directory, "VIDEO"));
                    File.WriteAllBytes(Path.Combine(directory, "VIDEO", "COUNCIL0.AVI"), [1, 2, 3]);
                    foreach (var (leaf, bytes) in text) { File.WriteAllBytes(Path.Combine(directory, leaf), bytes); }
                    File.WriteAllText(Path.Combine(directory, "DESCRIBE.TXT"), DesktopEncyclopediaFixture.Describe);
                    File.WriteAllText(Path.Combine(directory, "PEDIA.TXT"), DesktopEncyclopediaFixture.Pedia);
                }
                Directory.CreateDirectory(saves);
                string selected = Path.Combine(scenario, "initial.SAV");
                if (kind.StartsWith("loaded-", StringComparison.Ordinal))
                {
                    FoundationSuite.WithOrdinaryOwner((game, _) => Require(game.SaveClassic(selected, new ClassicStorage(scenario)) == CoreSaveStatus.Success, "prepare ordinary F06 fixture"));
                }
                byte[] before = Wave(129), first = Wave(130), second = Wave(140);
                string physical = Path.Combine(scenario, "SOUND", "helishot.wav"); File.WriteAllBytes(physical, before);
                GameplayBundle? rules = null; string? rulesPath = null;
                if (custom)
                {
                    var manifest = JsonNode.Parse(GameplayContent.BuiltinBytes("gameplay.json"))!;
                    manifest["id"] = "fixture.replay-media"; manifest["mode"] = "custom";
                    rulesPath = Path.Combine(home, "rules", "gameplay.json");
                    Directory.CreateDirectory(Path.GetDirectoryName(rulesPath)!);
                    byte[] manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest);
                    File.WriteAllBytes(rulesPath, manifestBytes);
                    rules = GameplayContent.Load(manifestBytes, path =>
                    {
                        string selectedRule = Path.Combine(home, "rules", path);
                        Directory.CreateDirectory(Path.GetDirectoryName(selectedRule)!);
                        byte[] bytes = GameplayContent.BuiltinBytes(path); File.WriteAllBytes(selectedRule, bytes);
                        return new(selectedRule, new(bytes));
                    });
                }
                string? mapPath = null;
                bool flat = kind == "setup-premade" && custom;
                short[] startX = Enumerable.Range(0, 21).Select(i => flat ? (short)(8 + 14 * (i % 7)) : (short)-1).ToArray();
                short[] startY = Enumerable.Range(0, 21).Select(i => flat ? (short)(8 + 12 * (i / 7)) : (short)-1).ToArray();
                var display = new SinglePlayerDesktopPresentation();
                ushort topology = (ushort)(flat ? 0x8000 : 0);
                if (kind == "setup-premade")
                {
                    mapPath = Path.Combine(home, "authored.MP");
                    File.WriteAllBytes(mapPath, ClassicFiles.EncodeRawMap(new(
                        new() { Width = 100, Height = 40, Area = 2000, Topology = topology, Seed = 24, CoarseWidth = 25, CoarseHeight = 10 },
                        new(startX), new(startY),
                        new(Enumerable.Repeat(new StoredTile { Terrain = OpenCiv2.Core.Terrain.Grassland }, 2000)), new([]))));
                }
                // Premade setup installs glaciers along the two polar rows.
                static bool FlatTerrain(RawMapFile map) => map.Tiles.Count == 2000 &&
                    map.Tiles.Select((tile, index) => tile.Terrain == (index is < 50 or >= 1950
                        ? OpenCiv2.Core.Terrain.Glacier : OpenCiv2.Core.Terrain.Grassland)).All(match => match);
                if (flat && returnedMap is not null)
                {
                    byte[] bytes = File.ReadAllBytes(returnedMap);
                    var map = ClassicFiles.DecodeRawMap(bytes);
                    topology = map.Header.Topology;
                    Require(topology != 0 && map.Header.Width == 100 && map.Header.Height == 40 && map.Header.Seed == 24
                        && map.StartX.SequenceEqual(startX) && map.StartY.SequenceEqual(startY)
                        && FlatTerrain(map), "returned map must match the authored flat fixture");
                    provenance[Path.GetFullPath(returnedMap)] = Convert.ToHexStringLower(SHA256.HashData(bytes));
                    File.WriteAllBytes(mapPath!, bytes);
                }
                using var recording = new DesktopReplaySegment(new string('b', 64));
                using var owner = kind == "generated"
                    ? recording.Start(new GeneratedGameOptions(1234, Size: 0, Difficulty: 0, Opponents: 2) { SelectedRules = rules }, home, saves, new())
                    : kind.StartsWith("setup-", StringComparison.Ordinal)
                    ? recording.StartSetup(new(home, 1234, kind == "setup-custom", MapPath: mapPath, GameplayPath: rulesPath),
                        saves, display, prompt => flat && prompt.Id is "map-pattern" or "map-starts"
                            ? Task.FromResult(new SetupReply(1, [], [])) : Reply(prompt), CancellationToken.None)!
                    : recording.StartLoaded(home, selected, saves, 1234, new(), rules);
                for (int i = 0; i < 10 && !owner.Game.NeedsInput && !owner.Game.Stopped; ++i)
                { Command(owner.Game, new(SinglePlayerSession.Advance, new([]))); }
                var enabled = owner.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
                Require(enabled.Accepted, "enable ordinary editor: " + enabled.Code);
                if (flat)
                {
                    string path = Path.Combine(root, "flat.MP");
                    using var painter = new MapPainter(atlas, fonts);
                    var screen = new SinglePlayerView(owner, display, painter, false,
                        chooseMapPath: () => Task.FromResult<string?>(path),
                        exportMap: selectedPath => owner.Game.ExportMap(selectedPath, new ClassicStorage(saves)));
                    var window = new Window { Width = 1100, Height = 950, Content = screen };
                    window.Show(); Dispatcher.UIThread.RunJobs();
                    var editor = screen.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                    editor.Open(display.Cursor);
                    ((ComboBox)editor.Controls["scope"]).SelectedIndex = 3;
                    editor.Controls["export-map"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    var exported = ClassicFiles.DecodeRawMap(File.ReadAllBytes(path));
                    Require(exported.Header.Topology == topology && exported.Header.Seed == 24
                        && FlatTerrain(exported)
                        && exported.StartX.SequenceEqual(startX) && exported.StartY.SequenceEqual(startY),
                        "desktop map export preserves the flat world, pattern and all 21 authored starts");
                    window.Close();
                }
                var events = owner.EventEditor!; var opening = events.Inspect()!;
                Require(events.Apply(new(EventWorldEditKind.Begin, opening.Revision)).Receipt.Accepted, "open ordinary event capture");
                var view = events.Inspect()!;
                var added = events.Apply(new(EventWorldEditKind.AddTrigger, view.Revision, view.Session, Trigger: new EventTriggerEdit.Turn(9999)));
                view = events.Inspect()!;
                Require(events.Apply(new(EventWorldEditKind.AddAction, view.Revision, view.Session, added.AddedEvent,
                    Action: new EventActionEdit.PlayWaveFile("HELISHOT"))).Receipt.Accepted, "declare original wave before sound replacement");
                view = events.Inspect()!;
                Require(events.Apply(new(EventWorldEditKind.Finish, view.Revision, view.Session)).Receipt.Accepted, "capture ordinary future media");
                var unit = owner.UnitRuleEditor!; var sound = owner.UnitSoundEditor!;
                Apply(UnitRuleEditKind.Begin);
                Apply(UnitRuleEditKind.Fields, unit.Inspect()!.Rows[29].Fields with
                { Role = 0, Domain = 1, Cost = 1, Holds = 0, Movement = 1, Range = 0, Attack = 2, Defense = 1, HitPoints = 1, Firepower = 1 });
                Apply(UnitRuleEditKind.Abilities, abilities: new(0, 0));
                Require(ClassicStorage.PathEqual(sound.Inspect(29)!.ScenarioDirectory.Replace('\\', '/'), scenario.Replace('\\', '/')),
                    "recording retains the real content directory");
                Replace(first);
                byte[] unitSheet = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), ClassicAssetPalette.Create()).EncodeBmp();
                File.WriteAllBytes(Path.Combine(scenario, "UNITS.BMP"), unitSheet);
                Import(42); Replace(second); Import(55);
                var genericUnit = unit.Inspect()!;
                ImportRule(new(RuleAssetParent.Unit, genericUnit.Revision, genericUnit.Session, 29), "UNITS", 55);
                Apply(UnitRuleEditKind.Cancel);
                ImportRules();
                string graphics = owner.Graphics!.Identity;
                Require(owner.Graphics.Family("UNITS")!.OpenFamily().Sprite(OpenCiv2.Base.ClassicAssetKind.Unit, 62).Pixel(0, 0) == 55,
                    "ordinary owners expose accepted graphics to presentation");
                Require(File.ReadAllBytes(Path.Combine(scenario, "UNITS.BMP")).SequenceEqual(unitSheet), "bulk import does not write a sheet");
                Require(File.ReadAllBytes(physical).SequenceEqual(second), "accepted sound replaces the real selected content file");
                Require(owner.Save() == CoreSaveStatus.Success, "ordinary recording saves its result");
                File.WriteAllText(Path.Combine(scenario, "DESCRIBE.TXT"), "changed after capture");
                byte[] expected = File.ReadAllBytes(owner.SavePath);
                owner.Dispose(); byte[] capsule = recording.Capture();
                File.WriteAllBytes(Path.Combine(root, "recording.oc2replay"), capsule);
                var (document, media) = ReadMedia(capsule);
                Require(document.Initialization.Profile == (kind == "generated" ? "desktop-generated/3"
                    : kind.StartsWith("setup-", StringComparison.Ordinal) ? "desktop-setup/3" : "desktop-loaded/3"), "media profile binds startup and resources");
                Require(media.Resources.CouncilVideos.Read(OpenCiv2.Core.CouncilEra.Early)!.File.Bytes.SequenceEqual(new byte[] { 1, 2, 3 }), "ordinary replay startup retains captured council movie bytes");
                Require(media.Publications.Length == 2, "ordinary capsule retains ordered sound publications");
                Require(media.Resources.Graphics.Families.Count == 0, "ordinary capsule keeps pre-import graphics separate from recorded publications");
                Require(media.Resources.Encyclopedia.IsCaptured
                    && media.Resources.Encyclopedia.Description(EncyclopediaKind.Advance, 0, true).Text == "Captured description\r\n"
                    && media.Resources.Encyclopedia.ImprovementFacts(1).Text == "Facility",
                    "ordinary startup modes retain first authored Civilopedia inputs independently of source changes");
                foreach (string path in media.Publications[0].Paths)
                { Require(media.Resources.ReadWave(path)!.SequenceEqual(before), "earlier audio inputs survive later replacements"); }
                Require(DesktopOrdinaryMediaCodec.Encode(DesktopOrdinaryMediaCodec.Decode(DesktopOrdinaryMediaCodec.Encode(media)))
                    .SequenceEqual(DesktopOrdinaryMediaCodec.Encode(media)), "ordinary media codec is canonical");
                Invalid(() => DesktopOrdinaryMediaCodec.Encode(media with
                { Publications = [new("uncaptured", new(["uncaptured"]))] }));
                var publication = media.Publications[0];
                Invalid(() => DesktopOrdinaryMediaCodec.Encode(media with
                { Publications = [publication with { Paths = new([publication.Destination, publication.Destination]) }] }));
                Invalid(() => DesktopOrdinaryMediaCodec.Encode(media with
                { Publications = [publication with { Paths = new([]) }] }));
                Directory.Delete(Path.Combine(root, "source"), true);
                string? replayedGraphics = null;
                byte[] actual = DesktopReplaySegment.Replay(capsule, graphicsCompleted: archive => replayedGraphics = archive.Identity);
                Require(expected.SequenceEqual(actual), "source-free replay reproduces exact saved output");
                Require(graphics == replayedGraphics, "source-free ordinary replay reproduces final accepted graphics");
                Require(!Directory.Exists(Path.Combine(root, "source")), "replay does not recreate recorded content paths");
                checks.Add(tag);

                void Apply(UnitRuleEditKind action, UnitRuleValues? fields = null, UnitRuleAbilityReply? abilities = null)
                {
                    var current = unit.Inspect()!;
                    var result = unit.Apply(new(action, current.Revision, action == UnitRuleEditKind.Begin ? 0 : current.Session,
                        action is UnitRuleEditKind.Fields or UnitRuleEditKind.Abilities ? 29 : 0, fields, Abilities: abilities));
                    Require(result.Receipt.Accepted, "ordinary unit draft: " + result.Receipt.Code);
                }
                void Replace(byte[] wave)
                {
                    var current = sound.Inspect(29)!;
                    Require(sound.Apply(new(current.Revision, current.Session, 29, UnitSoundSlot.Attack, new(wave))).Exported == true, "ordinary sound replacement");
                }
                void ImportRules()
                {
                    File.WriteAllBytes(Path.Combine(scenario, "ICONS.BMP"), unitSheet);
                    File.WriteAllBytes(Path.Combine(scenario, "TERRAIN1.BMP"), unitSheet);
                    File.WriteAllBytes(Path.Combine(scenario, "TERRAIN2.BMP"), unitSheet);
                    var advances = owner.RuleEditor!; var advance = advances.Inspect()!;
                    Require(advances.Apply(new(AdvanceRuleEditKind.Begin, advance.Revision)).Receipt.Accepted, "open replay technology assets");
                    advance = advances.Inspect()!;
                    ImportRule(new(RuleAssetParent.Advance, advance.Revision, advance.Session, 0), "ICONS", 42);
                    advance = advances.Inspect()!;
                    Require(advances.Apply(new(AdvanceRuleEditKind.Cancel, advance.Revision, advance.Session)).Receipt.Accepted, "retain technology assets after Cancel");
                    var improvements = owner.ImprovementEditor!; var improvement = improvements.Inspect()!;
                    Require(improvements.Apply(new(ImprovementRuleEditKind.Begin, improvement.Revision)).Receipt.Accepted, "open replay improvement assets");
                    improvement = improvements.Inspect()!;
                    ImportRule(new(RuleAssetParent.Improvement, improvement.Revision, improvement.Session, 1), "ICONS", 55);
                    improvement = improvements.Inspect()!;
                    Require(improvements.Apply(new(ImprovementRuleEditKind.Cancel, improvement.Revision, improvement.Session)).Receipt.Accepted, "retain improvement assets after Cancel");
                    var terrains = owner.TerrainRuleEditor!; var terrain = terrains.Inspect()!;
                    Require(terrains.Apply(new(TerrainRuleEditKind.Begin, terrain.Revision)).Receipt.Accepted, "open replay terrain assets");
                    terrain = terrains.Inspect()!;
                    ImportRule(new(RuleAssetParent.Terrain, terrain.Revision, terrain.Session, 0), "TERRAIN1", 42);
                    terrain = terrains.Inspect()!;
                    ImportRule(new(RuleAssetParent.Terrain, terrain.Revision, terrain.Session, 0, RuleAssetAction.River), "TERRAIN2", 55);
                    terrain = terrains.Inspect()!;
                    Require(terrains.Apply(new(TerrainRuleEditKind.Cancel, terrain.Revision, terrain.Session)).Receipt.Accepted, "retain terrain assets after Cancel");
                    Require(owner.Graphics!.Family("ICONS")!.OpenFamily().Sprite(OpenCiv2.Base.ClassicAssetKind.Building, 0).Pixel(0, 0) == 55
                        && owner.Graphics.Family("TERRAIN1")!.OpenFamily().Sprite(OpenCiv2.Base.ClassicAssetKind.Terrain, 0).Pixel(0, 0) == 42
                        && owner.Graphics.Family("TERRAIN2")!.OpenFamily().Sprite(OpenCiv2.Base.ClassicAssetKind.TerrainOverlay, 0).Pixel(0, 0) == 55,
                        "ordinary startup owners publish multiple rule-linked sheets");
                }
                void ImportRule(RuleAssetRequest request, string sheet, byte color)
                {
                    byte[] image = new ClassicAssetSheet(Enumerable.Repeat(color, 640 * 480).ToArray(), ClassicAssetPalette.Create()).EncodeBmp();
                    Require(owner.RuleAssetImporter!.Apply(new(request, "chosen\\" + sheet + ".BMP", new(image), true)).Receipt.Accepted, "ordinary generic asset import");
                }
                void Import(byte color)
                {
                    var assets = owner.UnitAssetImporter!;
                    var current = assets.Inspect(29)!.Request;
                    byte[] image = new ClassicAssetSheet(Enumerable.Repeat(color, 640 * 480).ToArray(), ClassicAssetPalette.Create()).EncodeBmp();
                    Require(assets.Apply(new(current.Revision, current.Session, 29, "chosen\\UNITS.BMP", new(image), true)).Imported == 63, "ordinary graphics import");
                }
            }
        File.WriteAllText(Path.Combine(output, "ordinary-replay.json"), JsonSerializer.Serialize(new { passed = true, checks, provenance }));
        File.WriteAllText(Path.Combine(output, "ordinary-replay.identity.json"), ApplicationIdentity.Read(typeof(DesktopOrdinaryReplayChecks).Assembly,
            typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly, typeof(ClassicStorage).Assembly, typeof(ClassicGameplayResources).Assembly));
    }
    private static void StartupInputs(string output)
    {
        string home = Path.Combine(output, "absent-home"), source = Path.Combine(home, "campaign");
        var bytes = new Dictionary<string, byte[]> { ["content/RULES.TXT"] = [65], ["save/source"] = [1, 2, 3] };
        var startup = new DesktopReplayStartup(home, source, "test.SAV", bytes);
        bytes["save/source"][0] = 99; bytes.Clear();
        Require(startup.Exists(home.ToUpperInvariant(), ".\\rules.txt"), "startup resolves frozen ASCII case and path aliases");
        Require(!startup.Exists(home, "absent.txt") && startup.Read(Path.Combine(source, "absent.SAV")) is null,
            "unknown startup input stays absent");
        startup.ChangeDirectory(source);
        using var input = startup.Read("TEST.sav")!;
        Require(input.Item(2).Prefix.SequenceEqual(new byte[] { 1, 2 }) && input.Byte() == 3 && input.Byte() is null,
            "selected input owns its bytes and cursor");
        using var again = startup.Read("test.SAV")!;
        Require(again.Byte() == 1, "selected input can be reopened independently");
        Invalid(() => startup.ChangeDirectory(output));
        Invalid(() => new DesktopReplayStartup("relative", source, null, bytes));
        Require(!Directory.Exists(home), "frozen startup does not materialize semantic directories");
    }
    private static void EncyclopediaInputs(string output)
    {
        string home = Path.Combine(output, "encyclopedia-inputs");
        Directory.CreateDirectory(home);
        File.WriteAllText(Path.Combine(home, "DESCRIBE.TXT"), DesktopEncyclopediaFixture.Describe);
        File.WriteAllText(Path.Combine(home, "PEDIA.TXT"), DesktopEncyclopediaFixture.Pedia);
        var startup = new DesktopReplayStartup(home, home, null, new Dictionary<string, byte[]>());
        using var content = startup.CreateContent(new(home), new(home, home, home), "GAME", new(), home, home, () => home);
        var extended = content.Resources.CaptureAdditionalWaves([], Path.Combine(home, "future"));
        content.PublishResources(extended);
        var rewritten = new ClassicTextSnapshot(new(extended.Text.Resources.Select(r => r with
        { Bytes = new([99]), ResolvedPath = r.ResolvedPath.Length == 0 ? "late/present" : r.ResolvedPath })));
        content.PublishResources(new(extended.Working, extended.Context, extended.ScenarioDirectory, extended.MediaHome, rewritten, extended.Waves));
        string hash = new('0', 64);
        var tape = new SinglePlayerReplayTape(hash, hash, new(1, 1, 1, 1, 1, 1, hash, hash, hash, true, true, false, 0), new([]));
        var saved = DesktopOrdinaryMediaCodec.Decode(startup.CaptureMedia(tape));
        Require(ClassicTextSnapshotCodec.Encode(saved.Resources.Text).SequenceEqual(ClassicTextSnapshotCodec.Encode(extended.Text)),
            "ordinary recording retains first text bytes/absences and newly selected scenario inputs");
        Directory.Delete(home, true);
        Require(saved.Resources.Encyclopedia.Description(EncyclopediaKind.Advance, 0, false).Text == "Captured description\r\n",
            "ordinary recorded Civilopedia inputs remain readable after source removal");
    }
    private static void Invalid(Action action)
    {
        try { action(); } catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Malformed ordinary replay input was accepted");
    }
    private static Task<SetupReply> Reply(SetupPrompt prompt)
    {
        int choice = prompt.Id switch
        {
            "size" or "difficulty" or "rules" or "gender" or "map-pattern" or "map-starts" => 0,
            "opponents" => 4,
            _ => prompt.Options.Any(o => o.Id == prompt.Selected) ? prompt.Selected : prompt.Options.FirstOrDefault()?.Id ?? 0
        };
        return Task.FromResult(new SetupReply(choice, (prompt.Fields ?? []).ToDictionary(f => f.Id, f => f.Value),
            (prompt.Checks ?? []).ToDictionary(c => c.Id, c => c.Id == "custom" || c.Value)));
    }
    private static (SinglePlayerReplayDocument, DesktopOrdinaryMedia) ReadMedia(byte[] capsule)
    {
        int length = BinaryPrimitives.ReadInt32LittleEndian(capsule.AsSpan(8));
        var document = SinglePlayerReplayCodec.Decode(capsule.AsSpan(12, length)); int offset = 12 + length;
        foreach (var file in document.Initialization.Files.OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            if (file.Name == "media/ordinary") { return (document, DesktopOrdinaryMediaCodec.Decode(capsule.AsSpan(offset, checked((int)file.Length)))); }
            offset += checked((int)file.Length);
        }
        throw new InvalidDataException("Missing ordinary media");
    }
    private static byte[] Wave(byte sample)
    {
        var w = new ByteWriter(); w.Append("RIFF"u8); w.U32(38); w.Append("WAVEfmt "u8); w.U32(16);
        w.U16(1); w.U16(1); w.U32(8000); w.U32(8000); w.U16(1); w.U16(8);
        w.Append("data"u8); w.U32(2); w.Append([128, sample]); return w.ToArray();
    }
    internal static void Command(SinglePlayerGame game, CommandRequest request)
    {
        var result = game.Player.Submit(request);
        for (int i = 0; i < 100000 && !result.Status.Terminal(); ++i)
        {
            if (result.Interaction is { } ask)
            {
                int choice = ask.Spec.TextInput?.SubmitChoice ?? ask.Spec.DefaultChoice ?? ask.Spec.Choices[0];
                if (ask.Spec.TextInput is { } text) { game.Player.Reply(ask.Id, choice, text.InitialText); }
                else { game.Player.Reply(ask.Id, choice); }
            }
            game.AdvanceOne(); result = game.Player.Result(result.Correlation.Command)!;
        }
        Require(result.Status == CommandStatus.Completed, "ordinary replay command: " + result.Code);
    }
    private static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }
}
