using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

/// <summary>Native S04 owner binding. Accepted state wins over source files. A first
/// import initializes UNITS through bounded classic fallback, without publishing that read.</summary>
internal sealed class DesktopUnitAssetImporter : IUnitAssetImporter, IUnitAssetPreviewSource
{
    private readonly DesktopClassicGameplayContent content;
    private readonly SourceStorage storage = new();
    private readonly IUnitAssetImporter port;
    private DesktopUnitAssetImporter(SinglePlayerGame game, DesktopClassicGameplayContent content)
    { this.content = content; port = game.UnitAssetImporter(new(Read, content.PublishGraphics)); }
    internal static IUnitAssetImporter? Bind(SinglePlayerGame game, DesktopClassicGameplayContent? content)
        => content is null ? null : new DesktopUnitAssetImporter(game, content);
    public RuleAssetInspection? Inspect(int row) => port.Inspect(row);
    public UnitAssetImportResult Apply(UnitAssetImportEdit edit) => port.Apply(edit);
    public UnitAssetPreview Preview(RuleAssetInspection selection, ClassicAssetSelection image)
    {
        if (port.Inspect(selection.Request.Row) is not { } current || current != selection)
        { return new(new(false, "stale_editor")); }
        if (image.Bytes.Count > ClassicAssetImport.MaximumBytes)
        { return new(new(false, "invalid_image")); }
        ClassicAssetArchive archive;
        try
        { archive = Read(current); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { return new(new(false, "asset_source_failed")); }
        try
        {
            return new(new(true, ""), ClassicAssetImport.Open(ClassicAssetKind.Unit, image.Path, image.Bytes.ToArray(), archive.Family("UNITS")!.Palette.ToArray()));
        }
        catch (Exception error) when (error is InvalidDataException or ArgumentException)
        { return new(new(false, "invalid_image")); }
    }
    private ClassicAssetArchive Read(RuleAssetInspection selection)
    {
        var archive = content.Resources.Graphics;
        if (archive.Family("UNITS") is not null)
        { return archive; }
        var source = ClassicAssetFile.Load(storage, ClassicAssetKind.Unit, selection.Files.Scenario,
            selection.Files.Home, ClassicAssetPalette.Create());
        var palette = Enumerable.Range(0, 256).Select(i => source.Sheet.Color((byte)i)).ToArray();
        return archive.With(new(ClassicAssetFamily.Load(ClassicAssetKind.Unit, source.Sheet), palette));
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
