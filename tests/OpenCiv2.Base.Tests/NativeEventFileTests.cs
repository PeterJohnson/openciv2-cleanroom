using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

/// <summary>S03 §12 / X01: real local files, backup rotation and coherent failed output.</summary>
public sealed class NativeEventFileTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "oc2-event-file-" + Guid.NewGuid().ToString("N"));
    private readonly EventCollection events = new();
    private readonly string[] names = Enumerable.Range(0, 8).Select(i => "Civ" + i).ToArray();
    public NativeEventFileTests()
    {
        Directory.CreateDirectory(root);
        events.Append().Values.Trigger = EventTrigger.ScenarioLoaded;
    }
    public void Dispose() => Directory.Delete(root, true);
    private string PathFor(string name) => Path.Combine(root, name);
    private void NoStaging() => Assert.Empty(Directory.GetFiles(root, "*.oc2-tmp-*"));

    [Fact]
    public void Fresh_export_discards_stale_backup_and_preserves_working_directory()
    {
        File.WriteAllBytes(PathFor("events.bak"), [1, 2, 3]);
        var storage = new ClassicStorage(root); string cwd = Environment.CurrentDirectory, working = storage.Working;
        Assert.Null(storage.ReadAll("events.ger"));
        ClassicEventFile.Write(storage, events, names, "GER");
        Assert.Equal(ClassicEventWriter.Encode(events, names), File.ReadAllBytes(PathFor("EVENTS.GER")));
        Assert.False(File.Exists(PathFor("events.bak"))); Assert.Equal(cwd, Environment.CurrentDirectory); Assert.Equal(working, storage.Working);
        NoStaging();
    }
    [Fact]
    public void Replacement_preserves_preamble_trailer_and_exact_old_file_in_backup()
    {
        byte[] previous = "; authored\n @beginevents \nold content\n @endevents\ntrailer\n"u8.ToArray();
        File.WriteAllBytes(PathFor("Events.Txt"), previous); File.WriteAllBytes(PathFor("eVeNtS.bAk"), [99]);
        var storage = new ClassicStorage(root); var before = events.Capture();
        using var reader = new FileStream(PathFor("Events.Txt"), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        ClassicEventFile.Write(storage, events, names);
        Assert.Equal(previous, storage.ReadAll("EVENTS.BAK"));
        byte[] current = ClassicEventWriter.Encode(events, names, previous);
        Assert.Equal(current, storage.ReadAll("events.txt"));
        byte[] retained = new byte[previous.Length]; reader.ReadExactly(retained); Assert.Equal(previous, retained);
        events.At(0).Values.Trigger = EventTrigger.Turn; events.At(0).Values.Turn = 8;
        ClassicEventFile.Write(storage, events, names);
        Assert.Equal(current, storage.ReadAll("events.bak"));
        Assert.Equal(2, Directory.GetFiles(root).Length); Assert.Equal(before.Events.Count, events.Count); NoStaging();
    }
    [Fact]
    public void Windows_denied_replacement_retains_previous_backup()
    {
        if (!OperatingSystem.IsWindows())
        { return; }
        File.WriteAllBytes(PathFor("events.txt"), [1]);
        File.WriteAllBytes(PathFor("events.bak"), [2]);
        using var reader = File.OpenRead(PathFor("events.txt"));
        var storage = new ClassicStorage(root);
        Assert.ThrowsAny<IOException>(() => storage.ReplaceWithBackup("events.txt", "events.bak", [3]));
        Assert.Equal(new byte[] { 1 }, storage.ReadAll("events.txt"));
        Assert.Equal(new byte[] { 2 }, storage.ReadAll("events.bak"));
        NoStaging();
    }
    [Fact]
    public void Invalid_content_keeps_both_existing_files_and_accepted_events()
    {
        byte[] bad = "not an event envelope"u8.ToArray(); File.WriteAllBytes(PathFor("EVENTS.TXT"), bad);
        byte[] backup = [1, 2, 3]; File.WriteAllBytes(PathFor("EVENTS.BAK"), backup);
        var before = events.Capture();
        Assert.Throws<InvalidDataException>(() => ClassicEventFile.Write(new ClassicStorage(root), events, names));
        Assert.Equal(bad, File.ReadAllBytes(PathFor("EVENTS.TXT"))); Assert.Equal(backup, File.ReadAllBytes(PathFor("EVENTS.BAK")));
        Assert.Equal(before, events.Capture()); NoStaging();
    }
    [Fact]
    public void Backup_directory_and_target_directory_fail_without_truncating_files()
    {
        byte[] previous = "@BEGINEVENTS\n@ENDEVENTS\n"u8.ToArray(); File.WriteAllBytes(PathFor("events.txt"), previous);
        Directory.CreateDirectory(PathFor("events.bak"));
        var storage = new ClassicStorage(root);
        Assert.Throws<IOException>(() => ClassicEventFile.Write(storage, events, names));
        Assert.Equal(previous, File.ReadAllBytes(PathFor("events.txt"))); Assert.True(Directory.Exists(PathFor("events.bak"))); NoStaging();
        Directory.Delete(PathFor("events.bak")); File.Delete(PathFor("events.txt")); Directory.CreateDirectory(PathFor("events.txt"));
        Assert.Throws<IOException>(() => ClassicEventFile.Write(storage, events, names));
        Assert.True(Directory.Exists(PathFor("events.txt"))); NoStaging();
    }
    [Fact]
    public void Same_target_and_backup_or_unavailable_parent_reject()
    {
        File.WriteAllBytes(PathFor("events.txt"), [1, 2, 3]); var storage = new ClassicStorage(root);
        Assert.Throws<IOException>(() => storage.ReplaceWithBackup("events.txt", "EVENTS.TXT", [4]));
        Assert.Equal(new byte[] { 1, 2, 3 }, storage.ReadAll("events.txt"));
        Assert.Throws<IOException>(() => storage.ReadAll("absent/events.txt"));
        Assert.Throws<IOException>(() => storage.ReplaceWithBackup("absent/events.txt", "events.bak", [4]));
        Assert.Single(Directory.GetFiles(root)); NoStaging();
    }
}
