using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Launch_video_retains_exact_home_input_through_save_and_resource_replacements()
    {
        Directory.CreateDirectory(Path.Combine(Home, "video"));
        Directory.CreateDirectory(Path.Combine(Scenario, "video"));
        Put("home/video/launch.avi", "launch"); Put("scenario/video/launch.avi", "not selected");
        var resources = Capture(); var movies = resources.LaunchVideos;
        Assert.Equal("launch"u8.ToArray(), movies.Movie!.Bytes!.ToArray());
        var image = ClassicGameplayResourcesCodec.Encode(resources); Directory.Delete(root, true);
        Assert.True(image.AsSpan().StartsWith("OC2GRC07"u8));
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.Equal(movies.Movies, restored.LaunchVideos.Movies);
        Assert.Same(restored.LaunchVideos, restored.WithGraphics(restored.Graphics).LaunchVideos);
        Assert.Same(restored.LaunchVideos, restored.CaptureAdditionalWaves([]).LaunchVideos);
        Assert.Same(restored.LaunchVideos, restored.PrepareWaveReplacement(new(Path.GetTempPath()), Path.Combine(root, "new.wav"), new([1])).Resources.LaunchVideos);
        var old = new ClassicGameplayResources(resources.Working, resources.Context, resources.ScenarioDirectory, resources.MediaHome,
            resources.Text, resources.Waves, resources.Graphics, resources.CouncilVideos, resources.WonderVideos, resources.HeraldVideos, resources.EndingVideos);
        byte[] legacy = ClassicGameplayResourcesCodec.Encode(old);
        Assert.True(legacy.AsSpan().StartsWith("OC2GRC06"u8));
        var decoded = ClassicGameplayResourcesCodec.Decode(legacy);
        Assert.False(decoded.LaunchVideos.IsCaptured); Assert.Equal(legacy, ClassicGameplayResourcesCodec.Encode(decoded));
    }
    [Fact]
    public void Launch_capture_preserves_absence_and_empty_inputs_and_rejects_oversize()
    {
        var absent = Capture(); Directory.CreateDirectory(Path.Combine(Home, "VIDEO")); Put("home/VIDEO/LAUNCH.AVI", "");
        Assert.Null(absent.CaptureAdditionalWaves([]).LaunchVideos.Movie!.Bytes);
        Assert.Empty(Capture().LaunchVideos.Movie!.Bytes!);
        using (var large = File.Create(Path.Combine(Home, "VIDEO", "LAUNCH.AVI"))) large.SetLength(ClassicLaunchVideos.MaximumPayloadBytes + 1L);
        Assert.Throws<InvalidDataException>(() => Capture());
        Assert.Null(absent.LaunchVideos.Movie!.Bytes);
    }
    [Fact]
    public void Launch_archive_rejects_invalid_counts_lengths_and_hashes()
    {
        var archive = new ClassicLaunchVideos([new("a", new([1, 2]), new([3]))]); byte[] image = archive.Encode();
        Assert.Equal(archive.Movies, ClassicLaunchVideos.Decode(image).Movies);
        Assert.Equal(ClassicLaunchVideos.Empty.Encode(), ClassicLaunchVideos.Decode(ClassicLaunchVideos.Empty.Encode()).Encode());
        Assert.Throws<InvalidDataException>(() => new ClassicLaunchVideos([archive.Movie!, archive.Movie!]));
        Assert.Throws<InvalidDataException>(() => new ClassicLaunchVideos([new("a", null, new([1]))]));
        Reject(8, 2); Reject(12, int.MaxValue); Reject(18, -2); Reject(18, ClassicLaunchVideos.MaximumPayloadBytes + 1);
        image[^1] ^= 1; Assert.Throws<InvalidDataException>(() => ClassicLaunchVideos.Decode(image));
        void Reject(int offset, int value)
        {
            byte[] bad = (byte[])image.Clone(); BinaryPrimitives.WriteInt32LittleEndian(bad.AsSpan(offset), value);
            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Assert.Throws<InvalidDataException>(() => ClassicLaunchVideos.Decode(bad));
        }
    }
}
