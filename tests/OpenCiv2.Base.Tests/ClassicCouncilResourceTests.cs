using System.Globalization;
using System.Text;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Core;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    private static string CouncilFile(int era) => string.Concat(Enum.GetValues<CouncilAdvisor>().SelectMany(advisor =>
        Enumerable.Range(1, CouncilContentNames.OpinionCount(advisor)).Select(opinion =>
            $"@{"MSTFA"[(int)advisor]}{opinion.ToString(CultureInfo.InvariantCulture)}\n"
            + $"9,-2,Era {era} {advisor} {opinion}: Caf\xe9 ^ %STRING0\nR5,S,10,11,response\nE\n")));

    [Fact]
    public void Prepared_classic_catalog_retains_frames_and_identity_after_resource_restore()
    {
        for (int era = 0; era < 3; ++era) Put($"home/COUNCIL{era}.FRE", CouncilFile(era).Replace("R5,", "R0,", StringComparison.Ordinal));
        var captured = Capture();
        var catalog = captured.Council.Prepare()!;
        Assert.Equal(102, catalog.Dialogues.Count);
        Assert.Equal("FRE", catalog.Locale);
        foreach (var era in Enum.GetValues<CouncilEra>())
        {
            var advice = new CouncilAdvice(1, era, 1, 1, 1, 1, 1);
            var dialogue = catalog.Find(era, CouncilAdvisor.Military, 1);
            var selected = dialogue.SelectRetained(advice, new PresentationRandom(17, "classic"), "test");
            Assert.Equal(2, selected.Chapters.Count);
            Assert.Equal(new ClassicCouncilFrames(era, 10, 11), selected.Chapters[1].ClassicFrames);
            Assert.Null(selected.Chapters[1].Clip);
            Assert.Equal(selected, dialogue.RestoreSelection(advice, selected.Responses));
        }
        foreach (var dialogue in catalog.Dialogues)
        {
            Assert.Null(dialogue.Opening.Clip);
            Assert.Equal(new ClassicCouncilFrames(dialogue.Era, 9, -2), dialogue.Opening.ClassicFrames);
        }
        var restored = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(captured));
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var later = restored.Council.Prepare()!;
        Assert.Equal(catalog.Source, later.Source);
        Assert.Equal(catalog.Dialogues.Select(d => d.Opening), later.Dialogues.Select(d => d.Opening));
    }

    [Fact]
    public void Council_capture_preserves_all_future_eras_and_section_fallback_without_source_files()
    {
        for (int era = 0; era < 3; ++era) { Put($"home/COUNCIL{era}.FRE", CouncilFile(era)); }
        Put("scenario/COUNCIL0.FRE", "@M1\n3,1,Scenario opening\nE\n");
        var captured = Capture();
        Assert.True(captured.Council.IsCaptured);
        var videos = new[] { "video.early", "video.middle", "video.late" };
        var initial = captured.Council.Load("fr-FR", videos);
        Assert.Equal(102, initial.Sources.Count);
        Assert.Equal(1, initial.Sources.Count(s => s.Path.Contains("scenario", StringComparison.Ordinal)));
        var scenario = captured.Council.Read(CouncilEra.Early, CouncilAdvisor.Military, 1, videos[0])!;
        Assert.Equal("Scenario opening", scenario.Opinion.GetProperty("opening").GetProperty("caption").GetString());
        var future = captured.Council.Read(CouncilEra.Late, CouncilAdvisor.Domestic, 6, videos[2])!;
        Assert.Equal("Era 2 Domestic 6: Café ^ %STRING0", future.Opinion.GetProperty("opening").GetProperty("caption").GetString());
        Assert.Equal(-2, future.Opinion.GetProperty("opening").GetProperty("clip").GetProperty("endFrame").GetInt32());
        Assert.Equal("video.late", future.Opinion.GetProperty("opening").GetProperty("clip").GetProperty("resource").GetString());
        Put("home/COUNCIL2.FRE", "changed"); Put("scenario/COUNCIL1.FRE", "late override");
        byte[] image = ClassicGameplayResourcesCodec.Encode(captured);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.True(restored.Council.IsCaptured);
        var later = restored.Council.Load("fr-FR", videos);
        Assert.Equal(initial.Document.GetRawText(), later.Document.GetRawText());
        Assert.Equal(initial.Sources, later.Sources);
        Assert.DoesNotContain(restored.Text.Resources, r => r.Name.StartsWith("ANARCHY", StringComparison.Ordinal));
    }

    [Fact]
    public void Captured_council_absence_does_not_reopen_new_files_or_fabricate_opinions()
    {
        var absent = Capture();
        Assert.True(absent.Council.IsCaptured);
        Assert.Null(absent.Council.Prepare());
        Put("home/COUNCIL0.FRE", CouncilFile(0));
        Assert.Null(absent.Council.Read(CouncilEra.Early, CouncilAdvisor.Military, 1, "video.early"));
        Assert.Throws<ContentException>(() => absent.Council.Load("fr", ["video.early", "video.middle", "video.late"]));
        var fresh = Capture();
        Assert.Throws<ContentException>(() => fresh.Council.Prepare());
        Assert.NotNull(fresh.Council.Read(CouncilEra.Early, CouncilAdvisor.Military, 1, "video.early"));
        Assert.Null(fresh.Council.Read(CouncilEra.Middle, CouncilAdvisor.Military, 1, "video.middle"));
        Assert.Throws<ContentException>(() => fresh.Council.Load("fr", ["video.early", "video.middle", "video.late"]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Legacy_or_partial_council_capture_is_distinct_from_observed_absence(bool partial)
    {
        var current = Capture();
        var text = new ClassicTextSnapshot(new(current.Text.Resources.Where(r => !r.Name.StartsWith("COUNCIL", StringComparison.Ordinal)
            || partial && !(r.Directory == Home && r.Name == "COUNCIL2.FRE"))));
        var old = new ClassicGameplayResources(current.Working, current.Context, Scenario, Home, text, current.Waves);
        byte[] image = ClassicGameplayResourcesCodec.Encode(old);
        Assert.Equal("OC2GRC01", Encoding.ASCII.GetString(image, 0, 8));
        Put("home/COUNCIL0.FRE", CouncilFile(0));
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.False(restored.Council.IsCaptured);
        Assert.Null(restored.Council.Prepare());
        Assert.Throws<InvalidOperationException>(() => restored.Council.Read(CouncilEra.Early, CouncilAdvisor.Military, 1, "video.early"));
        Assert.Throws<InvalidOperationException>(() => restored.Council.Load("fr", ["video.early", "video.middle", "video.late"]));
    }

    [Fact]
    public void Council_capture_is_inert_and_failed_preparation_leaves_retained_content_usable()
    {
        Put("home/COUNCIL0.FRE", "@M1\n1,2,valid\nE\n@M2\n1,2,invalid continuation\nUNSUPPORTED\n");
        var captured = Capture(); // Capturing bytes does not parse malformed authored sections.
        byte[] image = ClassicGameplayResourcesCodec.Encode(captured);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Throws<ContentException>(() => restored.Council.Read(CouncilEra.Early, CouncilAdvisor.Military, 2, "video.early"));
        Assert.Equal("valid", restored.Council.Read(CouncilEra.Early, CouncilAdvisor.Military, 1, "video.early")!
            .Opinion.GetProperty("opening").GetProperty("caption").GetString());
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        using (var huge = File.Create(Path.Combine(Home, "COUNCIL2.FRE")))
        { huge.SetLength(ClassicTextSnapshotCodec.MaximumFileBytes + 1L); }
        Assert.Contains("file byte limit exceeded", Assert.Throws<InvalidOperationException>(() => Capture()).Message);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(captured));
    }

    [Fact]
    public void Council_text_survives_resource_replacements_without_recapture()
    {
        Put("home/COUNCIL0.FRE", CouncilFile(0));
        var before = Capture();
        var opinion = before.Council.Read(CouncilEra.Early, CouncilAdvisor.Science, 1, "video.early")!;
        Put("home/COUNCIL0.FRE", "changed");
        string next = Path.Combine(root, "next"); Directory.CreateDirectory(next);
        Put("next/COUNCIL0.FRE", "unselected layer");
        var after = before.WithGraphics(ClassicAssetArchive.Empty).CaptureAdditionalWaves([], next);
        var replacement = after.PrepareWaveReplacement(new(root), Path.Combine(root, "sound.wav"), new([1, 2, 3])).Resources;
        Directory.Delete(Home, true); Directory.Delete(Scenario, true); Directory.Delete(next, true);
        var restored = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(replacement));
        Assert.True(restored.Council.IsCaptured);
        Assert.Equal(before.Context, restored.Context);
        Assert.Equal(opinion.Opinion.GetRawText(), restored.Council.Read(CouncilEra.Early, CouncilAdvisor.Science, 1, "video.early")!.Opinion.GetRawText());
        Assert.Null(restored.Council.Read(CouncilEra.Middle, CouncilAdvisor.Science, 1, "video.middle"));
    }

    [Fact]
    public void Council_capture_uses_selected_language_native_case_resolution_and_relative_context()
    {
        Put("home/council0.fre", "@M1\n1,2,Selected language\nE\n");
        Put("home/COUNCIL0.TXT", "@M1\n1,2,Unselected language\nE\n");
        var dirs = new TextDirectories(root, "home", "home", "fre");
        var captured = ClassicGameplayResources.Capture(new(root), dirs, "OPTIONS", new(), "scenario", "home");
        Assert.Equal(3, captured.Text.Resources.Count(r => r.Name.StartsWith("COUNCIL", StringComparison.Ordinal)));
        Assert.True(captured.Council.IsCaptured);
        Assert.Equal((root, "home", "home", "fre"), (dirs.Working, dirs.Search, dirs.Home, dirs.Extension));
        Directory.Delete(root, true);
        var restored = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(captured));
        Assert.Equal("Selected language", restored.Council.Read(CouncilEra.Early, CouncilAdvisor.Military, 1, "video.early")!
            .Opinion.GetProperty("opening").GetProperty("caption").GetString());
    }
}
