using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    private const string Describe = "@@ADVANCE_INDEX\n0\n-2\n@@Authored\n  Literal ^* %STRING0\n@END\n"
        + "@CONCEPT_DESCRIPTIONS\n@@Concept\nConcept prose\n@END\n";
    private static string Pedia => "@PEDIACIVFACTS\n" + string.Concat(Enumerable.Range(0, 12).Select(i => "^fact " + i + "\n"))
        + "^Expires\n@PEDIAUNITFACTS\n" + string.Concat(Enumerable.Range(0, 15).Select(i => "^unit " + i + "\n"))
        + "@PEDIAIMPROVE1\n^Facility\n@END\n";

    [Fact]
    public void Encyclopedia_capture_preserves_unvisited_text_and_presence_after_source_removal()
    {
        Put("home/DESCRIBE.FRE", Describe); Put("home/PEDIA.FRE", Pedia);
        Put("scenario/DESCRIBE.FRE", ""); // Presence allows section fallback to the home file.
        var captured = Capture();
        Assert.True(captured.Encyclopedia.IsCaptured);
        Assert.True(captured.Encyclopedia.ScenarioDescribePresent);
        Assert.False(captured.Encyclopedia.ScenarioPediaPresent);
        Put("home/DESCRIBE.FRE", "changed"); Put("scenario/PEDIA.FRE", "new late override");
        byte[] image = ClassicGameplayResourcesCodec.Encode(captured);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        var initial = new RuleDefinitions();
        var rules = initial with
        {
            Advances = new(initial.Advances.Select((a, i) => i == 0
            ? a with { Enabled = true, Identity = new("advance.custom", "Current name") } : a))
        };
        var catalog = restored.Encyclopedia.Load(rules, _ => "", "Shield");
        Assert.Equal("Current name", catalog.Entries.Single(e => e.Kind == EncyclopediaKind.Advance).Name);
        Assert.Equal("  Literal ^* %STRING0\r\n", restored.Encyclopedia.Description(EncyclopediaKind.Advance, 0, true).Text);
        Assert.Equal("Concept prose\r\n", restored.Encyclopedia.Description(EncyclopediaKind.Concept, 0, true).Text);
        Assert.Equal("Facility", restored.Encyclopedia.ImprovementFacts(1).Text);
        Assert.Equal("unit 0 ", restored.Encyclopedia.UnitFacts(new() { SeeTwo = true }).Text);
        var facts = restored.Encyclopedia.AdvanceFacts(15);
        Assert.Equal(new[] { 0, 11 }, facts.Facts.Select(f => f.Row)); Assert.Equal("Expires  ", facts.ExpirationPrefix);
        Assert.False(restored.Encyclopedia.ScenarioPediaPresent);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Encyclopedia_presence_gates_are_distinct_from_scenario_flag_and_section_fallback(bool describe, bool pedia)
    {
        Put("home/DESCRIBE.FRE", Describe); Put("home/PEDIA.FRE", Pedia);
        if (describe) { Put("scenario/DESCRIBE.FRE", ""); }
        if (pedia) { Put("scenario/PEDIA.FRE", ""); }
        var source = Capture().Encyclopedia;
        foreach (bool scenario in new[] { false, true })
        {
            var policy = source.Policy(EncyclopediaKind.Advance, scenario);
            Assert.Equal(!scenario || describe, policy.DescriptionsAvailable);
            Assert.Equal(describe, policy.AdvanceFactsAvailable);
            Assert.Equal(!pedia, policy.ShowStandardAdvanceFacts);
            Assert.Equal(!scenario || describe, source.Description(EncyclopediaKind.Advance, 0, scenario).Text is not null);
            Assert.True(source.Policy(EncyclopediaKind.Concept, scenario).DescriptionsAvailable);
            Assert.Equal("Concept prose\r\n", source.Description(EncyclopediaKind.Concept, 0, scenario).Text);
        }
        var facts = source.AdvanceFacts(15);
        Assert.Equal(describe && !pedia ? 2 : 0, facts.Facts.Count);
        Assert.Equal(describe ? "Expires  " : null, facts.ExpirationPrefix);
        Assert.Equal("Facility", source.ImprovementFacts(1).Text); // Not suppressed by the DESCRIBE gate.
        var same = ClassicGameplayResources.Capture(new(root), Directories, "OPTIONS", new(), Home, Home).Encyclopedia;
        Assert.Equal(new ClassicEncyclopediaPolicy(true, true, true), same.Policy(EncyclopediaKind.Advance, true));
        Assert.Equal(2, same.AdvanceFacts(15).Facts.Count);
    }

    [Fact]
    public void Legacy_resource_envelopes_remain_loadable_without_inventing_encyclopedia_absences()
    {
        var current = Capture();
        var oldText = new ClassicTextSnapshot(new(current.Text.Resources.Where(r => !r.Name.StartsWith("DESCRIBE.", StringComparison.Ordinal)
            && !r.Name.StartsWith("PEDIA.", StringComparison.Ordinal))));
        var legacy = new ClassicGameplayResources(current.Working, current.Context, current.ScenarioDirectory, current.MediaHome, oldText, current.Waves);
        byte[] image = ClassicGameplayResourcesCodec.Encode(legacy);
        Assert.Equal("OC2GRC01", Encoding.ASCII.GetString(image, 0, 8));
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.False(restored.Encyclopedia.IsCaptured);
        Assert.Null(restored.Encyclopedia.ScenarioDescribePresent); Assert.Null(restored.Encyclopedia.ScenarioPediaPresent);
        Assert.Throws<InvalidOperationException>(() => restored.Encyclopedia.Policy(EncyclopediaKind.Advance, true));
        Assert.Throws<InvalidOperationException>(() => restored.Encyclopedia.ImprovementFacts(1));
        Assert.Throws<InvalidOperationException>(() => restored.Encyclopedia.Load(new(), _ => "", "Shield"));
    }

    [Fact]
    public void New_scenario_layers_capture_presence_and_keep_previous_text_inputs_frozen()
    {
        Put("home/DESCRIBE.FRE", Describe); Put("home/PEDIA.FRE", Pedia);
        var before = Capture(); string next = Path.Combine(root, "next");
        Directory.CreateDirectory(next); Put("next/DESCRIBE.FRE", "");
        Put("home/DESCRIBE.FRE", "changed after initial selection");
        var after = before.CaptureAdditionalWaves([], next);
        Assert.Equal(before.Context, after.Context);
        Assert.Equal(before.Text.Resources.Count + 2, after.Text.Resources.Count);
        Assert.True(after.Encyclopedia.ScenarioDescribePresent); Assert.False(after.Encyclopedia.ScenarioPediaPresent);
        Assert.Equal("  Literal ^* %STRING0\r\n", after.Encyclopedia.Description(EncyclopediaKind.Advance, 0, true).Text);
        Put("next/PEDIA.FRE", "later");
        Assert.Same(after, after.CaptureAdditionalWaves([], next));
        string absent = Path.Combine(root, "absent");
        var preflight = after.CaptureAdditionalWaves([], absent);
        Directory.CreateDirectory(absent); Put("absent/DESCRIBE.FRE", Describe);
        Assert.False(preflight.Encyclopedia.ScenarioDescribePresent); // First absence survives later directory creation.
        using (var huge = File.Create(Path.Combine(absent, "PEDIA.FRE"))) { huge.SetLength(ClassicTextSnapshotCodec.MaximumFileBytes + 1L); }
        Assert.Throws<InvalidDataException>(() => after.CaptureAdditionalWaves([], absent));
        Assert.Equal(before.Text.Resources.Count + 2, after.Text.Resources.Count);
        var restored = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(preflight));
        Directory.Delete(Home, true); Directory.Delete(Scenario, true); Directory.Delete(next, true); Directory.Delete(absent, true);
        Assert.True(restored.Encyclopedia.IsCaptured); Assert.False(restored.Encyclopedia.ScenarioDescribePresent);
    }

    [Fact]
    public void Missing_saved_working_directory_does_not_rebase_relative_encyclopedia_paths()
    {
        var before = ClassicGameplayResources.Capture(new(root), new(root, "scenario", "home", "FRE"), "OPTIONS", new(), "scenario", "home");
        Directory.Delete(root, true);
        string foreign = Path.Combine(Path.GetTempPath(), "oc2-foreign-encyclopedia-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(foreign);
        try
        {
            File.WriteAllText(Path.Combine(foreign, "DESCRIBE.FRE"), Describe);
            string relative = Path.GetRelativePath(Path.GetPathRoot(root)!, foreign);
            var after = before.CaptureAdditionalWaves([], relative);
            Assert.True(after.Encyclopedia.IsCaptured); Assert.False(after.Encyclopedia.ScenarioDescribePresent);
        }
        finally { Directory.Delete(foreign, true); }
    }

    [Fact]
    public void Retained_text_unions_keep_first_bytes_absences_and_aggregate_limits()
    {
        static ClassicTextResource Row(int i, OwnedList<byte>? bytes) => new("working", "directory", "name" + i, bytes is null ? "" : "resolved" + i, bytes);
        var first = new ClassicTextSnapshot(new([Row(0, new([1])), Row(1, null)]));
        var later = new ClassicTextSnapshot(new([Row(0, new([2])), Row(1, new([3])), Row(2, new([4]))]));
        var union = first.RetainFirst(later);
        Assert.Equal(new byte[] { 1 }, union.Resources.Single(r => r.Name == "name0").Bytes);
        Assert.Null(union.Resources.Single(r => r.Name == "name1").Bytes);
        Assert.Equal(new byte[] { 4 }, union.Resources.Single(r => r.Name == "name2").Bytes);
        Assert.Equal(2, first.Resources.Count);
        var full = new ClassicTextSnapshot(new(Enumerable.Range(0, 128).Select(i => Row(i, null))));
        Assert.Throws<InvalidDataException>(() => full.RetainFirst(new(new([Row(128, null)]))));
        var large = new OwnedList<byte>(new byte[ClassicTextSnapshotCodec.MaximumFileBytes]);
        var left = new ClassicTextSnapshot(new(Enumerable.Range(0, 8).Select(i => Row(i, large))));
        var right = new ClassicTextSnapshot(new(Enumerable.Range(8, 8).Select(i => Row(i, large))));
        Assert.Throws<InvalidDataException>(() => left.RetainFirst(right));
        Assert.Equal(8, left.RetainFirst(left).Resources.Count);
    }
}
