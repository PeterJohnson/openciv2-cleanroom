using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Theory]
    [InlineData("""{"title":"../out.png","hall":"missing.png","orbit":"bad.png"}""", 3)]
    [InlineData("""{"title":"one.png","title":"two.png"}""", 1)]
    [InlineData("""{"unknown":"file.png"}""", 1)]
    [InlineData("{", 1)]
    public void Invalid_picture_inputs_are_diagnosed_and_recover_without_files(string index, int count)
    {
        Put("home/desktop-art.json", index);
        Put("home/bad.png", "invalid");
        var art = ClassicArtwork.Capture(null, Home);
        Assert.Empty(art.Selection.Sources);
        Assert.Equal(count, art.Selection.Diagnostics.Count);
        var saved = ClassicGameplayResourcesCodec.Encode(Capture().WithArtwork(art));
        Directory.Delete(root, true);
        var restored = ClassicGameplayResourcesCodec.Decode(saved);
        Assert.Equal(art.Selection.Diagnostics, restored.Artwork!.Selection.Diagnostics);
    }

    [Fact]
    public void Artwork_recovery_revalidates_logical_sources_and_retains_failed_fallbacks()
    {
        var sheet = new ClassicAssetSheet(new byte[640 * 480], new uint[256]);
        File.WriteAllBytes(Path.Combine(Scenario, "uNIts.Bmp"), sheet.EncodeBmp());
        Put("scenario/UNITS.GIF", "not consulted");
        Put("scenario/ICONS.BMP", "invalid");
        Put("home/ICONS.GIF", "invalid");
        var original = Capture();
        Assert.Null(ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(original)).Artwork);
        var artwork = ClassicArtwork.Capture(Scenario, Home);
        Assert.Equal("scenario/UNITS.BMP", Assert.Single(artwork.Selection.Sources).Source);
        Assert.Equal(2, artwork.Selection.Diagnostics.Count);
        var image = ClassicGameplayResourcesCodec.Encode(original.WithArtwork(artwork).WithGraphics(original.Graphics));
        Assert.True(image.AsSpan().StartsWith("OC2GRC08"u8));
        Directory.Delete(root, true);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(artwork.Selection.Sources, restored.Artwork!.Selection.Sources);
        Assert.Equal(2, restored.Artwork.Selection.Diagnostics.Count);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        int offset = image.AsSpan().IndexOf(Encoding.Unicode.GetBytes("scenario/UNITS.BMP"));
        Assert.True(offset > 0);
        foreach (int index in new[] { offset, offset + 36, offset + 40 })
        {
            var bad = image.ToArray();
            bad[index] ^= 1;
            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad.AsSpan(bad.Length - 32));
            Assert.Throws<InvalidDataException>(() => ClassicGameplayResourcesCodec.Decode(bad));
        }
    }
}
