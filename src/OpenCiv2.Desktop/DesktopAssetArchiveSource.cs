using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

/// <summary>Bounded native first-read initialization of one selected sheet. Accepted
/// state takes precedence; this read never publishes or writes a source file.</summary>
internal sealed class DesktopAssetArchiveSource(DesktopClassicGameplayContent content)
{
    internal DesktopAssetExportStorage Storage { get; } = new(content.Resources.Artwork);

    private ClassicAssetSnapshot Initialize(RuleAssetInspection selection, ClassicAssetKind kind)
    {
        var sheet = content.Resources.Artwork is { } captured
            ? captured.EditorSheet(ClassicAssetLayout.SheetName(kind))
            : ClassicAssetFile.Load(Storage, kind, selection.Files.Scenario, selection.Files.Home, ClassicAssetPalette.Create()).Sheet;
        return new(ClassicAssetFamily.Load(kind, sheet), Enumerable.Range(0, 256).Select(i => sheet.Color((byte)i)).ToArray());
    }

    internal ClassicAssetArchive Read(RuleAssetInspection selection)
    {
        var archive = content.Resources.Graphics;
        var kind = selection.Target.Kind;
        string sheet = ClassicAssetLayout.SheetName(kind);
        if (archive.Family(sheet) is not null)
        { return archive; }
        return archive.With(Initialize(selection, kind));
    }
    internal ClassicAssetArchive ReadPixels(RuleAssetInspection selection)
    {
        var archive = Read(selection);
        if (archive.Family("UNITS") is null)
        {
            archive = archive.With(Initialize(selection, ClassicAssetKind.Unit));
        }
        var selected = archive.Family(ClassicAssetLayout.SheetName(selection.Target.Kind))!;
        bool needUnit = selected.SheetName is "UNITS" or "CITIES";
        bool needTile = selected.SheetName is "TERRAIN1" or "TERRAIN2" || selection.Target.Kind == ClassicAssetKind.Cursor;
        if (needUnit && selected.UnitBackdrop is null || needTile && selected.TileBackdrop is null)
        {
            var backdrops = content.Resources.Artwork?.EditorSheet("EDITORPT") is { } editor
                ? (Unit: editor.EditorBackdrop(true), Tile: editor.EditorBackdrop(false))
                : ClassicAssetFile.LoadEditorBackdrops(Storage, selection.Files.Home, selected.Palette.ToArray());
            archive = archive.With(new(selected.OpenFamily(), selected.Palette.ToArray(),
                selected.UnitBackdrop ?? (needUnit ? backdrops.Unit : null),
                selected.TileBackdrop ?? (needTile ? backdrops.Tile : null)));
        }
        return archive;
    }
}
