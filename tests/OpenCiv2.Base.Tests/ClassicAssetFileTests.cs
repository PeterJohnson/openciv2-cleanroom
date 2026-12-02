using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed class ClassicAssetFileTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "oc2-asset-export-" + Guid.NewGuid().ToString("N"));
    public ClassicAssetFileTests() { Directory.CreateDirectory(Path.Combine(root, "Scenario")); }
    public void Dispose() { if (Directory.Exists(root)) { Directory.Delete(root, true); } }

    // S04 §11/X01: actual native prepared replacement with classic case/path aliases.
    [Fact]
    public void Prepared_asset_export_replaces_the_existing_case_alias_without_changing_working_directory()
    {
        string cwd = Directory.GetCurrentDirectory();
        string native = Path.Combine(root, "Scenario", "icons.bmp");
        var sheet = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), new uint[256]);
        File.WriteAllBytes(native, sheet.EncodeBmp());
        File.WriteAllBytes(Path.Combine(root, "Scenario", "ICONS.BAK"), [17]);
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Technology, sheet);
        family.Replace(ClassicAssetKind.Technology, 0, new(1, 1, 7, [42]));
        var storage = new ClassicStorage(root);
        var prepared = ClassicAssetFile.Prepare(storage, family, ClassicAssetKind.Technology,
            "scenario", "home", new uint[256]);
        Assert.Equal("scenario\\ICONS.BMP", prepared.Source);
        // A subsequent live edit is independent of the already prepared bytes.
        family.Replace(ClassicAssetKind.Technology, 0, new(1, 1, 7, [43]));
        ClassicAssetFile.Publish(storage, prepared);
        Assert.Equal(prepared.Bytes.ToArray(), File.ReadAllBytes(native));
        Assert.Equal((byte)42, ClassicAssetSheet.Decode(File.ReadAllBytes(native), new uint[256]).Pixel(343, 211));
        Assert.Equal((byte)43, family.Sprite(ClassicAssetKind.Technology, 0).Pixel(0, 0));
        Assert.Equal(new byte[] { 17 }, File.ReadAllBytes(Path.Combine(root, "Scenario", "ICONS.BAK")));
        Assert.Equal(2, Directory.GetFiles(Path.Combine(root, "Scenario")).Length);
        Assert.Equal(cwd, Directory.GetCurrentDirectory());
    }

    [Fact]
    public void Missing_destination_directory_does_not_undo_accepted_assets_or_modify_source()
    {
        string scenario = Path.Combine(root, "Scenario");
        string native = Path.Combine(scenario, "UNITS.BMP");
        var sheet = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), new uint[256]);
        byte[] initial = sheet.EncodeBmp(); File.WriteAllBytes(native, initial);
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Unit, sheet);
        family.Replace(ClassicAssetKind.Unit, 62, new(1, 1, 7, [42]));
        var storage = new ClassicStorage(root);
        var prepared = ClassicAssetFile.Prepare(storage, family, ClassicAssetKind.Unit,
            scenario, root, new uint[256], new(1, 1, 7, [7]));
        string moved = Path.Combine(root, "Archived"); Directory.Move(scenario, moved);
        Assert.ThrowsAny<IOException>(() => ClassicAssetFile.Publish(storage, prepared));
        Assert.Equal(initial, File.ReadAllBytes(Path.Combine(moved, "UNITS.BMP")));
        Assert.Equal((byte)42, family.Sprite(ClassicAssetKind.Unit, 62).Pixel(0, 0));
        Assert.False(Directory.Exists(scenario));
    }
}
