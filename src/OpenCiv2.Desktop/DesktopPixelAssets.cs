using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

/// <summary>One owner-bound pixel capability; preview owns its draft and grants no file authority.</summary>
internal sealed class DesktopPixelAssets : IPixelAssetEditor, IPixelAssetPreviewSource
{
    private readonly DesktopAssetArchiveSource source;
    private readonly IPixelAssetEditor port;
    private readonly ClassicPixelColors colors;
    internal DesktopPixelAssets(SinglePlayerGame game, DesktopClassicGameplayContent content)
    {
        source = new(content);
        colors = content.PixelColors;
        port = game.PixelAssetEditor(new(source.ReadPixels, content.PublishGraphics, new DesktopAssetExportStorage()));
    }
    public RuleAssetInspection? Inspect(RuleAssetRequest request) => port.Inspect(request);
    public PixelAssetResult Apply(PixelAssetEdit edit) => port.Apply(edit);
    public PixelAssetPreview OpenPixels(RuleAssetInspection selection)
    {
        if (Inspect(selection.Request) is not { } current || current != selection)
        {
            return new(new(false, "stale_editor"));
        }

        try
        {
            var archive = source.ReadPixels(current);
            var snapshot = archive.Family(ClassicAssetLayout.SheetName(current.Target.Kind))!;
            var sprite = snapshot.OpenFamily().Sprite(current.Target.Kind, current.Target.Cell);
            var marker = archive.Family("UNITS")!.OpenFamily().UnitMarker(current.MarkerRow);
            return new(new(true, ""), archive.Identity,
                new(current.Target.Kind, sprite, marker, colors, snapshot.UnitBackdrop, snapshot.TileBackdrop), snapshot.Palette, sprite);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { return new(new(false, "asset_source_failed")); }
    }
}
