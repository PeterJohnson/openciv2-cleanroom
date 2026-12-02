using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class CosmicDraftStream(byte[] bytes, int failure = -1) : ITextStream
    {
        private readonly MemoryTextStream inner = new(bytes);
        internal int Reads, Closes;
        public TextRead Read() => ++Reads == failure ? new(TextReadStatus.Failure, new([])) : inner.Read();
        public bool Seek(long offset) => inner.Seek(offset);
        public void Close() { ++Closes; inner.Close(); }
    }
    private sealed class CosmicDraftFiles
    {
        internal readonly Dictionary<string, byte[]> Files = new(StringComparer.Ordinal);
        internal readonly List<string> Opens = [];
        internal readonly List<CosmicDraftStream> Streams = [];
        internal int DescriptionFailure = -1;
        internal OpenedText Open(string directory, string name)
        {
            string path = directory + "\\" + name; Opens.Add(path);
            if (!Files.TryGetValue(path, out var bytes)) { return new(); }
            var stream = new CosmicDraftStream(bytes, name.StartsWith("DEBUG", StringComparison.Ordinal) ? DescriptionFailure : -1);
            Streams.Add(stream); return new(path, stream);
        }
    }
    private static byte[] CosmicDraftResource(int count = 22) => ByteText("@COSMIC\r\n" + string.Concat(
        CosmicOutputValues.Take(count).Select((v, i) => (i == 3 ? "7" : v.ToString(System.Globalization.CultureInfo.InvariantCulture)) + "; rule\r\n")));
    private static byte[] CosmicDescriptions(int count = 22, string ending = "")
        => ByteText("@EDITCOSMIC\r\n" + string.Concat(Enumerable.Range(0, count).Select(i => $" \tDescription {i}\t \r\n")) + ending);
    private static void CosmicRuleDraftLoading()
    {
        var files = new CosmicDraftFiles(); files.Files["S\\RULES.FRE"] = CosmicDraftResource(); files.Files["H\\DEBUG.FRE"] = CosmicDescriptions(23);
        var workspace = new TextWorkspace(); var directories = new TextDirectories("W", "S", "H", "FRE");
        var live = CosmicOutputDraft() with { RoadMovementMultiplier = 255, FoodBoxRows = 11 };
        using var reader = new ClassicReader(workspace, directories, new(files.Open), TextCase.Ascii);
        var loaded = ClassicCosmicDraft.Load(reader, TextCase.Ascii, live);
        Equal(live, loaded.Editor.Saved); Equal(CosmicOutputDraft() with { FoodBoxRows = 8 }, loaded.Editor.Draft);
        Equal(22, loaded.Descriptions.Count); Equal("Description 0", loaded.Descriptions[0].Text); Equal("Description 21", loaded.Descriptions[21].Text);
        Equal(CosmicRuleParameter.RoadMovementMultiplier, loaded.Descriptions[0].Parameter);
        Equal(CosmicRuleParameter.FundamentalismScienceCapTenths, loaded.Descriptions[21].Parameter);
        Equal(new CosmicRuleDraftRow(CosmicRuleParameter.RoadMovementMultiplier, 255, 3, 1, 10), loaded.Editor.Read(CosmicRuleParameter.RoadMovementMultiplier));
        Equal(11, loaded.Editor.Read(CosmicRuleParameter.FoodBoxRows).Saved); Equal(8, loaded.Editor.Read(CosmicRuleParameter.FoodBoxRows).Value);
        Sequence(new[] { "S\\RULES.FRE", "S\\DEBUG.FRE", "H\\DEBUG.FRE" }, files.Opens);
        Equal("W", directories.Working); Equal("S", directories.Search); Equal("H\\DEBUG.FRE", reader.SourcePath); Equal(false, reader.IsOpen);
        Equal("Description 21", ClassicText.DecodeWindows1252(workspace.Line)); Equal(0, workspace.Cursor);
        Equal(23, files.Streams[1].Reads); Equal(true, files.Streams.All(s => s.Closes == 1));
        loaded.Editor.SetValue(CosmicRuleParameter.RoadMovementMultiplier, 10); Equal("Description 0", loaded.Descriptions[0].Text);
        Equal(255, live.RoadMovementMultiplier); Equal(11, live.FoodBoxRows);
    }
    private static void CosmicRuleDraftDescriptions()
    {
        foreach (string ending in new[] { "", "\r\nignored\r\n", " \tab \t\r\nignored\r\n" })
        {
            var files = new CosmicDraftFiles(); files.Files["H\\RULES.TXT"] = CosmicDraftResource(); files.Files["S\\DEBUG.TXT"] = CosmicDescriptions(2, ending);
            var workspace = new TextWorkspace(); using var reader = new ClassicReader(workspace, new("W", "S", "H"), new(files.Open), TextCase.Ascii);
            var loaded = ClassicCosmicDraft.Load(reader, TextCase.Ascii, CosmicOutputDraft());
            Equal(2, loaded.Descriptions.Count); Equal(4, files.Streams[1].Reads); Equal(false, reader.IsOpen);
            Equal(ending.StartsWith(" \t", StringComparison.Ordinal) ? "ab" : "", ClassicText.DecodeWindows1252(workspace.Line));
            Sequence(new[] { "S\\RULES.TXT", "H\\RULES.TXT", "S\\DEBUG.TXT" }, files.Opens);
        }
        // EOF and an I/O read failure both retain F03's empty-line/closed-stream result.
        foreach (int failure in new[] { -1, 2, 3 })
        {
            var files = new CosmicDraftFiles { DescriptionFailure = failure }; files.Files["H\\RULES.TXT"] = CosmicDraftResource(); files.Files["H\\DEBUG.TXT"] = CosmicDescriptions(failure == -1 ? 0 : 22);
            var workspace = new TextWorkspace(); using var reader = new ClassicReader(workspace, new("W", "H", "H"), new(files.Open), TextCase.Ascii);
            var loaded = ClassicCosmicDraft.Load(reader, TextCase.Ascii, CosmicOutputDraft());
            Equal(failure == 3 ? 1 : 0, loaded.Descriptions.Count); Equal(false, reader.IsOpen); Equal(0, workspace.Line.Length);
            Equal(true, files.Streams.All(s => s.Closes == 1));
        }
        // F03's 254-character window splits one long physical description into two rows.
        var split = new CosmicDraftFiles(); split.Files["H\\RULES.TXT"] = CosmicDraftResource(); split.Files["H\\DEBUG.TXT"] = ByteText("@EDITCOSMIC\n" + new string('x', 260) + "\n\n");
        using var splitReader = new ClassicReader(new(), new("H", "H", "H"), new(split.Open), TextCase.Ascii);
        var draft = ClassicCosmicDraft.Load(splitReader, TextCase.Ascii, CosmicOutputDraft());
        Equal(2, draft.Descriptions.Count); Equal(new string('x', 254), draft.Descriptions[0].Text); Equal("xxxxxx", draft.Descriptions[1].Text);
    }
    private static void CosmicRuleDraftAdmission()
    {
        foreach (int missing in new[] { 0, 1, 2, 3 })
        {
            var files = new CosmicDraftFiles();
            if (missing != 0) { files.Files["H\\RULES.TXT"] = missing == 2 ? "@OTHER\n"u8.ToArray() : CosmicDraftResource(); }
            if (missing != 1) { files.Files["H\\DEBUG.TXT"] = missing == 3 ? "@OTHER\n"u8.ToArray() : CosmicDescriptions(); }
            var live = CosmicOutputDraft(); using var reader = new ClassicReader(new(), new("W", "H", "H"), new(files.Open), TextCase.Ascii);
            Throws<InvalidDataException>(() => ClassicCosmicDraft.Load(reader, TextCase.Ascii, live));
            Equal(false, reader.IsOpen); Equal(true, files.Streams.All(s => s.Closes == 1)); Equal(CosmicOutputDraft(), live);
        }
        foreach (int rows in new[] { 0, 1, 20 })
        {
            var files = new CosmicDraftFiles(); files.Files["H\\RULES.TXT"] = CosmicDraftResource(rows); files.Files["H\\DEBUG.TXT"] = CosmicDescriptions();
            using var reader = new ClassicReader(new(), new("W", "H", "H"), new(files.Open), TextCase.Ascii);
            Throws<TextException>(() => ClassicCosmicDraft.Load(reader, TextCase.Ascii, CosmicOutputDraft()));
            Equal(false, files.Opens.Any(p => p.Contains("DEBUG", StringComparison.Ordinal))); Equal(false, reader.IsOpen);
        }
        // On only the final missing numeric row, the actual F03 cursor can still
        // resolve its previous backed terminator. Do not impose a new row-count check.
        var final = new CosmicDraftFiles(); final.Files["H\\RULES.TXT"] = CosmicDraftResource(21); final.Files["H\\DEBUG.TXT"] = CosmicDescriptions();
        using var lastReader = new ClassicReader(new(), new("H", "H", "H"), new(final.Open), TextCase.Ascii);
        var last = ClassicCosmicDraft.Load(lastReader, TextCase.Ascii, CosmicOutputDraft());
        Equal(0, last.Editor.Draft.FundamentalismScienceCapTenths);
        Throws<ArgumentNullException>(() => new CosmicRuleEditor(null!, CosmicOutputDraft()));
        Throws<ArgumentNullException>(() => new CosmicRuleEditor(CosmicOutputDraft(), null!));
        Throws<ArgumentNullException>(() => ClassicCosmicDraft.Load(null!, TextCase.Ascii, CosmicOutputDraft()));
    }
    private static void CosmicRuleDraftBounds()
    {
        int[] lower = [1, 1, 0, 4, 4, 0, 0, 4, 10, 4, 4, 3, 5, 0, 0, 0, 1, 0, 0, 4, 25, 0];
        int[] upper = [10, 100, 10, 20, 20, 10, 10, 12, 100, 50, 50, 10, 100, 8, 8, 8, 20, 100, 100, 100, 200, 10];
        Equal(22, CosmicConversion.Parameters.Count); Equal(22, CosmicConversion.Parameters.Distinct().Count());
        var live = CosmicOutputDraft(); var editor = new CosmicRuleEditor(live, live); var original = editor.Draft;
        for (int i = 0; i < 22; ++i)
        {
            var parameter = CosmicConversion.Parameters[i]; var row = editor.Read(parameter); Equal(lower[i], row.Minimum); Equal(upper[i], row.Maximum);
            var before = CosmicConversion.Encode(editor.Draft);
            foreach (int value in new[] { int.MinValue, lower[i] - 1, lower[i], (lower[i] + upper[i]) / 2, upper[i], upper[i] + 1, int.MaxValue })
            {
                int expected = Math.Clamp(value, lower[i], upper[i]); Equal(expected, editor.SetValue(parameter, value)); Equal(expected, editor.Read(parameter).Value);
                byte[] changed = before.ToArray(); changed[i] = (byte)expected; BytesEqual(changed, CosmicConversion.Encode(editor.Draft));
            }
        }
        Equal(live, editor.Saved); Equal(live, original);
        var accepted = editor.Draft; Throws<ArgumentOutOfRangeException>(() => editor.SetValue((CosmicRuleParameter)(-1), 1));
        Throws<ArgumentOutOfRangeException>(() => editor.Read((CosmicRuleParameter)22)); Equal(accepted, editor.Draft);
        editor.SetValue(CosmicRuleParameter.FoodBoxRows, 7); Equal(7, editor.Draft.FoodBoxRows);
    }
    private static void CosmicRuleDraftLifecycle()
    {
        var rules = new RuleTables { Cosmic = CosmicOutputDraft() }; var before = rules.Snapshot();
        var defaults = rules.Cosmic with { RoadMovementMultiplier = 9 };
        foreach (bool finish in new[] { false, true })
        {
            var editor = new CosmicRuleEditor(rules.Cosmic, defaults); var old = editor.Draft;
            editor.SetValue(CosmicRuleParameter.RoadMovementMultiplier, 2); editor.SetValue(CosmicRuleParameter.FoodBoxRows, 7);
            Equal(defaults, old); Equal(before, rules.Snapshot());
            if (finish) { Equal(defaults with { RoadMovementMultiplier = 2, FoodBoxRows = 7 }, editor.Finish()); }
            else { editor.Cancel(); }
            Equal(false, editor.IsOpen); Equal(before, rules.Snapshot());
            Throws<InvalidOperationException>(() => editor.SetValue(CosmicRuleParameter.FoodBoxRows, 8));
            Throws<InvalidOperationException>(() => editor.Finish()); Throws<InvalidOperationException>(editor.Cancel);
        }
        // Resource defaults and saved values are immutable captures, not future live reads.
        var pending = new CosmicRuleEditor(rules.Cosmic, defaults); rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 5 };
        Equal(3, pending.Read(CosmicRuleParameter.RoadMovementMultiplier).Saved); Equal(9, pending.Read(CosmicRuleParameter.RoadMovementMultiplier).Value);
        pending.Cancel(); Equal(5, rules.Cosmic.RoadMovementMultiplier);
    }
    private static void CosmicRuleDraftExport()
    {
        var files = new CosmicDraftFiles(); files.Files["H\\RULES.TXT"] = CosmicDraftResource(); files.Files["H\\DEBUG.TXT"] = CosmicDescriptions();
        var rules = new RuleTables { Cosmic = CosmicOutputDraft() with { RoadMovementMultiplier = 6 } }; var before = rules.Snapshot();
        using var reader = new ClassicReader(new(), new("W", "H", "H"), new(files.Open), TextCase.Ascii);
        var loaded = ClassicCosmicDraft.Load(reader, TextCase.Ascii, rules.Cosmic);
        loaded.Editor.SetValue(CosmicRuleParameter.FoodBoxRows, 7); loaded.Editor.SetValue(CosmicRuleParameter.RoadMovementMultiplier, 999);
        var staged = loaded.Editor.Finish(); var storage = new RuleExportStorage { FailWrite = true }; storage.Files["H\\RULES.TXT"] = CosmicOutputSource();
        var prepared = ClassicRuleFile.PrepareCosmic(storage, staged, "H", "H");
        Throws<IOException>(() => ClassicRuleFile.Publish(storage, prepared)); Equal(before, rules.Snapshot()); Equal(false, loaded.Editor.IsOpen);
        storage.FailWrite = false; ClassicRuleFile.Publish(storage, prepared); Equal(before, rules.Snapshot());
        string output = ClassicText.DecodeWindows1252(storage.Files["H\\RULES.BAK"]);
        Equal(true, output.Contains("10      ; comment 0\r\n", StringComparison.Ordinal)); Equal(true, output.Contains("7       ; comment 3\r\n", StringComparison.Ordinal));
    }
}
