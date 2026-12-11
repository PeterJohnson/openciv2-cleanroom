using OpenCiv2.Base;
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
    internal ClassicAssetArchive ReadPixels(RuleAssetInspection selection)
    {
        var archive = Read(selection);
        if (archive.Family("UNITS") is null)
        {
            var units = ClassicAssetFile.Load(storage, ClassicAssetKind.Unit, selection.Files.Scenario,
                selection.Files.Home, ClassicAssetPalette.Create());
            archive = archive.With(new(ClassicAssetFamily.Load(ClassicAssetKind.Unit, units.Sheet),
                Enumerable.Range(0, 256).Select(i => units.Sheet.Color((byte)i)).ToArray()));
        }
        var selected = archive.Family(ClassicAssetLayout.SheetName(selection.Target.Kind))!;
        bool needUnit = selected.SheetName is "UNITS" or "CITIES";
        bool needTile = selected.SheetName is "TERRAIN1" or "TERRAIN2" || selection.Target.Kind == ClassicAssetKind.Cursor;
        if (needUnit && selected.UnitBackdrop is null || needTile && selected.TileBackdrop is null)
        {
            var backdrops = ClassicAssetFile.LoadEditorBackdrops(storage, selection.Files.Home, selected.Palette.ToArray());
            archive = archive.With(new(selected.OpenFamily(), selected.Palette.ToArray(),
                selected.UnitBackdrop ?? (needUnit ? backdrops.Unit : null),
                selected.TileBackdrop ?? (needTile ? backdrops.Tile : null)));
        }
        return archive;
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
