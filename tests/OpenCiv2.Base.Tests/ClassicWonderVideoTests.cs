using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Wonder_selection_preserves_scenario_precedence_empty_absence_and_source_free_restore()
    {
        Directory.CreateDirectory(Path.Combine(Home, "video")); Directory.CreateDirectory(Path.Combine(Scenario, "video"));
        Put("home/video/wonder00.avi", "home"); Put("scenario/video/WONDER00.AVI", "scenario");
        Put("home/video/WONDER01.AVI", "home one"); Put("scenario/video/WONDER01.AVI", "");
        Put("home/video/WONDER02.AVI", "home two");
        var resources = Capture(); var movies = resources.WonderVideos;
        Assert.Equal("scenario"u8.ToArray(), movies.Read(0)!.Bytes!.ToArray());
        Assert.Empty(movies.Read(1)!.Bytes!);
        Assert.Equal("home two"u8.ToArray(), movies.Read(2)!.Bytes!.ToArray());
        Assert.Null(movies.Read(3)!.Bytes);
        byte[] image = ClassicGameplayResourcesCodec.Encode(resources);
        Assert.True(image.AsSpan().StartsWith("OC2GRC05"u8));
        Directory.Delete(root, true);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.Equal(movies.Movies, restored.WonderVideos.Movies);
        var replaced = restored.PrepareWaveReplacement(new(Path.GetTempPath()), Path.Combine(root, "new.wav"), new([1])).Resources;
        Assert.Same(restored.WonderVideos, replaced.WonderVideos);
        Assert.Same(restored.WonderVideos, restored.WithGraphics(restored.Graphics).WonderVideos);
        Assert.Same(restored.WonderVideos, restored.CaptureAdditionalWaves([]).WonderVideos);
        Assert.False(ClassicWonderVideos.Empty.IsCaptured);
        Assert.Null(ClassicWonderVideos.Empty.Read(0));
    }

    [Fact]
    public void Wonder_capture_retains_missing_until_explicit_new_folder_selection()
    {
        var missing = Capture();
        Directory.CreateDirectory(Path.Combine(Home, "video")); Put("home/video/WONDER00.AVI", "later");
        Assert.Null(missing.CaptureAdditionalWaves([]).WonderVideos.Read(0)!.Bytes);
        var newlySelected = missing.CaptureAdditionalWaves([], Path.Combine(root, "other"));
        Assert.Equal("later"u8.ToArray(), newlySelected.WonderVideos.Read(0)!.Bytes!.ToArray());
        using (var large = File.Create(Path.Combine(Home, "video", "WONDER01.AVI")))
            large.SetLength(ClassicWonderVideos.MaximumPayloadBytes + 1L);
        Assert.Throws<InvalidDataException>(() => Capture());
        Assert.Null(missing.WonderVideos.Read(1)!.Bytes);
    }

    [Fact]
    public void Wonder_archive_retains_soundtrack_and_rejects_malformed_counts_lengths_and_checksum()
    {
        var list = ClassicWonderVideos.WithoutFiles("home").Movies.ToArray();
        list[0] = new("a", new([1, 2]), new([3, 4]));
        var archive = new ClassicWonderVideos(list); var bytes = archive.Encode();
        Assert.Equal(archive.Movies, ClassicWonderVideos.Decode(bytes).Movies);
        Assert.Throws<InvalidDataException>(() => new ClassicWonderVideos([list[0]]));
        var bad = list.ToArray(); bad[0] = new("a", null, new([1]));
        Assert.Throws<InvalidDataException>(() => new ClassicWonderVideos(bad));
        Reject(8, 27); Reject(12, int.MaxValue); Reject(18, -2); Reject(18, ClassicWonderVideos.MaximumPayloadBytes + 1);
        bytes[^1] ^= 1; Assert.Throws<InvalidDataException>(() => ClassicWonderVideos.Decode(bytes));
        void Reject(int offset, int value)
        {
            byte[] altered = (byte[])bytes.Clone(); BinaryPrimitives.WriteInt32LittleEndian(altered.AsSpan(offset), value);
            SHA256.HashData(altered.AsSpan(0, altered.Length - 32)).CopyTo(altered, altered.Length - 32);
            Assert.Throws<InvalidDataException>(() => ClassicWonderVideos.Decode(altered));
        }
    }
}
