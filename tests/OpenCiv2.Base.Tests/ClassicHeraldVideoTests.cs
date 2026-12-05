using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Heralds_capture_original_ranges_scenario_precedence_and_explicit_absences()
    {
        Directory.CreateDirectory(Path.Combine(Home, "kings")); Directory.CreateDirectory(Path.Combine(Scenario, "kings"));
        Put("home/kings/hrldrus.avi", "home Russian"); Put("scenario/kings/HRLDRUS.AVI", "scenario Russian");
        Put("home/kings/HRLDROM.AVI", "home Roman"); Put("scenario/kings/HRLDROM.AVI", "");
        Put("home/kings/HRLDPER.AVI", "Persian");
        var resources = Capture(); var heralds = resources.HeraldVideos;
        Assert.True(heralds.IsCaptured); Assert.Equal(21, heralds.Movies.Count);
        Assert.Equal("scenario Russian"u8.ToArray(), heralds.Read(7)!.Bytes!.ToArray());
        Assert.Empty(heralds.Read(0)!.Bytes!); Assert.Null(heralds.Read(1)!.Bytes);
        Assert.Equal("Persian"u8.ToArray(), heralds.Read(18)!.Bytes!.ToArray());
        Assert.Equal(new VideoFrameRange(0, 39), heralds.Read(8)!.Segments[0]);
        Assert.Equal(new VideoFrameRange(30, 43), heralds.Read(16)!.Segments[1]);
        Assert.Equal(new VideoFrameRange(120, 149), heralds.Read(18)!.Segments[4]);
        byte[] image = ClassicGameplayResourcesCodec.Encode(resources);
        Assert.True(image.AsSpan().StartsWith("OC2GRC06"u8));
        Directory.Delete(root, true);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.Equal(heralds.Movies, restored.HeraldVideos.Movies);
        Assert.Same(restored.HeraldVideos, restored.WithGraphics(restored.Graphics).HeraldVideos);
        Assert.Same(restored.HeraldVideos, restored.CaptureAdditionalWaves([]).HeraldVideos);
        var replacement = restored.PrepareWaveReplacement(new(Path.GetTempPath()), Path.Combine(root, "new.wav"), new([1])).Resources;
        Assert.Same(restored.HeraldVideos, replacement.HeraldVideos);
        var older = new ClassicGameplayResources(resources.Working, resources.Context, resources.ScenarioDirectory, resources.MediaHome,
            resources.Text, resources.Waves, resources.Graphics, resources.CouncilVideos, resources.WonderVideos);
        byte[] legacy = ClassicGameplayResourcesCodec.Encode(older);
        Assert.True(legacy.AsSpan().StartsWith("OC2GRC04"u8));
        Assert.Equal(legacy, ClassicGameplayResourcesCodec.Encode(ClassicGameplayResourcesCodec.Decode(legacy)));
        Assert.False(ClassicGameplayResourcesCodec.Decode(legacy).HeraldVideos.IsCaptured);
    }

    [Fact]
    public void Heralds_reselect_only_on_explicit_folder_change_and_reject_oversized_capture()
    {
        var missing = Capture(); Directory.CreateDirectory(Path.Combine(Home, "kings"));
        Put("home/kings/HRLDRUS.AVI", "later");
        Assert.Null(missing.CaptureAdditionalWaves([]).HeraldVideos.Read(7)!.Bytes);
        Assert.Equal("later"u8.ToArray(), missing.CaptureAdditionalWaves([], Path.Combine(root, "other")).HeraldVideos.Read(7)!.Bytes!.ToArray());
        using (var large = File.Create(Path.Combine(Home, "kings", "HRLDROM.AVI"))) large.SetLength(ClassicHeraldVideos.MaximumPayloadBytes + 1L);
        Assert.Throws<InvalidDataException>(() => Capture());
        Assert.Null(missing.HeraldVideos.Read(0)!.Bytes);
    }

    [Fact]
    public void Herald_codec_retains_authored_segments_and_soundtrack_and_rejects_bad_structure()
    {
        var movies = ClassicHeraldVideos.WithoutFiles("home").Movies.ToArray();
        movies[0] = new("a", new([1, 2]), new([3]), new([new(0, 35), new(36, 71), new(72, 107), new(108, 143), new(144, 179)]));
        var archive = new ClassicHeraldVideos(movies); byte[] bytes = archive.Encode();
        Assert.Equal(archive.Movies, ClassicHeraldVideos.Decode(bytes).Movies);
        Assert.Equal(ClassicHeraldVideos.Empty.Encode(), ClassicHeraldVideos.Decode(ClassicHeraldVideos.Empty.Encode()).Encode());
        Assert.Throws<InvalidDataException>(() => new ClassicHeraldVideos([movies[0]]));
        var bad = movies.ToArray(); bad[0] = bad[0] with { Segments = new([new(0, 1)]) };
        Assert.Throws<InvalidDataException>(() => new ClassicHeraldVideos(bad));
        bad[0] = movies[0] with { Bytes = null }; Assert.Throws<InvalidDataException>(() => new ClassicHeraldVideos(bad));
        Reject(8, 20); Reject(12, int.MaxValue); Reject(18, -2); Reject(18, ClassicHeraldVideos.MaximumPayloadBytes + 1);
        Reject(29, -1); // First frame, after path, video and soundtrack.
        bytes[^1] ^= 1; Assert.Throws<InvalidDataException>(() => ClassicHeraldVideos.Decode(bytes));
        void Reject(int offset, int value)
        {
            byte[] changed = (byte[])bytes.Clone(); BinaryPrimitives.WriteInt32LittleEndian(changed.AsSpan(offset), value);
            SHA256.HashData(changed.AsSpan(0, changed.Length - 32)).CopyTo(changed, changed.Length - 32);
            Assert.Throws<InvalidDataException>(() => ClassicHeraldVideos.Decode(changed));
        }
    }
}
