using System.Buffers.Binary;
using OpenCiv2.Base;

namespace OpenCiv2.Formats.Graphics;

/// <summary>P03 §§5, 8, 9 and S04 §§9–11. Owned editable 640×480 source sheet.
/// Pixels use logical classic palette slots; file adapters apply the +10/-10 mapping.</summary>
public sealed class ClassicAssetSheet
{
    public const int Width = 640, Height = 480;
    private readonly byte[] pixels;
    private readonly uint[] palette;

    public ClassicAssetSheet(ReadOnlySpan<byte> pixels, ReadOnlySpan<uint> palette)
    {
        if (pixels.Length != Width * Height)
        { throw new ArgumentException("Expected 640×480 source pixels", nameof(pixels)); }
        if (palette.Length != 256 || palette.ContainsAnyExceptInRange(0u, 0xffffffu))
        { throw new ArgumentException("Expected 256 RGB palette entries", nameof(palette)); }
        this.pixels = pixels.ToArray();
        this.palette = palette.ToArray();
    }

    /// <summary>Imports only slots 10…201; other palette entries come from the caller's
    /// initialized palette. Rejects incomplete/unsupported files without publishing a sheet.</summary>
    public static ClassicAssetSheet Decode(ReadOnlySpan<byte> data, ReadOnlySpan<uint> initializedPalette)
    {
        var result = new ClassicAssetSheet(new byte[Width * Height], initializedPalette);
        var source = IndexedMapSheet.Decode(data);
        int count = 192;
        if (data.StartsWith("BM"u8))
        {
            uint declared = BinaryPrimitives.ReadUInt32LittleEndian(data[46..]);
            if (declared > 256)
            { throw new InvalidDataException("Invalid BMP palette count"); }
            if (declared != 0)
            { count = Math.Min(count, (int)declared); }
        }
        source.CopyPalette(result.palette.AsSpan(10, count));
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            { result.pixels[y * Width + x] = unchecked((byte)(source.Index(x, y) + 10)); }
        }
        return result;
    }

    // A displayed P03 sheet already has its complete indexed palette. S04's
    // external import palette window does not apply when opening that owner.
    private byte? transparentSlot;
    public static ClassicAssetSheet FromArtwork(ReadOnlySpan<byte> data)
    {
        var source = IndexedMapSheet.Decode(data);
        var colors = new uint[256];
        source.CopyPalette(colors);
        var logical = new uint[256];
        for (int i = 0; i < colors.Length; i++)
        { logical[unchecked((byte)(i + 10))] = colors[i]; }
        var sheet = new ClassicAssetSheet(new byte[Width * Height], logical);
        if (source.TransparentIndex is byte key)
        { sheet.transparentSlot = unchecked((byte)(key + 10)); }
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            { sheet.pixels[y * Width + x] = unchecked((byte)(source.Index(x, y) + 10)); }
        }
        return sheet;
    }

    public ClassicAssetSheet Copy() => new(pixels, palette) { transparentSlot = transparentSlot };
    public uint Color(byte slot) => palette[slot];

    public byte Pixel(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        { throw new ArgumentOutOfRangeException(nameof(x)); }
        return pixels[y * Width + x];
    }

    public ClassicIndexedSprite Extract(ClassicAssetKind kind, int cell)
    {
        var r = ClassicAssetLayout.Cell(kind, cell);
        return Extract(r, normalizeTransparency: true);
    }

    /// <summary>P03 §5: editor backdrops keep color9 as authored.</summary>
    public ClassicIndexedSprite EditorBackdrop(bool unit) => Extract(
        unit ? new(575, 1, 64, 48) : new(575, 50, 64, 32), normalizeTransparency: false);

    private ClassicIndexedSprite Extract(ClassicAssetRectangle r, bool normalizeTransparency)
    {
        byte[] sprite = new byte[r.Width * r.Height];
        for (int y = 0; y < r.Height; y++)
        {
            for (int x = 0; x < r.Width; x++)
            {
                byte color = Pixel(r.X + x, r.Y + y);
                sprite[y * r.Width + x] = (normalizeTransparency && color == 9 || color == transparentSlot) ? (byte)7 : color;
            }
        }
        return new(r.Width, r.Height, 7, sprite);
    }

    /// <summary>P03 §5: last matching marker4 on each border wins; missing markers are zero.</summary>
    public ArtPoint UnitMarker(int cell)
    {
        var r = ClassicAssetLayout.Cell(ClassicAssetKind.Unit, cell);
        int x = 0, y = 0;
        for (int column = 0; column < r.Width; column++)
        { if (Pixel(r.X + column, r.Y - 1) == 4) { x = column; } }
        for (int row = 0; row < r.Height; row++)
        { if (Pixel(r.X - 1, r.Y + row) == 4) { y = row; } }
        return new(x, y);
    }

    /// <summary>S04 §11: fill the live sprite's extent, then keyed backdrop and sprite.
    /// Drawing clips to the sheet, not to the nominal cell. Callers choose family order/backdrops.</summary>
    public void Paint(ClassicAssetKind kind, int cell, ClassicIndexedSprite sprite, ClassicIndexedSprite? backdrop = null)
    {
        ArgumentNullException.ThrowIfNull(sprite);
        var r = ClassicAssetLayout.Cell(kind, cell);
        for (int y = r.Y; y < Math.Min(Height, r.Y + sprite.Height); y++)
        { pixels.AsSpan(y * Width + r.X, Math.Min(Width - r.X, sprite.Width)).Fill(sprite.Key); }
        if (backdrop is not null)
        { Draw(r.X, r.Y, backdrop); }
        Draw(r.X, r.Y, sprite);
    }

    /// <summary>S04 §11. Raw source-cell marker offsets, distinct from display anchors.</summary>
    public void PaintUnitMarker(int cell, int x, int y)
    {
        var r = ClassicAssetLayout.Cell(ClassicAssetKind.Unit, cell);
        if (x is < 0 or >= 64 || y is < 0 or >= 48)
        { throw new ArgumentOutOfRangeException(nameof(x)); }
        pixels.AsSpan((r.Y - 1) * Width + r.X, 64).Fill(8);
        pixels[(r.Y - 1) * Width + r.X + x] = 4;
        for (int row = 0; row < 48; row++)
        { pixels[(r.Y + row) * Width + r.X - 1] = 8; }
        pixels[(r.Y + y) * Width + r.X - 1] = 4;
    }

    private void Draw(int x, int y, ClassicIndexedSprite sprite)
    {
        for (int row = 0; row < Math.Min(sprite.Height, Height - y); row++)
        {
            for (int column = 0; column < Math.Min(sprite.Width, Width - x); column++)
            {
                byte color = sprite.Pixel(column, row);
                if (color != sprite.Key)
                { pixels[(y + row) * Width + x + column] = color; }
            }
        }
    }

    /// <summary>P03 §9/Appendix B: deterministic original-readable BMP, including the
    /// reserved system colors and zeroed reserved palette bytes. No filesystem effects.</summary>
    public byte[] EncodeBmp()
    {
        byte[] bytes = new byte[308278];
        "BM"u8.CopyTo(bytes);
        U32(2, (uint)bytes.Length);
        U32(10, 1078);
        U32(14, 40);
        U32(18, Width);
        U32(22, Height);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(26), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(28), 8);
        U32(34, Width * Height);
        for (int i = 0; i < 256; i++)
        {
            uint rgb = i < 192 ? palette[10 + i] : i switch
            {
                >= 236 and <= 249 => 0x00ffff,
                250 => 0x0000ff,
                251 => 0x7f0000,
                252 => 0xff0000,
                253 => 0xff00ff,
                254 => 0x00ff00,
                255 => 0x875487,
                _ => 0
            };
            int p = 54 + 4 * i;
            bytes[p] = (byte)(rgb & 255);
            bytes[p + 1] = (byte)(rgb >> 8 & 255);
            bytes[p + 2] = (byte)(rgb >> 16 & 255);
        }
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            { bytes[1078 + (Height - 1 - y) * Width + x] = unchecked((byte)(pixels[y * Width + x] - 10)); }
        }
        return bytes;
        void U32(int at, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at), value);
    }
}
