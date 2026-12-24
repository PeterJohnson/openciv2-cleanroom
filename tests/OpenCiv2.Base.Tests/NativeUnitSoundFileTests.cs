using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

/// <summary>S04 §12/P10 §18 and X01: original-named WAV replacement using real native storage.</summary>
public sealed class NativeUnitSoundFileTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "oc2-unit-sound-" + Guid.NewGuid().ToString("N"));
    public NativeUnitSoundFileTests() => Directory.CreateDirectory(root);
    public void Dispose() => Directory.Delete(root, true);
    private static byte[] Wave(byte first)
    {
        using var stream = new MemoryStream(); using var output = new BinaryWriter(stream);
        output.Write("RIFF"u8); output.Write(40); output.Write("WAVEfmt "u8); output.Write(16);
        output.Write((ushort)1); output.Write((ushort)1); output.Write(22050); output.Write(22050);
        output.Write((ushort)1); output.Write((ushort)8); output.Write("data"u8); output.Write(4);
        output.Write(new byte[] { first, 128, 64, 192 }); output.Flush(); return stream.ToArray();
    }
    private void NoStaging() => Assert.Empty(Directory.GetFiles(root, "*.oc2-tmp-*", SearchOption.AllDirectories));

    [Fact]
    public void Replaces_exact_resource_preserves_other_files_and_open_reader()
    {
        string folder = Path.Combine(root, "sOuNd"); Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "fire---.wav"); byte[] prior = Wave(127), chosen = Wave(129);
        File.WriteAllBytes(path, prior); File.WriteAllBytes(Path.Combine(folder, "other.wav"), prior);
        var storage = new ClassicStorage(root); string working = storage.Working; string cwd = Environment.CurrentDirectory;
        using var old = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var prepared = ClassicUnitSoundFile.Prepare(root, UnitSoundEffect.Fire, chosen, storage.EntryExists);
        Array.Fill(chosen, (byte)0); ClassicUnitSoundFile.Publish(storage, prepared);
        Assert.Equal(Wave(129), File.ReadAllBytes(path)); Assert.Equal(4, WaveAudio.Decode(File.ReadAllBytes(path)).Frames);
        byte[] retained = new byte[prior.Length]; old.ReadExactly(retained); Assert.Equal(prior, retained);
        Assert.Equal(prior, File.ReadAllBytes(Path.Combine(folder, "other.wav"))); Assert.Equal(2, Directory.GetFiles(folder).Length);
        Assert.Equal(cwd, Environment.CurrentDirectory); Assert.Equal(working, storage.Working); NoStaging();
    }

    [Fact]
    public void Same_source_destination_is_prepared_before_atomic_publication()
    {
        string folder = Path.Combine(root, "SOUND"); Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "NUKEXPLO.WAV"); byte[] prior = Wave(11); File.WriteAllBytes(path, prior);
        var storage = new ClassicStorage(root);
        var prepared = ClassicUnitSoundFile.Prepare(root, UnitSoundEffect.NuclearExplosion, storage.ReadAll(path)!, storage.EntryExists);
        ClassicUnitSoundFile.Publish(storage, prepared); Assert.Equal(prior, File.ReadAllBytes(path));
        Assert.Single(Directory.GetFiles(folder)); NoStaging();
    }

    [Fact]
    public void Missing_sound_folder_and_non_file_destinations_fail_without_creation_or_loss()
    {
        var storage = new ClassicStorage(root); byte[] chosen = Wave(99);
        Assert.Throws<DirectoryNotFoundException>(() => ClassicUnitSoundFile.Prepare(root, UnitSoundEffect.Extra8, chosen, storage.EntryExists));
        Assert.Empty(Directory.GetFileSystemEntries(root));
        string folder = Path.Combine(root, "SOUND"); File.WriteAllBytes(folder, chosen);
        var notDirectory = ClassicUnitSoundFile.Prepare(root, UnitSoundEffect.Extra8, chosen, storage.EntryExists);
        Assert.Throws<IOException>(() => ClassicUnitSoundFile.Publish(storage, notDirectory)); Assert.Equal(chosen, File.ReadAllBytes(folder));
        File.Delete(folder); Directory.CreateDirectory(folder);
        string target = Path.Combine(folder, "EXTRA8.WAV"); Directory.CreateDirectory(target);
        File.WriteAllBytes(Path.Combine(target, "keep"), chosen);
        var blocked = ClassicUnitSoundFile.Prepare(root, UnitSoundEffect.Extra8, chosen, storage.EntryExists);
        Assert.Throws<IOException>(() => ClassicUnitSoundFile.Publish(storage, blocked)); Assert.Equal(chosen, File.ReadAllBytes(Path.Combine(target, "keep"))); NoStaging();
    }
}
