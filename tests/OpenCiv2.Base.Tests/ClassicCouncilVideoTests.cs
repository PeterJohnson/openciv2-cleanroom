using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Captured_council_movies_bind_exact_eras_ranges_and_source_free_restores()
    {
        for (int era = 0; era < 3; ++era) Put($"home/COUNCIL{era}.FRE", CouncilFile(era));
        Directory.CreateDirectory(Path.Combine(Home, "video")); Directory.CreateDirectory(Path.Combine(Scenario, "video"));
        Put("home/video/council0.avi", "home early"); Put("scenario/video/COUNCIL0.AVI", "scenario early");
        Put("home/video/COUNCIL1.AVI", "home middle");
        var captured = Capture(); Assert.True(captured.CouncilVideos.IsCaptured);
        Assert.Equal("scenario early"u8.ToArray(), captured.CouncilVideos.Read(CouncilEra.Early)!.File.Bytes.ToArray());
        Assert.Equal("home middle"u8.ToArray(), captured.CouncilVideos.Read(CouncilEra.Middle)!.File.Bytes.ToArray());
        Assert.Null(captured.CouncilVideos.Read(CouncilEra.Late));
        var catalog = captured.Council.Prepare()!;
        var chapter = catalog.Find(CouncilEra.Early, CouncilAdvisor.Military, 1).Opening;
        Assert.Equal((9, -2), (chapter.Clip!.StartFrame, chapter.Clip.EndFrame)); // Capture does not repair authored ranges.
        Assert.Same(captured.CouncilVideos.Read(CouncilEra.Early), chapter.Clip.Resource);
        Assert.Null(catalog.Find(CouncilEra.Late, CouncilAdvisor.Science, 1).Opening.Clip);
        byte[] image = ClassicGameplayResourcesCodec.Encode(captured);
        Assert.True(image.AsSpan().StartsWith("OC2GRC03"u8));
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.Equal(chapter, restored.Council.Prepare()!.Find(CouncilEra.Early, CouncilAdvisor.Military, 1).Opening);
        var updated = restored.WithGraphics(ClassicAssetArchive.Empty).CaptureAdditionalWaves([], Path.Combine(root, "other"))
            .PrepareWaveReplacement(new(root), Path.Combine(root, "new.wav"), new([1, 2])).Resources;
        Assert.Same(restored.CouncilVideos, updated.CouncilVideos);
    }

    [Fact]
    public void Video_absence_empty_overrides_and_legacy_archives_never_reopen_files()
    {
        var absent = Capture(); Assert.Null(absent.CouncilVideos.Read(CouncilEra.Early));
        Directory.CreateDirectory(Path.Combine(Home, "video")); Directory.CreateDirectory(Path.Combine(Scenario, "video"));
        Put("home/video/COUNCIL0.AVI", "later"); Put("scenario/video/COUNCIL0.AVI", "");
        Assert.Null(ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(absent)).CouncilVideos.Read(CouncilEra.Early));
        var empty = Capture(); Assert.Empty(empty.CouncilVideos.Read(CouncilEra.Early)!.File.Bytes);
        var legacy = new ClassicGameplayResources(empty.Working, empty.Context, Scenario, Home, empty.Text, empty.Waves);
        Assert.False(ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(legacy)).CouncilVideos.IsCaptured);
        Assert.Null(legacy.CouncilVideos.Read(CouncilEra.Early));
        Assert.Equal(ClassicCouncilVideos.Empty.Encode(), ClassicCouncilVideos.Decode(ClassicCouncilVideos.Empty.Encode()).Encode());
    }

    [Fact]
    public void Video_capture_rejects_oversized_files_without_changing_prior_resources()
    {
        var before = Capture(); byte[] saved = ClassicGameplayResourcesCodec.Encode(before);
        Directory.CreateDirectory(Path.Combine(Home, "VIDEO"));
        using (var large = File.Create(Path.Combine(Home, "VIDEO", "COUNCIL2.AVI")))
            large.SetLength(ClassicCouncilVideos.MaximumPayloadBytes + 1L);
        Assert.Throws<InvalidDataException>(() => Capture());
        Assert.Equal(saved, ClassicGameplayResourcesCodec.Encode(before));
    }

    [Fact]
    public void Video_archive_rejects_partial_counts_lengths_checksum_and_trailing_data()
    {
        var archive = new ClassicCouncilVideos([new("a", new([1, 2])), new("b", null), new("c", new([]))]);
        byte[] bytes = archive.Encode();
        Assert.Equal(archive.Movies, ClassicCouncilVideos.Decode(bytes).Movies);
        Assert.Throws<InvalidDataException>(() => new ClassicCouncilVideos([new("only one", null)]));
        Assert.Throws<InvalidDataException>(() => new ClassicCouncilVideos([new("bad\0", null), new("b", null), new("c", null)]));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8), 2));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(12), int.MaxValue));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(18), -2));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(18), ClassicCouncilVideos.MaximumPayloadBytes + 1));
        byte[] corrupt = (byte[])bytes.Clone(); corrupt[^1] ^= 1;
        Assert.Throws<InvalidDataException>(() => ClassicCouncilVideos.Decode(corrupt));
        byte[] extra = [.. bytes[..^32], 0, .. new byte[32]];
        SHA256.HashData(extra.AsSpan(0, extra.Length - 32)).CopyTo(extra, extra.Length - 32);
        Assert.Throws<InvalidDataException>(() => ClassicCouncilVideos.Decode(extra));
        void Reject(Action<byte[]> mutate)
        {
            byte[] bad = (byte[])bytes.Clone(); mutate(bad);
            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Assert.Throws<InvalidDataException>(() => ClassicCouncilVideos.Decode(bad));
        }
    }
}
