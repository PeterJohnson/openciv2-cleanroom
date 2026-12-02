using OpenCiv2.Core;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class RuleExportStorage : IExportFileStorage
    {
        internal Dictionary<string, byte[]> Files = new(StringComparer.Ordinal);
        internal List<string> Calls = [];
        internal bool FailRead, FailWrite, FailAfterBackup;
        public byte[]? ReadAll(string path)
        {
            Calls.Add("read:" + path);
            if (FailRead) { throw new IOException("input failed"); }
            return Files.TryGetValue(path, out var bytes) ? bytes.ToArray() : null;
        }
        public void ReplaceAll(string path, ReadOnlySpan<byte> bytes)
        {
            Calls.Add("replace:" + path);
            if (FailWrite) { throw new IOException("output failed"); }
            Files[path] = bytes.ToArray();
        }
        public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes)
        {
            Calls.Add("backup:" + path + ":" + backupPath);
            if (FailWrite) { throw new IOException("output failed"); }
            Files[backupPath] = Files[path].ToArray();
            if (FailAfterBackup) { throw new IOException("publication failed after backup"); }
            Files[path] = bytes.ToArray();
        }
    }
    private static byte[] RuleFileSource(string comment) => ByteText(comment + "\r\n@CIVILIZE\r\nold\r\n\r\n@OTHER\r\nkeep\r\n");

    // S04 §8 / X01: source selection precedes prepared, coherent publication.
    private static void ClassicRuleFileDestinations()
    {
        var rules = EditableAdvances(); var before = rules.Snapshot();
        foreach (var kind in Enum.GetValues<ClassicRuleFileKind>())
        {
            var storage = new RuleExportStorage();
            byte[] home = RuleFileSource("home"), scenario = RuleFileSource("scenario"), backup = [7, 8, 9];
            storage.Files["HOME\\RULES.GER"] = home;
            string directory = kind == ClassicRuleFileKind.HomeBackup ? "HOME" : "SCENARIO";
            if (kind == ClassicRuleFileKind.ReplaceScenario) { storage.Files["SCENARIO\\RULES.GER"] = scenario; }
            storage.Files[directory + "\\RULES.BAK"] = backup;
            var prepared = ClassicRuleFile.PrepareAdvances(storage, rules, directory, "HOME", "GER");
            Equal(kind, prepared.Kind);
            Equal(kind == ClassicRuleFileKind.ReplaceScenario ? "SCENARIO\\RULES.GER" : "HOME\\RULES.GER", prepared.Source);
            Equal(directory + (kind == ClassicRuleFileKind.HomeBackup ? "\\RULES.BAK" : "\\RULES.GER"), prepared.Destination);
            Equal(kind == ClassicRuleFileKind.ReplaceScenario ? "SCENARIO\\RULES.BAK" : null, prepared.Backup);
            Equal(before, rules.Snapshot()); BytesEqual(home, storage.Files["HOME\\RULES.GER"]);
            BytesEqual(backup, storage.Files[directory + "\\RULES.BAK"]);
            Sequence(kind == ClassicRuleFileKind.NewScenario
                ? new[] { "read:SCENARIO\\RULES.GER", "read:HOME\\RULES.GER" }
                : new[] { "read:" + prepared.Source }, storage.Calls);
            ClassicRuleFile.Publish(storage, prepared);
            BytesEqual(prepared.Bytes.ToArray(), storage.Files[prepared.Destination]);
            BytesEqual(home, storage.Files["HOME\\RULES.GER"]);
            if (kind != ClassicRuleFileKind.HomeBackup)
            { BytesEqual(kind == ClassicRuleFileKind.NewScenario ? backup : scenario, storage.Files[directory + "\\RULES.BAK"]); }
            Equal(before, rules.Snapshot());
        }
        var sensitive = new RuleExportStorage(); sensitive.Files["HOME\\RULES.TXT"] = RuleFileSource("upper");
        sensitive.Files["home\\RULES.TXT"] = RuleFileSource("lower");
        Equal(ClassicRuleFileKind.ReplaceScenario, ClassicRuleFile.PrepareAdvances(sensitive, rules, "home", "HOME").Kind);
        Sequence(new[] { "read:home\\RULES.TXT" }, sensitive.Calls);
        var slash = new RuleExportStorage(); slash.Files["home/RULES.TXT"] = RuleFileSource("slash");
        Equal("home/RULES.BAK", ClassicRuleFile.PrepareAdvances(slash, rules, "home/", "home/").Destination);
    }

    private static void ClassicRuleFilePreparationFailures()
    {
        var rules = EditableAdvances();
        foreach (string extension in new[] { "", "BAK", "bak", "../TXT", "a\\TXT", "bad\0", "TXT:stream", ".TXT" })
        {
            var invalid = new RuleExportStorage();
            Throws<ArgumentException>(() => ClassicRuleFile.PrepareAdvances(invalid, rules, "S", "H", extension));
            Equal(0, invalid.Calls.Count);
        }
        foreach (string directory in new[] { "", "bad\0" })
        {
            var invalid = new RuleExportStorage();
            Throws<ArgumentException>(() => ClassicRuleFile.PrepareAdvances(invalid, rules, directory, "H"));
            Throws<ArgumentException>(() => ClassicRuleFile.PrepareAdvances(invalid, rules, "S", directory));
            Equal(0, invalid.Calls.Count);
        }
        var absent = new RuleExportStorage();
        Throws<FileNotFoundException>(() => ClassicRuleFile.PrepareAdvances(absent, rules, "S", "H"));
        Sequence(new[] { "read:S\\RULES.TXT", "read:H\\RULES.TXT" }, absent.Calls);
        var failed = new RuleExportStorage { FailRead = true };
        Throws<IOException>(() => ClassicRuleFile.PrepareAdvances(failed, rules, "S", "H"));
        Sequence(new[] { "read:S\\RULES.TXT" }, failed.Calls); // Failed reads are not absence.
        var malformed = new RuleExportStorage(); malformed.Files["S\\RULES.TXT"] = ByteText("no section");
        malformed.Files["H\\RULES.TXT"] = RuleFileSource("valid fallback"); malformed.Files["S\\RULES.BAK"] = [9];
        var editor = new AdvanceRuleEditor(rules); editor.Rename(0, "Accepted"); editor.Apply(); var committed = rules.Snapshot();
        Throws<InvalidDataException>(() => ClassicRuleFile.PrepareAdvances(malformed, rules, "S", "H"));
        Sequence(new[] { "read:S\\RULES.TXT" }, malformed.Calls);
        Equal(committed, rules.Snapshot()); Equal(false, editor.IsOpen); BytesEqual([9], malformed.Files["S\\RULES.BAK"]);
        malformed.Files["S\\RULES.TXT"] = RuleFileSource("valid source"); malformed.Calls.Clear();
        var unicode = new AdvanceRuleEditor(rules); unicode.Rename(0, "世界"); unicode.Apply();
        committed = rules.Snapshot();
        Throws<ContentException>(() => ClassicRuleFile.PrepareAdvances(malformed, rules, "S", "H"));
        Sequence(new[] { "read:S\\RULES.TXT" }, malformed.Calls); Equal(committed, rules.Snapshot());
        BytesEqual([9], malformed.Files["S\\RULES.BAK"]);
    }

    private static void ClassicRuleFilePublicationFailures()
    {
        var rules = EditableAdvances(); var editor = new AdvanceRuleEditor(rules); editor.Rename(0, "Accepted"); editor.Apply();
        var committed = rules.Snapshot();
        foreach (bool home in new[] { false, true })
        {
            var storage = new RuleExportStorage { FailWrite = true };
            byte[] original = RuleFileSource("original"), backup = [5];
            storage.Files["S\\RULES.TXT"] = original; storage.Files["S\\RULES.BAK"] = backup;
            var prepared = ClassicRuleFile.PrepareAdvances(storage, rules, "S", home ? "S" : "H");
            Throws<IOException>(() => ClassicRuleFile.Publish(storage, prepared));
            Equal(home ? ClassicRuleFileKind.HomeBackup : ClassicRuleFileKind.ReplaceScenario, prepared.Kind);
            BytesEqual(original, storage.Files["S\\RULES.TXT"]); BytesEqual(backup, storage.Files["S\\RULES.BAK"]);
            Equal(committed, rules.Snapshot());
            storage.FailWrite = false; storage.FailAfterBackup = !home;
            if (!home)
            {
                Throws<IOException>(() => ClassicRuleFile.Publish(storage, prepared));
                BytesEqual(original, storage.Files["S\\RULES.TXT"]); BytesEqual(original, storage.Files["S\\RULES.BAK"]);
            }
            storage.FailAfterBackup = false;
            // A prepared write owns bytes and context, not a live rule table or input buffer.
            rules.Advances[0] = rules.Advances[0] with { Identity = rules.Advances[0].Identity with { Name = "Later" } };
            original[0] = (byte)'X';
            ClassicRuleFile.Publish(storage, prepared);
            BytesEqual(prepared.Bytes.ToArray(), storage.Files[prepared.Destination]);
            rules.Advances[0] = committed.Advances[0];
        }
    }
}
