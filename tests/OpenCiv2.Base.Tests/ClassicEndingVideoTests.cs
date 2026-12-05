using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Ending_movies_capture_exact_home_paths_and_survive_resource_replacements()
    {
        Directory.CreateDirectory(Path.Combine(Home, "video"));
        Put("home/loser.avi", "defeat"); Put("home/video/WINWIN.AVI", "arrival");
        Put("scenario/LOSER.AVI", "not the installation file");
        var resources = Capture(); var movies = resources.EndingVideos;
        Assert.Equal("defeat"u8.ToArray(), movies.Read(EndingKind.Defeat)!.Bytes!.ToArray());
        Assert.Equal("arrival"u8.ToArray(), movies.Read(EndingKind.Arrival)!.Bytes!.ToArray());
        Assert.Null(movies.Read(EndingKind.CompetingArrival)); Assert.Null(movies.Read(EndingKind.Conquest));
        Assert.Same(movies, resources.CaptureAdditionalWaves([], Path.Combine(root, "another")).EndingVideos);
        byte[] image = ClassicGameplayResourcesCodec.Encode(resources);
        Assert.True(image.AsSpan().StartsWith("OC2GRC06"u8)); Directory.Delete(root, true);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.Equal(movies.Movies, restored.EndingVideos.Movies);
        Assert.Same(restored.EndingVideos, restored.WithGraphics(restored.Graphics).EndingVideos);
        Assert.Same(restored.EndingVideos, restored.CaptureAdditionalWaves([]).EndingVideos);
        Assert.Same(restored.EndingVideos, restored.PrepareWaveReplacement(new(Path.GetTempPath()), Path.Combine(root, "new.wav"), new([1])).Resources.EndingVideos);
        var older = new ClassicGameplayResources(resources.Working, resources.Context, resources.ScenarioDirectory, resources.MediaHome,
            resources.Text, resources.Waves, resources.Graphics, resources.CouncilVideos, resources.WonderVideos, resources.HeraldVideos);
        byte[] legacy = ClassicGameplayResourcesCodec.Encode(older);
        Assert.True(legacy.AsSpan().StartsWith("OC2GRC05"u8));
        var decoded = ClassicGameplayResourcesCodec.Decode(legacy);
        Assert.False(decoded.EndingVideos.IsCaptured); Assert.Equal(legacy, ClassicGameplayResourcesCodec.Encode(decoded));
    }

    [Fact]
    public void Ending_movie_absence_is_retained_and_capture_is_bounded()
    {
        var absent = Capture(); Put("home/LOSER.AVI", "");
        Assert.Null(absent.CaptureAdditionalWaves([], Path.Combine(root, "other")).EndingVideos.Read(EndingKind.Defeat)!.Bytes);
        var empty = Capture(); Assert.Empty(empty.EndingVideos.Read(EndingKind.Defeat)!.Bytes!);
        Assert.Null(empty.EndingVideos.Read(EndingKind.Arrival)!.Bytes);
        using (var large = File.Create(Path.Combine(Home, "LOSER.AVI"))) large.SetLength(ClassicEndingVideos.MaximumPayloadBytes + 1L);
        Assert.Throws<InvalidDataException>(() => Capture());
        Assert.Empty(empty.EndingVideos.Read(EndingKind.Defeat)!.Bytes!);
    }

    [Fact]
    public void Ending_movie_archive_rejects_malformed_counts_lengths_and_hashes()
    {
        var movies = ClassicEndingVideos.WithoutFiles("home").Movies.ToArray();
        movies[0] = new("a", new([1, 2]), new([3]));
        var archive = new ClassicEndingVideos(movies); byte[] image = archive.Encode();
        Assert.Equal(archive.Movies, ClassicEndingVideos.Decode(image).Movies);
        Assert.Equal(ClassicEndingVideos.Empty.Encode(), ClassicEndingVideos.Decode(ClassicEndingVideos.Empty.Encode()).Encode());
        Assert.Throws<InvalidDataException>(() => new ClassicEndingVideos([movies[0]]));
        movies[0] = movies[0] with { Bytes = null }; Assert.Throws<InvalidDataException>(() => new ClassicEndingVideos(movies));
        Reject(8, 1); Reject(12, int.MaxValue); Reject(18, -2); Reject(18, ClassicEndingVideos.MaximumPayloadBytes + 1);
        image[^1] ^= 1; Assert.Throws<InvalidDataException>(() => ClassicEndingVideos.Decode(image));
        void Reject(int offset, int value)
        {
            byte[] bad = (byte[])image.Clone(); BinaryPrimitives.WriteInt32LittleEndian(bad.AsSpan(offset), value);
            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Assert.Throws<InvalidDataException>(() => ClassicEndingVideos.Decode(bad));
        }
    }
}
