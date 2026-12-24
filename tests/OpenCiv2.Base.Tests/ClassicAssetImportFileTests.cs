using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed class ClassicAssetImportFileTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "oc2-asset-import-" + Guid.NewGuid().ToString("N"));
    public ClassicAssetImportFileTests() { Directory.CreateDirectory(root); }
    public void Dispose() { if (Directory.Exists(root)) { Directory.Delete(root, true); } }

    [Fact]
    public void Selected_native_paths_capture_owned_pixels_and_bulk_import_survives_source_removal_and_cancel()
    {
        string cwd = Directory.GetCurrentDirectory();
        string directory = Path.Combine(root, "Custom.BMP"); Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "units.gif");
        var source = new ClassicAssetSheet(Enumerable.Repeat((byte)42, 640 * 480).ToArray(), new uint[256]);
        // The whole selected path chooses the BMP decoder despite the final GIF suffix.
        File.WriteAllBytes(path, source.EncodeBmp());
        var storage = new ClassicStorage(root); string working = storage.Working;
        var picker = ClassicAssetImportFile.Load(storage, ClassicAssetKind.Unit, "custom.bmp/UNITS.GIF", new uint[256]);
        Assert.Equal(ClassicAssetImportFormat.Bmp, picker.Format);
        Assert.Equal("custom.bmp\\UNITS.GIF", picker.SourcePath);
        Directory.Delete(directory, true);
        var original = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), new uint[256]);
        var live = ClassicAssetFamily.Load(ClassicAssetKind.Unit, original);
        var draft = new ClassicPixelEditor(ClassicAssetKind.Unit, live.Sprite(ClassicAssetKind.Unit, 0), default, new(), original.EditorBackdrop(true));
        Assert.Equal(63, picker.ImportAll(live, draft, 0, true)); draft.Cancel();
        var resources = ClassicGameplayResources.Capture(storage, new(root, root, root), "GAME", new(), root, root)
            .WithGraphics(new([new(live, new uint[256])]));
        var restored = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(resources));
        Assert.Equal((byte)42, restored.Graphics.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 62).Pixel(0, 0));
        Assert.Empty(Directory.GetFileSystemEntries(root));
        Assert.Equal(cwd, Directory.GetCurrentDirectory()); Assert.Equal(working, storage.Working);
    }

    [Fact]
    public void Import_rejects_missing_wrong_family_oversized_and_malformed_files_without_output()
    {
        var storage = new ClassicStorage(root);
        Assert.Throws<InvalidDataException>(() => ClassicAssetImportFile.Load(storage, ClassicAssetKind.Unit, "cities.bmp", new uint[256]));
        Assert.Throws<IOException>(() => ClassicAssetImportFile.Load(storage, ClassicAssetKind.Unit, "units.bmp", new uint[256]));
        string path = Path.Combine(root, "units.bmp");
        using (var file = File.Create(path)) { file.SetLength(ClassicAssetImport.MaximumBytes + 1L); }
        Assert.Throws<InvalidDataException>(() => ClassicAssetImportFile.Load(storage, ClassicAssetKind.Unit, path, new uint[256]));
        File.WriteAllBytes(path, "BM"u8.ToArray());
        Assert.Throws<InvalidDataException>(() => ClassicAssetImportFile.Load(storage, ClassicAssetKind.Unit, path, new uint[256]));
        Assert.Throws<ArgumentException>(() => ClassicAssetImportFile.Load(storage, ClassicAssetKind.Unit, path, new uint[255]));
        Assert.Equal("BM"u8.ToArray(), File.ReadAllBytes(path)); Assert.Single(Directory.GetFiles(root));
        File.Delete(path); // failed reads released their file handles
    }
}
