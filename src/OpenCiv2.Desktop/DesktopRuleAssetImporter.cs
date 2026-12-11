using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

/// <summary>Native owner binding for S04 rule-linked bulk imports and inert previews.</summary>
internal sealed class DesktopRuleAssetImporter : IRuleAssetImporter, IRuleAssetPreviewSource, IRuleAssetExporter, IPixelAssetEditor, IPixelAssetPreviewSource
{
    private readonly DesktopAssetArchiveSource source;
    private readonly DesktopPixelAssets pixels;
    private readonly IRuleAssetExporter exporter;
    private readonly IRuleAssetImporter port;
    private DesktopRuleAssetImporter(SinglePlayerGame game, DesktopClassicGameplayContent content)
    { pixels = new(game, content); source = new(content); port = game.RuleAssetImporter(new(source.Read, content.PublishGraphics)); exporter = game.RuleAssetExporter(new(source.Read, new DesktopAssetExportStorage())); }
    internal static IRuleAssetImporter? Bind(SinglePlayerGame game, DesktopClassicGameplayContent? content)
        => content is null ? null : new DesktopRuleAssetImporter(game, content);
    public RuleAssetInspection? Inspect(RuleAssetRequest request) => port.Inspect(request);
    public RuleAssetImportResult Apply(RuleAssetImportEdit edit) => port.Apply(edit);
    public PixelAssetResult Apply(PixelAssetEdit edit) => pixels.Apply(edit);
    RuleAssetInspection? IPixelAssetEditor.Inspect(RuleAssetRequest request) => pixels.Inspect(request);
    public PixelAssetPreview OpenPixels(RuleAssetInspection selection) => pixels.OpenPixels(selection);
    public RuleAssetExportResult Export(RuleAssetExportEdit edit) => exporter.Export(edit);
    public RuleAssetPreview Preview(RuleAssetInspection selection, ClassicAssetSelection image)
    {
        if (port.Inspect(selection.Request) is not { } current || current != selection)
        { return new(new(false, "stale_editor")); }
        if (image.Bytes.Count > ClassicAssetImport.MaximumBytes)
        { return new(new(false, "invalid_image")); }
        ClassicAssetArchive archive;
        try
        { archive = source.Read(current); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { return new(new(false, "asset_source_failed")); }
        var kind = current.Target.Kind;
        try
        {
            return new(new(true, ""), ClassicAssetImport.Open(kind, image.Path, image.Bytes.ToArray(),
                archive.Family(ClassicAssetLayout.SheetName(kind))!.Palette.ToArray()));
        }
        catch (Exception error) when (error is InvalidDataException or ArgumentException)
        { return new(new(false, "invalid_image")); }
    }
}
