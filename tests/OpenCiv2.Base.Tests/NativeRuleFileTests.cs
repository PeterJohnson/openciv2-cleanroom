using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

/// <summary>S04 §8 / X01: actual RULES/BAK outputs with no process-directory mutation.</summary>
public sealed class NativeRuleFileTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "oc2-rule-file-" + Guid.NewGuid().ToString("N"));
    private readonly RuleTables rules = new();
    private string Home => Path.Combine(root, "home");
    private string Scenario => Path.Combine(root, "scenario");
    private static byte[] Source(string tag) => System.Text.Encoding.ASCII.GetBytes(tag + "\r\n@CIVILIZE\r\nold\r\n\r\n@OTHER\r\nretained\r\n");
    public NativeRuleFileTests()
    {
        Directory.CreateDirectory(Home); Directory.CreateDirectory(Scenario);
        for (int i = 0; i < RuleLimits.Advances; ++i)
        { rules.Advances[i] = new() { Identity = new("advance.test." + i, "Advance " + i), Enabled = true, Prerequisites = new([AdvanceReference.None, AdvanceReference.None]) }; }
        var editor = new AdvanceRuleEditor(rules); editor.Rename(0, "Accepted edit"); editor.Apply();
    }
    public void Dispose() => Directory.Delete(root, true);
    private void NoStaging() => Assert.Empty(Directory.GetFiles(root, "*.oc2-tmp-*", SearchOption.AllDirectories));

    [Fact]
    public void Home_edits_replace_only_backup_and_retain_old_reader()
    {
        byte[] home = Source("home"); File.WriteAllBytes(Path.Combine(Home, "Rules.Txt"), home);
        byte[] oldBackup = [1, 2, 3]; string backup = Path.Combine(Home, "rUlEs.BaK"); File.WriteAllBytes(backup, oldBackup);
        using var old = new FileStream(backup, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var storage = new ClassicStorage(root); string cwd = Environment.CurrentDirectory, working = storage.Working;
        var prepared = ClassicRuleFile.PrepareAdvances(storage, rules, Home, Home);
        Assert.Equal(ClassicRuleFileKind.HomeBackup, prepared.Kind); ClassicRuleFile.Publish(storage, prepared);
        Assert.Equal(home, storage.ReadAll(Home + "\\RULES.TXT")); Assert.Equal(prepared.Bytes, storage.ReadAll(Home + "\\RULES.BAK"));
        byte[] retained = new byte[oldBackup.Length]; old.ReadExactly(retained); Assert.Equal(oldBackup, retained);
        Assert.Equal(2, Directory.GetFiles(Home).Length); Assert.Equal(cwd, Environment.CurrentDirectory); Assert.Equal(working, storage.Working); NoStaging();
    }

    [Fact]
    public void New_scenario_uses_home_retains_stale_backup_then_rotates_its_own_rules()
    {
        byte[] home = Source("home"); File.WriteAllBytes(Path.Combine(Home, "RULES.GER"), home);
        byte[] stale = [9]; File.WriteAllBytes(Path.Combine(Scenario, "rules.bak"), stale);
        var storage = new ClassicStorage(root);
        var fresh = ClassicRuleFile.PrepareAdvances(storage, rules, Scenario, Home, "GER");
        Assert.Equal(ClassicRuleFileKind.NewScenario, fresh.Kind); ClassicRuleFile.Publish(storage, fresh);
        Assert.Equal(stale, storage.ReadAll(Scenario + "\\RULES.BAK")); Assert.Equal(home, storage.ReadAll(Home + "\\RULES.GER"));
        using var reader = new FileStream(Path.Combine(Scenario, "RULES.GER"), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var editor = new AdvanceRuleEditor(rules); editor.Rename(0, "Second edit"); editor.Apply();
        var replacement = ClassicRuleFile.PrepareAdvances(storage, rules, Scenario, Home, "GER");
        Assert.Equal(ClassicRuleFileKind.ReplaceScenario, replacement.Kind); ClassicRuleFile.Publish(storage, replacement);
        Assert.Equal(fresh.Bytes, storage.ReadAll(Scenario + "\\RULES.BAK")); Assert.Equal(replacement.Bytes, storage.ReadAll(Scenario + "\\RULES.GER"));
        byte[] retained = new byte[fresh.Bytes.Count]; reader.ReadExactly(retained); Assert.Equal(fresh.Bytes, retained);
        Assert.Equal(2, Directory.GetFiles(Scenario).Length); NoStaging();
    }

    [Fact]
    public void Malformed_source_and_blocked_destinations_preserve_rules_and_files()
    {
        var storage = new ClassicStorage(root); var committed = rules.Snapshot();
        byte[] original = Source("scenario"); File.WriteAllBytes(Path.Combine(Scenario, "RULES.TXT"), original);
        Directory.CreateDirectory(Path.Combine(Scenario, "RULES.BAK"));
        var prepared = ClassicRuleFile.PrepareAdvances(storage, rules, Scenario, Home);
        Assert.Throws<IOException>(() => ClassicRuleFile.Publish(storage, prepared));
        Assert.Equal(original, storage.ReadAll(Scenario + "\\RULES.TXT")); NoStaging();
        var homeBackup = ClassicRuleFile.PrepareAdvances(storage, rules, Scenario, Scenario);
        Assert.Throws<IOException>(() => ClassicRuleFile.Publish(storage, homeBackup));
        Assert.Equal(original, storage.ReadAll(Scenario + "\\RULES.TXT")); Assert.Equal(committed, rules.Snapshot());
        File.WriteAllBytes(Path.Combine(Scenario, "RULES.TXT"), "missing section"u8.ToArray());
        File.WriteAllBytes(Path.Combine(Home, "RULES.TXT"), Source("valid home"));
        Assert.Throws<InvalidDataException>(() => ClassicRuleFile.PrepareAdvances(storage, rules, Scenario, Home));
        Assert.Equal("missing section"u8.ToArray(), storage.ReadAll(Scenario + "\\RULES.TXT"));
        Assert.True(Directory.Exists(Path.Combine(Scenario, "RULES.BAK"))); Assert.Equal(committed, rules.Snapshot()); NoStaging();
    }

    [Fact]
    public void Missing_parent_or_source_is_not_created_and_publication_failure_keeps_accepted_edits()
    {
        var storage = new ClassicStorage(root); var committed = rules.Snapshot();
        Assert.Throws<FileNotFoundException>(() => ClassicRuleFile.PrepareAdvances(storage, rules, Scenario, Home));
        Assert.ThrowsAny<IOException>(() => ClassicRuleFile.PrepareAdvances(storage, rules, Path.Combine(root, "missing"), Home));
        File.WriteAllBytes(Path.Combine(Home, "RULES.TXT"), Source("home"));
        var prepared = ClassicRuleFile.PrepareAdvances(storage, rules, Scenario, Home);
        Directory.Delete(Scenario);
        Assert.ThrowsAny<IOException>(() => ClassicRuleFile.Publish(storage, prepared));
        Assert.False(Directory.Exists(Scenario)); Assert.Equal(committed, rules.Snapshot()); NoStaging();
    }
}
