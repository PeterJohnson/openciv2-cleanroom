using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using Xunit;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Base.Tests;

/// <summary>F03/C01/V06/W06/S02 future resource consumers through inert native captures.
/// All content is authored here; no original-game observation or playback claim.</summary>
public sealed partial class ClassicGameplayResourcesTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "oc2-gameplay-resources-" + Guid.NewGuid().ToString("N"));
    private string Home => Path.Combine(root, "home");
    private string Scenario => Path.Combine(root, "scenario");
    private TextDirectories Directories => new(root, Scenario, Home, "FRE");
    private const string Spy = "@SPYOPTIONS\r\nEmbassy\r\nInvestigate\r\nSteal\r\nSabotage\r\nPoison\r\nDevice\r\nIncite\r\n";
    private const string Revolt = "@DISSIDENTOPTIONS\nStay\nNormal\nRisk\nDouble\n";
    public ClassicGameplayResourcesTests()
    {
        Directory.CreateDirectory(Home); Directory.CreateDirectory(Scenario);
        Put("home/CITY.FRE", "@Romans\nHome city\n@STOP\n@BARBARIANS\n1\nPay the ransom\n");
        Put("scenario/CITY.FRE", "@Romans\nScenario city\n@STOP\n");
        Put("home/CITYPREF.TXT", "@NODEFEND\n@AUTOBUILD\nUnknown improvement\n");
        Put("scenario/OPTIONS.FRE", Spy);
        Put("home/OPTIONS.FRE", Revolt);
    }
    private void Put(string path, string text) => File.WriteAllBytes(Path.Combine(root, path), Encoding.Latin1.GetBytes(text));
    public void Dispose() { if (Directory.Exists(root)) { Directory.Delete(root, true); } }
    private ClassicGameplayResources Capture(EventCollection? events = null, string mission = "OPTIONS") =>
        ClassicGameplayResources.Capture(new(root), Directories, mission, events ?? new(), Scenario, Home);
    private static ClassicReader Reader(ClassicGameplayResources resources) => new(new(), resources.Context.Directories(), new(resources.Open), TextCase.Ascii);

    [Fact]
    public void Unselected_classic_files_stay_absent_even_when_present_on_disk()
    {
        var empty = ClassicGameplayResources.WithoutClassicFiles(root, Directories, "OPTIONS", Scenario, Home);
        Assert.NotEmpty(empty.Text.Resources);
        Assert.All(empty.Text.Resources, r => Assert.Null(r.Bytes));
        Assert.All(empty.Waves, r => Assert.Null(r.Bytes));
        Assert.True(empty.CouncilVideos.IsCaptured);
        Assert.All(empty.CouncilVideos.Movies, m => Assert.Null(m.Bytes));
        Assert.Null(ClassicCityMissionOptions.Read(Reader(empty), "OPTIONS", "spy"));
        var image = ClassicGameplayResourcesCodec.Encode(empty);
        Directory.Delete(root, true);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.Null(ClassicCityMissionOptions.Read(Reader(restored), "OPTIONS", "spy"));
        Assert.Throws<InvalidDataException>(() => restored.Open(Home, "NOT-SELECTED.TXT"));
    }

    [Fact]
    public void Unvisited_gameplay_text_survives_source_removal_with_section_and_language_fallbacks()
    {
        var directories = Directories;
        var captured = ClassicGameplayResources.Capture(new(root), directories, "OPTIONS", new(), Scenario, Home);
        Assert.Equal((root, Scenario, Home, "FRE"), (directories.Working, directories.Search, directories.Home, directories.Extension));
        Assert.Equal(32, captured.Text.Resources.Count);
        foreach (string directory in new[] { Scenario, Home })
        {
            foreach (string file in new[] { "HELP.FRE", "HERALD.FRE" })
            { Assert.Contains(captured.Text.Resources, r => r.Directory == directory && r.Name == file && r.Bytes is null); }
        }
        Assert.Contains(captured.Text.Resources, r => r.Directory == Scenario && r.Name == "CITYPREF.TXT" && r.Bytes is null);
        byte[] bytes = ClassicGameplayResourcesCodec.Encode(captured);
        var saved = ClassicGameplayResourcesCodec.Decode(bytes);
        Assert.Equal(bytes, ClassicGameplayResourcesCodec.Encode(saved)); Array.Fill(bytes, (byte)0);
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var process = new ProcessContext(); var world = new GameState(process); world.Map.Allocate(new(8, 8));
        var content = new ClassicGameplayContent(new(), saved.Context.Directories(), new(saved.Open), TextCase.Ascii)
            .Load(process.Rules, new(), new(), GameplayContent.Builtin.Values, new(world.Map), new Media(saved),
                lines => lines, "Food", " (Spy)", saved.Context.MissionFilename);
        Assert.Equal("Scenario city", content.Names.Select("Romans", 1).Text);
        Assert.Equal(1, content.CityPreferences.NoDefend);
        Assert.Equal("Embassy", content.MissionOptions()!.Embassy);
        Assert.Equal("Stay", content.RevoltOptions()!.Cancel);
        Assert.Equal(new BarbarianRansomText(true, "Pay the ransom"), new ClassicRansomText(Reader(saved)).Read(new(0, 0)));
        Assert.Throws<InvalidDataException>(() => saved.Open(Scenario, "NOT-CAPTURED.FRE"));
    }
    [Fact]
    public void Missing_resources_remain_missing_and_explicit_mission_extensions_are_preserved()
    {
        var missing = Capture(mission: "CUSTOM.TXT");
        Put("home/CUSTOM.TXT", Spy + Revolt);
        Assert.Null(ClassicCityMissionOptions.Read(Reader(missing), "CUSTOM.TXT", "spy"));
        var present = Capture(mission: "CUSTOM.TXT");
        Put("home/CUSTOM.TXT", "@SPYOPTIONS\nchanged\n");
        Assert.Equal("Embassy", ClassicCityMissionOptions.Read(Reader(present), "CUSTOM.TXT", "spy")!.Embassy);
        Assert.Contains(present.Text.Resources, r => r.Name == "CUSTOM.TXT");
        Assert.DoesNotContain(present.Text.Resources, r => r.Name == "CUSTOM.TXT.FRE");
    }
    private static EventCollection Events(params string[] names)
    {
        var events = new EventCollection();
        foreach (string name in names)
        {
            var entry = events.Append(); entry.Values.Actions.PlayWaveFile = true;
            entry.SetString(ScenarioPresentationActions.WaveNameField, new(name));
        }
        return events;
    }
    private sealed class Media(ClassicGameplayResources resources) : IScenarioMedia
    {
        public List<byte[]> Played { get; } = [];
        public string ScenarioDirectory => resources.ScenarioDirectory;
        public string HomeDirectory => resources.MediaHome;
        public bool WaveExists(string path) => resources.WaveExists(path);
        public void PlayWave(string path) => Played.Add(resources.ReadWave(path)!.ToArray());
        public int CdTrackCount() => 0;
        public void CloseCd() { }
        public void PlayCdTrack(int track, bool forced) => throw new InvalidOperationException();
    }
    [Fact]
    public void Future_scenario_sound_uses_captured_fallback_and_absence_without_disk_access()
    {
        Directory.CreateDirectory(Path.Combine(Home, "Sound"));
        Directory.CreateDirectory(Path.Combine(Scenario, "SOUND"));
        File.WriteAllBytes(Path.Combine(Home, "Sound", "Future.WaV"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(Home, "Sound", "priority.wav"), [9]);
        File.WriteAllBytes(Path.Combine(Scenario, "SOUND", "priority.wav"), [4, 5]);
        File.WriteAllBytes(Path.Combine(Scenario, "SOUND", "empty.wav"), []);
        var events = Events("FUTURE.WAV", "missing.wav", "priority.wav", "empty.wav", "FUTURE.WAV");
        var saved = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(Capture(events)));
        Assert.Equal(8, saved.Waves.Count); saved.ValidateEvents(events);
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var world = new GameState(new()); world.Globals.GameOptions.Sound = true;
        var media = new Media(saved); var actions = new ScenarioPresentationActions(world, media, lines => lines, () => { });
        Assert.Equal(1, actions.Wave(events.At(0)));
        Assert.Equal(1, actions.Wave(events.At(1)));
        Assert.Equal(new byte[] { 1, 2, 3 }, Assert.Single(media.Played));
        Assert.Equal(1, actions.Wave(events.At(2))); Assert.Equal(new byte[] { 4, 5 }, media.Played[1]);
        Assert.Equal(1, actions.Wave(events.At(3))); Assert.Empty(media.Played[2]);
        Assert.Equal(3, media.Played.Count);
        Assert.Throws<InvalidDataException>(() => saved.ValidateEvents(Events("undeclared.wav")));
        Assert.Throws<InvalidDataException>(() => saved.WaveExists("undeclared.wav"));
    }
    [Fact]
    public void Editor_capture_adds_future_waves_without_rereading_prior_resources()
    {
        Directory.CreateDirectory(Path.Combine(Home, "SOUND"));
        Directory.CreateDirectory(Path.Combine(Scenario, "SOUND"));
        File.WriteAllBytes(Path.Combine(Home, "SOUND", "OLD.WAV"), [1, 2]);
        var before = Capture(Events("OLD.WAV", "MISSING.WAV"));
        File.WriteAllBytes(Path.Combine(Home, "SOUND", "OLD.WAV"), [9]);
        File.WriteAllBytes(Path.Combine(Home, "SOUND", "MISSING.WAV"), [9]);
        File.WriteAllBytes(Path.Combine(Home, "SOUND", "NEW.WAV"), [3, 4]);
        File.WriteAllBytes(Path.Combine(Scenario, "SOUND", "NEW.WAV"), [5, 6]);
        var after = before.CaptureAdditionalWaves(["NEW.WAV", "NEW.WAV", "OLD.WAV"]);
        Assert.Same(before.Text, after.Text);
        Assert.Equal(before.Waves.Count + 2, after.Waves.Count);
        Assert.Throws<InvalidDataException>(() => before.ReadWave(Home + "\\SOUND\\NEW.WAV"));
        Assert.Equal(new byte[] { 1, 2 }, after.ReadWave(Home + "\\SOUND\\OLD.WAV")!.ToArray());
        Assert.Null(after.ReadWave(Home + "\\SOUND\\MISSING.WAV"));
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var saved = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(after));
        Assert.Equal(new byte[] { 5, 6 }, saved.ReadWave(Scenario + "\\SOUND\\NEW.WAV")!.ToArray());
        Assert.Equal(new byte[] { 3, 4 }, saved.ReadWave(Home + "\\SOUND\\NEW.WAV")!.ToArray());
        // S03 deletion retains the filename but disables its consumer. No missing archive
        // declaration is needed when a new action is added and deleted before Finish.
        var dormant = Events("NEVER.WAV"); dormant.At(0).Values.Actions.PlayWaveFile = false;
        saved.ValidateEvents(dormant);
    }
    [Fact]
    public void Scenario_directory_rebase_retains_home_fallback_and_prior_replay_paths()
    {
        Directory.CreateDirectory(Path.Combine(Home, "SOUND"));
        File.WriteAllBytes(Path.Combine(Home, "SOUND", "HOME.WAV"), [1, 2]);
        var before = Capture(Events("HOME.WAV"));
        string next = Home + "\\SCENARIO\\NEW";
        var after = before.CaptureAdditionalWaves(["HOME.WAV"], next);
        Assert.Equal(next, after.ScenarioDirectory); Assert.Equal(Home, after.MediaHome);
        Assert.Equal(Scenario, before.ScenarioDirectory);
        Assert.Equal(before.Text.Resources, after.Text.Resources.Where(r => r.Directory != next));
        Assert.Equal(before.Text.Resources.Count + 2, after.Text.Resources.Count);
        Assert.False(after.Encyclopedia.ScenarioDescribePresent); Assert.False(after.Encyclopedia.ScenarioPediaPresent);
        Assert.Equal(before.Waves.Count + 1, after.Waves.Count);
        Assert.Null(after.ReadWave(next + "\\SOUND\\HOME.WAV"));
        Assert.Equal(new byte[] { 1, 2 }, after.ReadWave(Home + "\\SOUND\\HOME.WAV")!.ToArray());
        Assert.Null(after.ReadWave(Scenario + "\\SOUND\\HOME.WAV"));
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var restored = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(after));
        Assert.Equal(next, restored.ScenarioDirectory); restored.ValidateEvents(Events("HOME.WAV"));
        Assert.Equal(next + "2", restored.CaptureAdditionalWaves([], next + "2").ScenarioDirectory);
    }
    [Fact]
    public void Sound_replacement_preflights_aliases_and_retains_cold_bytes_without_touching_other_files()
    {
        Directory.CreateDirectory(Path.Combine(Home, "SOUND"));
        Directory.CreateDirectory(Path.Combine(Scenario, "sound"));
        File.WriteAllBytes(Path.Combine(Home, "SOUND", "FIRE---.WAV"), [9]);
        File.WriteAllBytes(Path.Combine(Scenario, "sound", "OTHER.WAV"), [8]);
        var before = Capture(Events("FIRE---.WAV", "fire---.wav", "OTHER.WAV"));
        string destination = Scenario + "\\SOUND\\FIRE---.WAV";
        var storage = new ClassicStorage(root);
        var prepared = before.PrepareWaveReplacement(storage, destination, new([3, 4]));
        Assert.Equal(2, prepared.Paths.Count);
        Assert.Null(before.ReadWave(destination));
        Assert.False(File.Exists(Path.Combine(Scenario, "sound", "FIRE---.WAV")));
        Assert.Equal(new byte[] { 9 }, prepared.Resources.ReadWave(Home + "\\SOUND\\FIRE---.WAV")!.ToArray());
        Assert.Equal(new byte[] { 8 }, prepared.Resources.ReadWave(Scenario + "\\SOUND\\OTHER.WAV")!.ToArray());
        storage.ReplaceAll(destination, [3, 4]);
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var saved = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(prepared.Resources));
        foreach (string path in prepared.Paths) { Assert.Equal(new byte[] { 3, 4 }, saved.ReadWave(path)!.ToArray()); }
    }

    [Fact]
    public void Sound_replacement_tracks_directory_and_leaf_link_chains_by_replaced_entry()
    {
        if (OperatingSystem.IsWindows()) { return; } // Windows link creation requires separate host privileges.
        Directory.CreateDirectory(Path.Combine(Scenario, "SOUND"));
        Directory.CreateDirectory(Path.Combine(Scenario, "deep"));
        Directory.CreateSymbolicLink(Path.Combine(Home, "alias"), Path.Combine(Scenario, "deep"));
        string target = Path.Combine(Scenario, "SOUND", "FIRE---.WAV"); File.WriteAllBytes(target, [1]);
        string link = Path.Combine(Home, "linked.wav"), chain = Path.Combine(Home, "chain.wav");
        File.CreateSymbolicLink(link, target); File.CreateSymbolicLink(chain, link);
        string directoryAlias = Home + "\\alias\\..\\SOUND\\fire---.wav";
        var template = Capture();
        var before = new ClassicGameplayResources(template.Working, template.Context, Scenario, Home, template.Text,
            new(new[] { target, link, chain, directoryAlias }.Select(path => new ClassicGameplayWave(path, new([1])))));
        var storage = new ClassicStorage(root);
        var targetEdit = before.PrepareWaveReplacement(storage, target, new([2]));
        Assert.Equal(4, targetEdit.Paths.Count);
        storage.ReplaceAll(target, [2]);
        foreach (string path in targetEdit.Paths) { Assert.Equal(new byte[] { 2 }, storage.ReadAll(path)); }
        var linkEdit = targetEdit.Resources.PrepareWaveReplacement(storage, link, new([3]));
        Assert.Equal(new[] { chain, link }.Order(StringComparer.Ordinal), linkEdit.Paths);
        storage.ReplaceAll(link, [3]);
        Assert.Equal(new byte[] { 3 }, storage.ReadAll(chain));
        Assert.Equal(new byte[] { 2 }, storage.ReadAll(target));
        Assert.Equal(new byte[] { 2 }, linkEdit.Resources.ReadWave(directoryAlias)!.ToArray());
    }

    [Fact]
    public void Sound_replacement_rejects_resource_limits_before_native_publication()
    {
        Directory.CreateDirectory(Path.Combine(Scenario, "SOUND"));
        string target = Path.Combine(Scenario, "SOUND", "FIRE---.WAV"); File.WriteAllBytes(target, [1]);
        var before = Capture(Events("FIRE---.WAV", "fire---.wav", "OTHER.WAV"));
        var storage = new ClassicStorage(root);
        var full = new ClassicGameplayResources(before.Working, before.Context, Scenario, Home, before.Text,
            new(Enumerable.Range(0, 128).Select(i => new ClassicGameplayWave("missing" + i, null))));
        Assert.Throws<InvalidDataException>(() => full.PrepareWaveReplacement(storage, target, new([2])));
        var large = new OwnedList<byte>(new byte[ClassicGameplayResourcesCodec.MaximumWaveBytes / 2]);
        // Use a third spelling even where native and classic separators coincide.
        string alias = Path.Combine(Scenario, "SOUND", "Fire---.Wav");
        Assert.Throws<InvalidDataException>(() => before.PrepareWaveReplacement(storage, alias, large));
        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(target));
        Assert.Equal(new byte[] { 1 }, before.ReadWave(Scenario + "\\SOUND\\FIRE---.WAV")!.ToArray());
    }

    [Fact]
    public void Rejected_editor_capture_preserves_the_original_archive()
    {
        var before = Capture(); byte[] bytes = ClassicGameplayResourcesCodec.Encode(before);
        Directory.CreateDirectory(Path.Combine(Home, "SOUND"));
        using (var file = File.Create(Path.Combine(Home, "SOUND", "HUGE.WAV")))
        { file.SetLength(ClassicGameplayResourcesCodec.MaximumWaveBytes + 1L); }
        Assert.Throws<InvalidDataException>(() => before.CaptureAdditionalWaves(["FIRST.WAV", "HUGE.WAV"]));
        Assert.Throws<InvalidDataException>(() => before.CaptureAdditionalWaves(Enumerable.Range(0, 65).Select(i => "W" + i)));
        Assert.Equal(bytes, ClassicGameplayResourcesCodec.Encode(before));
    }
    [Fact]
    public void Resource_limits_fail_before_a_continuation_can_be_exported()
    {
        Assert.Throws<InvalidDataException>(() => Capture(Events(Enumerable.Range(0, 65).Select(i => "wave" + i).ToArray())));
        Directory.CreateDirectory(Path.Combine(Home, "SOUND"));
        using (var file = File.Create(Path.Combine(Home, "SOUND", "huge.wav")))
        { file.SetLength(ClassicGameplayResourcesCodec.MaximumWaveBytes + 1L); }
        Assert.Throws<InvalidDataException>(() => Capture(Events("huge.wav")));
        using (var file = File.Create(Path.Combine(Home, "OPTIONS.FRE")))
        { file.SetLength(ClassicTextSnapshotCodec.MaximumFileBytes + 1L); }
        Assert.Throws<InvalidOperationException>(() => Capture());
    }
    [Fact]
    public void Admission_rejects_incomplete_context_and_duplicate_waves()
    {
        var saved = Capture(Events("wave.wav"));
        Assert.Throws<InvalidDataException>(() => new ClassicGameplayResources(saved.Working, saved.Context, Scenario, Home,
            new(new(saved.Text.Resources.Where(r => r.Name != "OPTIONS.FRE"))), saved.Waves));
        Assert.Throws<InvalidDataException>(() => new ClassicGameplayResources(saved.Working + "other", saved.Context, Scenario, Home,
            saved.Text, saved.Waves));
        Assert.Throws<InvalidDataException>(() => new ClassicGameplayResources(saved.Working, saved.Context, Scenario, Home,
            saved.Text, new([saved.Waves[0], saved.Waves[0]])));
        Assert.Throws<InvalidDataException>(() => new ClassicGameplayResources(saved.Working, saved.Context with { Extension = "bad\0" }, Scenario, Home,
            saved.Text, saved.Waves));
    }
    [Fact]
    public void Envelope_rejects_corruption_truncation_unbounded_strings_and_noncanonical_wave_order()
    {
        var saved = Capture(Events("b.wav", "a.wav"));
        byte[] bytes = ClassicGameplayResourcesCodec.Encode(saved);
        foreach (int length in new[] { 0, 7, 40, bytes.Length - 1 })
        { Assert.Throws<InvalidDataException>(() => ClassicGameplayResourcesCodec.Decode(bytes.AsSpan(0, length))); }
        byte[] corrupt = (byte[])bytes.Clone(); corrupt[^1] ^= 1;
        Assert.Throws<InvalidDataException>(() => ClassicGameplayResourcesCodec.Decode(corrupt));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8), int.MaxValue));
        int offset = 8;
        for (int i = 0; i < 8; ++i) { offset += 4 + 2 * BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset)); }
        int textLength = offset;
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(textLength), -1));
        offset += 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset));
        int waveCount = offset;
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(waveCount), 129));
        offset += 4;
        int firstPath = offset;
        Reject(b => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(firstPath + 4), '\uffff'));
        int firstLength = offset + 4 + 2 * BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(firstLength), -2));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(firstLength), int.MaxValue));
        void Reject(Action<byte[]> change)
        {
            byte[] bad = (byte[])bytes.Clone(); change(bad);
            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Assert.Throws<InvalidDataException>(() => ClassicGameplayResourcesCodec.Decode(bad));
        }
    }

    [Fact]
    public void Accepted_graphics_survive_resource_updates_and_source_free_restoration()
    {
        var capturedInputs = Capture();
        var before = new ClassicGameplayResources(capturedInputs.Working, capturedInputs.Context, Scenario, Home, capturedInputs.Text, capturedInputs.Waves);
        byte[] legacy = ClassicGameplayResourcesCodec.Encode(before);
        Assert.True(legacy.AsSpan().StartsWith("OC2GRC01"u8));
        var sheet = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), new uint[256]);
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Unit, sheet);
        family.ReplaceUnitMarker(63, new(47, 14)); family.Replace(ClassicAssetKind.Unit, 62, new(2, 1, 9, [254, 0]));
        var graphics = new ClassicAssetArchive([new(family, new uint[256], new(1, 1, 7, [9]))]);
        var captured = before.WithGraphics(graphics); byte[] bytes = ClassicGameplayResourcesCodec.Encode(captured);
        Assert.True(bytes.AsSpan().StartsWith("OC2GRC02"u8));
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var restored = ClassicGameplayResourcesCodec.Decode(bytes);
        Assert.Equal(bytes, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.Equal(graphics.Identity, restored.Graphics.Identity);
        Assert.Equal(new ArtPoint(47, 14), restored.Graphics.Family("UNITS")!.OpenFamily().UnitMarker(63));
        Assert.Equal((byte)254, restored.Graphics.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 62).Pixel(0, 0));
        Assert.Empty(ClassicGameplayResourcesCodec.Decode(legacy).Graphics.Families);
        var shifted = restored.CaptureAdditionalWaves([], Path.Combine(root, "other"));
        Assert.Same(restored.Graphics, shifted.Graphics);
        Assert.Equal(graphics.Identity, shifted.Graphics.Identity);
        var additional = shifted.CaptureAdditionalWaves(["missing"]);
        Assert.Equal(graphics.Identity, additional.Graphics.Identity);
        var replaced = additional.PrepareWaveReplacement(new(root), Path.Combine(root, "new.wav"), new([1, 2]));
        Assert.Equal(graphics.Identity, replaced.Resources.Graphics.Identity);
        Assert.Equal(legacy, ClassicGameplayResourcesCodec.Encode(before));
    }

    [Fact]
    public void Resource_envelope_rejects_noncanonical_empty_and_corrupt_graphics()
    {
        var capturedInputs = Capture();
        byte[] legacy = ClassicGameplayResourcesCodec.Encode(new(capturedInputs.Working, capturedInputs.Context, Scenario, Home, capturedInputs.Text, capturedInputs.Waves));
        byte[] art = ClassicAssetArchiveCodec.Encode(ClassicAssetArchive.Empty);
        byte[] bytes = new byte[legacy.Length + 4 + art.Length];
        legacy.AsSpan(0, legacy.Length - 32).CopyTo(bytes); "OC2GRC02"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(legacy.Length - 32), art.Length);
        art.CopyTo(bytes, legacy.Length - 28);
        SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
        Assert.Throws<InvalidDataException>(() => ClassicGameplayResourcesCodec.Decode(bytes));
        bytes[legacy.Length - 28] ^= 1;
        SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
        Assert.Throws<InvalidDataException>(() => ClassicGameplayResourcesCodec.Decode(bytes));
    }
}
