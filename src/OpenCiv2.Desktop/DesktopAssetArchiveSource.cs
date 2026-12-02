using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;

/// <summary>Bounded native first-read initialization of one selected sheet. Accepted
/// state takes precedence; this read never publishes or writes a source file.</summary>
internal sealed class DesktopAssetArchiveSource(DesktopClassicGameplayContent content)
{
    private readonly SourceStorage storage = new();
    internal ClassicAssetArchive Read(RuleAssetInspection selection)
    {
        var archive = content.Resources.Graphics;
        var kind = selection.Target.Kind;
        string sheet = ClassicAssetLayout.SheetName(kind);
        if (archive.Family(sheet) is not null)
        { return archive; }
        var source = ClassicAssetFile.Load(storage, kind, selection.Files.Scenario,
            selection.Files.Home, ClassicAssetPalette.Create());
        var palette = Enumerable.Range(0, 256).Select(i => source.Sheet.Color((byte)i)).ToArray();
        return archive.With(new(ClassicAssetFamily.Load(kind, source.Sheet), palette));
    }
    private sealed class SourceStorage : IBackupFileStorage
    {
        private readonly ClassicStorage storage = new(Directory.GetCurrentDirectory());
        public byte[]? ReadAll(string path)
        {
            using var stream = storage.OpenReadStream("", path, out _);
            if (stream is null)
            { return null; }
            if (stream.Length > ClassicAssetImport.MaximumBytes)
            { throw new InvalidDataException("Asset source exceeds its byte limit"); }
            byte[] bytes = new byte[checked((int)stream.Length)];
            stream.ReadExactly(bytes);
            if (stream.ReadByte() != -1)
            { throw new IOException("Asset source changed during capture"); }
            return bytes;
        }
        public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes)
            => throw new InvalidOperationException("Asset import does not write files");
    }
}
