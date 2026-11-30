using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class EventExportStorage : IBackupFileStorage
    {
        internal byte[]? Previous;
        internal byte[]? Written;
        internal bool FailRead, FailWrite;
        internal List<string> Calls = [];
        public byte[]? ReadAll(string path)
        {
            Calls.Add("read:" + path);
            if (FailRead) { throw new IOException("read failed"); }
            return Previous?.ToArray();
        }
        public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes)
        {
            Calls.Add("replace:" + path + ":" + backupPath);
            if (FailWrite) { throw new IOException("publication failed"); }
            Written = bytes.ToArray();
        }
    }
    // S03 §12 / X01: explicit publication follows successful preparation; errors stay errors.
    private static void ClassicEventFilePreparation()
    {
        var state = new EventState { Loaded = true }; var entry = state.Collection.Append();
        entry.Values.Trigger = EventTrigger.Turn; entry.Values.Turn = 42;
        var before = state.Collection.Capture(); var storage = new EventExportStorage();
        ClassicEventFile.Write(storage, state.Collection, EventWriterNames, "GER");
        Sequence(new[] { "read:EVENTS.GER", "replace:EVENTS.GER:EVENTS.BAK" }, storage.Calls);
        BytesEqual(ClassicEventWriter.Encode(state.Collection, EventWriterNames), storage.Written!);
        Equal(true, state.Loaded); Equal(before, state.Collection.Capture());
        storage = new() { Previous = "; keep\n@BEGINEVENTS\nold\n@ENDEVENTS\ntrailer"u8.ToArray() };
        ClassicEventFile.Write(storage, state.Collection, EventWriterNames);
        BytesEqual(ClassicEventWriter.Encode(state.Collection, EventWriterNames, storage.Previous), storage.Written!);
        foreach (string extension in new[] { "", "BAK", "bak", "../TXT", "a\\TXT", "bad\0" })
        {
            storage = new(); Throws<ArgumentException>(() => ClassicEventFile.Write(storage, state.Collection, EventWriterNames, extension));
            Equal(0, storage.Calls.Count); Equal(null, storage.Written);
        }
    }
    private static void ClassicEventFileFailures()
    {
        var state = new EventState(); var entry = state.Collection.Append(); entry.Values.Trigger = EventTrigger.ScenarioLoaded;
        foreach (int failure in Enumerable.Range(0, 3))
        {
            var storage = new EventExportStorage
            {
                FailRead = failure == 0,
                FailWrite = failure == 2,
                Previous = failure == 1 ? "missing markers"u8.ToArray() : null
            };
            var before = state.Collection.Capture();
            if (failure == 1) { Throws<InvalidDataException>(() => ClassicEventFile.Write(storage, state.Collection, EventWriterNames)); }
            else { Throws<IOException>(() => ClassicEventFile.Write(storage, state.Collection, EventWriterNames)); }
            Equal(failure == 2 ? 2 : 1, storage.Calls.Count); Equal(null, storage.Written);
            Equal(before, state.Collection.Capture()); Equal(false, state.Loaded);
        }
    }
}
