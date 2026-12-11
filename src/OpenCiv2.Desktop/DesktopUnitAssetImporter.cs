using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

/// <summary>Native S04 owner binding. Accepted state wins over source files. A first
/// import initializes UNITS through bounded classic fallback, without publishing that read.</summary>
internal sealed class DesktopUnitAssetImporter : IUnitAssetImporter, IUnitAssetPreviewSource, IRuleAssetExporter, IPixelAssetEditor, IPixelAssetPreviewSource
{
    private readonly DesktopAssetArchiveSource source;
    private readonly DesktopPixelAssets pixels;
    private readonly IRuleAssetExporter exporter;
    private readonly IUnitAssetImporter port;
    private DesktopUnitAssetImporter(SinglePlayerGame game, DesktopClassicGameplayContent content)
    { pixels = new(game, content); source = new(content); port = game.UnitAssetImporter(new(source.Read, content.PublishGraphics)); exporter = game.RuleAssetExporter(new(source.Read, new DesktopAssetExportStorage())); }
    internal static IUnitAssetImporter? Bind(SinglePlayerGame game, DesktopClassicGameplayContent? content)
        => content is null ? null : new DesktopUnitAssetImporter(game, content);
    public RuleAssetInspection? Inspect(int row) => port.Inspect(row);
    public UnitAssetImportResult Apply(UnitAssetImportEdit edit) => port.Apply(edit);
    public PixelAssetResult Apply(PixelAssetEdit edit) => pixels.Apply(edit);
    RuleAssetInspection? IPixelAssetEditor.Inspect(RuleAssetRequest request) => pixels.Inspect(request);
    public PixelAssetPreview OpenPixels(RuleAssetInspection selection) => pixels.OpenPixels(selection);
    public RuleAssetExportResult Export(RuleAssetExportEdit edit) => exporter.Export(edit);
    RuleAssetInspection? IRuleAssetExporter.Inspect(RuleAssetRequest request) => exporter.Inspect(request);
    public UnitAssetPreview Preview(RuleAssetInspection selection, ClassicAssetSelection image)
    {
        if (port.Inspect(selection.Request.Row) is not { } current || current != selection)
        { return new(new(false, "stale_editor")); }
        if (image.Bytes.Count > ClassicAssetImport.MaximumBytes)
        { return new(new(false, "invalid_image")); }
        ClassicAssetArchive archive;
        try
        { archive = source.Read(current); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { return new(new(false, "asset_source_failed")); }
        try
        {
            return new(new(true, ""), ClassicAssetImport.Open(ClassicAssetKind.Unit, image.Path, image.Bytes.ToArray(), archive.Family("UNITS")!.Palette.ToArray()));
        }
        catch (Exception error) when (error is InvalidDataException or ArgumentException)
        { return new(new(false, "invalid_image")); }
    }
}
