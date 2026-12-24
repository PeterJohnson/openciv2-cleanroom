using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using Xunit;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Base.Tests;

/// <summary>F03 native text semantics and OC2TXT01 replay dependencies; authored inputs, not original captures.</summary>
public sealed class ClassicTextCaptureTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "oc2-text-capture-" + Guid.NewGuid().ToString("N"));
    public ClassicTextCaptureTests() => Directory.CreateDirectory(root);
    public void Dispose() => Directory.Delete(root, recursive: true);
    private void Put(string name, string text) => File.WriteAllBytes(Path.Combine(root, name), Encoding.Latin1.GetBytes(text));
    private static string Read(OpenedText opened)
    {
        Assert.NotNull(opened.Stream);
        try { return Encoding.Latin1.GetString(opened.Stream.Read().Characters.ToArray()); }
        finally { opened.Stream.Close(); }
    }
    [Fact]
    public void Captured_section_and_file_fallback_survive_removed_sources()
    {
        string home = Path.Combine(root, "Home"), scenario = Path.Combine(root, "Scenario");
        Directory.CreateDirectory(home); Directory.CreateDirectory(scenario);
        Put("Home/GaMe.TxT", "@ONE\r\nhome\r\n@TWO\r\nfallback\r\n");
        Put("Scenario/game.txt", "@ONE\r\nscenario\r\n");
        Put("Home/CITY.TXT", "@NAMES\r\nsettlement\r\n");
        var native = new ClassicStorage(root); var capture = new ClassicTextCapture(native);
        string[] Exercise(Func<string, string, OpenedText> open)
        {
            using var reader = new ClassicReader(new(), new(root, scenario, home), new(open), TextCase.Ascii);
            var result = new List<string>();
            foreach (var (file, section) in new[] { ("GAME", "ONE"), ("GAME", "TWO"), ("CITY", "NAMES") })
            {
                Assert.True(reader.Open(file, Encoding.ASCII.GetBytes(section)));
                Assert.True(reader.NextLine()); result.Add(Encoding.Latin1.GetString(reader.Line));
            }
            return result.ToArray();
        }
        string[] expected = Exercise(capture.Open);
        Assert.Equal(new[] { "scenario", "fallback", "settlement" }, expected);
        var snapshot = capture.Capture(); Assert.Equal(4, snapshot.Resources.Count);
        Assert.Contains(snapshot.Resources, r => r.Directory == scenario && r.Name == "CITY.TXT" && r.Bytes is null);
        Put("Scenario/CITY.TXT", "@NAMES\nnew file\n"); Put("Home/GaMe.TxT", "@TWO\nchanged\n");
        Assert.Equal(expected, Exercise(capture.Open)); // First lookup owns both bytes and absence.
        byte[] image = ClassicTextSnapshotCodec.Encode(snapshot);
        var restored = ClassicTextSnapshotCodec.Decode(image);
        Assert.Equal(image, ClassicTextSnapshotCodec.Encode(restored)); Array.Fill(image, (byte)0);
        Directory.Delete(home, true); Directory.Delete(scenario, true);
        Assert.Equal(expected, Exercise((directory, name) => restored.Open(native.Working, directory, name)));
        Assert.Throws<InvalidDataException>(() => restored.Open(native.Working, home, "UNDECLARED.TXT"));
    }
    [Fact]
    public void Captured_streams_match_native_physical_seek_windows_and_controls()
    {
        Put("text.txt", new string('x', 253) + "\r\nY\rZ\n");
        var disk = new ClassicStorage(root); var capture = new ClassicTextCapture(disk);
        var original = new ClassicTextFiles(disk).Open(".", "text.txt"); var copied = capture.Open(".", "text.txt");
        Assert.Equal(original.Path, copied.Path);
        Assert.NotNull(original.Stream); Assert.NotNull(copied.Stream);
        foreach (long offset in new long[] { 0, 253, 254, 255, 999, (long)int.MaxValue + 100, -1, 0 })
        {
            Assert.Equal(original.Stream.Seek(offset), copied.Stream.Seek(offset));
            Assert.Equal(original.Stream.Read(), copied.Stream.Read());
        }
        original.Stream.Close(); copied.Stream.Close(); copied.Stream.Close();
        Assert.Throws<ObjectDisposedException>(() => copied.Stream.Read());
        Assert.Equal(new string('x', 253) + "\n", Read(capture.Open(".", "text.txt")));
        foreach (byte control in new byte[] { 0, 26 })
        {
            string name = "control" + control; File.WriteAllBytes(Path.Combine(root, name), [65, control, 66]);
            var first = new ClassicTextFiles(disk).Open(".", name); var second = capture.Open(".", name);
            Assert.NotNull(first.Stream); Assert.NotNull(second.Stream);
            try
            {
                for (int i = 0; i < 2; ++i)
                { Assert.Equal(Assert.Throws<TextException>(() => first.Stream.Read()).Fault, Assert.Throws<TextException>(() => second.Stream.Read()).Fault); }
            }
            finally { first.Stream.Close(); second.Stream.Close(); }
        }
    }
    [Fact]
    public void Relative_lookups_keep_working_context_and_native_alias_resolution()
    {
        string other = Path.Combine(root, "Other"); Directory.CreateDirectory(other);
        Put("Data.Txt", "first\n"); Put("Other/Data.Txt", "second\n");
        var native = new ClassicStorage(root); var capture = new ClassicTextCapture(native);
        Assert.Equal("first\n", Read(capture.Open(".", "DATA.TXT")));
        // Replay keys use the canonical working directory, even when TMPDIR crosses a symlink.
        string firstWorking = native.Working;
        native.ChangeDirectory(other);
        Assert.Equal("second\n", Read(capture.Open(".", "DATA.TXT")));
        var saved = ClassicTextSnapshotCodec.Decode(ClassicTextSnapshotCodec.Encode(capture.Capture()));
        Assert.Equal("first\n", Read(saved.Open(firstWorking, ".", "DATA.TXT")));
        Assert.Equal("second\n", Read(saved.Open(native.Working, ".", "DATA.TXT")));
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(Path.Combine(other, "nested")); Directory.CreateSymbolicLink(Path.Combine(root, "link"), Path.Combine(other, "nested"));
            var linked = new ClassicTextCapture(new(root));
            Assert.Equal("second\n", Read(linked.Open(".", "link\\..\\DATA.TXT")));
            var image = linked.Capture(); Directory.Delete(Path.Combine(root, "link"));
            Assert.Equal("second\n", Read(image.Open(firstWorking, ".", "link\\..\\DATA.TXT")));
        }
    }
    [Fact]
    public void Capture_limits_reject_export_without_blocking_native_reads()
    {
        var capture = new ClassicTextCapture(new(root));
        for (int i = 0; i < ClassicTextSnapshotCodec.MaximumFiles; ++i) { Assert.Null(capture.Open(".", "missing" + i).Stream); }
        Put("last.txt", "live\n"); Assert.Equal("live\n", Read(capture.Open(".", "last.txt")));
        Assert.False(capture.Valid); Assert.Throws<InvalidOperationException>(() => capture.Capture());
        Put("later.txt", "still running\n"); Assert.Equal("still running\n", Read(capture.Open(".", "later.txt")));
        using (var huge = File.Create(Path.Combine(root, "huge.txt")))
        { huge.Write("prefix\n"u8); huge.SetLength(ClassicTextSnapshotCodec.MaximumFileBytes + 1); }
        var oversized = new ClassicTextCapture(new(root));
        Assert.Equal("prefix\n", Read(oversized.Open(".", "huge.txt"))); Assert.False(oversized.Valid);
        Assert.Throws<InvalidOperationException>(() => oversized.Capture());
    }
    [Fact]
    public void Snapshot_codec_checks_owned_data_canonical_order_and_bounded_lengths()
    {
        var entry = new ClassicTextResource("working", "directory", "a", "resolved", new([65, 0, 255]));
        var snapshot = new ClassicTextSnapshot(new([entry with { Name = "b", Bytes = new([]) }, entry,
            entry with { Name = "c", Bytes = null, ResolvedPath = "" }]));
        byte[] bytes = ClassicTextSnapshotCodec.Encode(snapshot); var decoded = ClassicTextSnapshotCodec.Decode(bytes);
        Assert.Equal(new[] { "a", "b", "c" }, decoded.Resources.Select(r => r.Name));
        Assert.Equal(bytes, ClassicTextSnapshotCodec.Encode(decoded));
        Assert.Empty(decoded.Resources[1].Bytes!); Assert.Null(decoded.Resources[2].Bytes);
        Assert.Throws<InvalidDataException>(() => new ClassicTextSnapshot(new([entry, entry])));
        Assert.Throws<InvalidDataException>(() => new ClassicTextSnapshot(new([entry with { Bytes = null }])));
        Assert.Throws<InvalidDataException>(() => new ClassicTextSnapshot(new([entry with { ResolvedPath = "" }])));
        Assert.Throws<InvalidDataException>(() => new ClassicTextSnapshot(new([entry with { Working = "bad\0path" }])));
        var huge = new OwnedList<byte>(new byte[ClassicTextSnapshotCodec.MaximumFileBytes]);
        Assert.Throws<InvalidDataException>(() => new ClassicTextSnapshot(new(Enumerable.Range(0, 17).Select(i => entry with { Name = i.ToString(), Bytes = huge }))));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8), 129));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(12), int.MaxValue));
        int name = 12 + 4 + 2 * entry.Working.Length + 4 + 2 * entry.Directory.Length;
        Reject(b => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(name + 4), 'z'));
        int length = name + 4 + 2 * entry.Name.Length + 4 + 2 * entry.ResolvedPath.Length;
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(length), -2));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(length), int.MaxValue));
        bytes[^1] ^= 1; Assert.Throws<InvalidDataException>(() => ClassicTextSnapshotCodec.Decode(bytes));
        void Reject(Action<byte[]> change)
        {
            byte[] bad = (byte[])bytes.Clone(); change(bad); SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Assert.Throws<InvalidDataException>(() => ClassicTextSnapshotCodec.Decode(bad));
        }
    }
}
