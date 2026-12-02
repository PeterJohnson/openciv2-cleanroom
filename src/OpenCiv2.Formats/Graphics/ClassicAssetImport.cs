using OpenCiv2.Base;

namespace OpenCiv2.Formats.Graphics;

public enum ClassicAssetImportFormat { Bmp, Gif }

/// <summary>S04 §11. Owned import picker, separate from its outer pixel draft. Filename
/// admission uses classic paths; native adapters translate separators before calling Open.
/// Bulk import changes live sprites without writing files or accepting the outer draft.</summary>
public sealed class ClassicAssetImport
{
    public const int MaximumBytes = IndexedMapSheet.MaxBytes;
    private readonly ClassicAssetSheet sheet;
    public ClassicAssetKind Kind { get; }
    public string SourcePath { get; }
    public string SourceSha256 { get; }
    public ClassicAssetImportFormat Format { get; }
    public OwnedList<uint> Palette { get; }
    public int Count => ClassicAssetLayout.Count(Kind);
    public bool CanImportAll => Kind != ClassicAssetKind.Cursor;
    public int SelectedCell { get; private set; }
    public ClassicIndexedSprite Preview { get; private set; }
    public bool IsOpen { get; private set; } = true;

    private ClassicAssetImport(ClassicAssetKind kind, string path, ReadOnlySpan<byte> bytes,
        ClassicAssetImportFormat format, ClassicAssetSheet sheet)
    {
        Kind = kind;
        SourcePath = path;
        SourceSha256 = ContentIdentity.Sha256(bytes);
        Format = format;
        this.sheet = sheet;
        Palette = new(Enumerable.Range(0, 256).Select(i => sheet.Color((byte)i)));
        Preview = sheet.Extract(kind, 0);
    }

    /// <summary>Family-prefix admission precedes type selection. BMP anywhere in the whole
    /// path wins over GIF; neither requires a final filename extension.</summary>
    public static ClassicAssetImportFormat InspectPath(ClassicAssetKind kind, string path)
    {
        string family = ClassicAssetLayout.SheetName(kind);
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (path.Contains('\0'))
        { throw new ArgumentException("Import path cannot contain NUL", nameof(path)); }
        string upper = path.ToUpperInvariant();
        string name = upper[(upper.LastIndexOf('\\') + 1)..];
        bool terrain = family.StartsWith("TERRAIN", StringComparison.Ordinal);
        string prefix = terrain ? "TERRAIN" : family;
        if (!name.StartsWith(prefix, StringComparison.Ordinal)
            || terrain && (name.Length <= 7 || name[7] is < '0' or > '9' || (name[7] - '0') % 2 != (family == "TERRAIN1" ? 1 : 0)))
        { throw new InvalidDataException("Import filename does not match the selected asset family"); }
        if (upper.Contains(".BMP", StringComparison.Ordinal))
        { return ClassicAssetImportFormat.Bmp; }
        if (upper.Contains(".GIF", StringComparison.Ordinal))
        { return ClassicAssetImportFormat.Gif; }
        throw new InvalidDataException("Import filename does not select BMP or GIF");
    }

    public static ClassicAssetImport Open(ClassicAssetKind kind, string path, ReadOnlySpan<byte> bytes,
        ReadOnlySpan<uint> initializedPalette)
    {
        var format = InspectPath(kind, path);
        if (bytes.Length > MaximumBytes || (format == ClassicAssetImportFormat.Bmp
            ? !bytes.StartsWith("BM"u8) : !bytes.StartsWith("GIF87a"u8) && !bytes.StartsWith("GIF89a"u8)))
        { throw new InvalidDataException("Import bytes do not match the selected image format or byte limit"); }
        return new(kind, path, bytes, format, ClassicAssetSheet.Decode(bytes, initializedPalette));
    }

    public void Select(int cell)
    {
        RequireOpen();
        // X01 permits a prepared replacement: a rejected selection leaves the old preview intact.
        var selected = sheet.Extract(Kind, cell);
        Preview = selected;
        SelectedCell = cell;
    }

    public void ApplySingle(ClassicPixelEditor draft)
    {
        RequireDraft(draft);
        draft.ImportCell(sheet, SelectedCell);
        IsOpen = false;
    }

    /// <summary>Only an explicit confirmation publishes. Keep the live current target supplied
    /// by the owner, independently of the picker's selected source cell. Cursor has no bulk loop,
    /// but direct invocation still refreshes the draft and closes the picker.</summary>
    public int ImportAll(ClassicAssetFamily live, ClassicPixelEditor draft, int currentCell, bool confirmed)
    {
        RequireDraft(draft);
        ArgumentNullException.ThrowIfNull(live);
        _ = live.Sprite(Kind, currentCell); // Validate the entire target before any accepted mutation.
        if (!confirmed)
        { return 0; }
        int changed = live.ImportAll(Kind, sheet);
        draft.RefreshAccepted(live.Sprite(Kind, currentCell));
        IsOpen = false;
        return changed;
    }

    /// <summary>S04's accepted bulk operation for a host with no open pixel draft.
    /// A separate draft, when present, must use the overload that also refreshes it.</summary>
    public int ImportAll(ClassicAssetFamily live, bool confirmed)
    {
        RequireOpen();
        ArgumentNullException.ThrowIfNull(live);
        if (live.SheetName != ClassicAssetLayout.SheetName(Kind))
        { throw new ArgumentException("Import belongs to a different asset family", nameof(live)); }
        if (!confirmed)
        { return 0; }
        int changed = live.ImportAll(Kind, sheet);
        IsOpen = false;
        return changed;
    }

    public void Cancel() { RequireOpen(); IsOpen = false; }
    private void RequireOpen()
    { if (!IsOpen) { throw new InvalidOperationException("Asset import picker is closed"); } }
    private void RequireDraft(ClassicPixelEditor draft)
    {
        RequireOpen();
        ArgumentNullException.ThrowIfNull(draft);
        if (!draft.IsOpen || draft.Kind != Kind)
        { throw new InvalidOperationException("Asset import does not belong to this open pixel draft"); }
    }
}
