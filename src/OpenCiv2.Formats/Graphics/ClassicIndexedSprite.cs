namespace OpenCiv2.Formats.Graphics;

/// <summary>P03/S04: owned source pixels in classic palette slots (file index + 10),
/// with an explicit transparency key. No display palette conversion is performed.</summary>
public sealed class ClassicIndexedSprite
{
    private readonly byte[] pixels;
    public int Width { get; }
    public int Height { get; }
    public byte Key { get; }

    public ClassicIndexedSprite(int width, int height, byte key, ReadOnlySpan<byte> pixels)
    {
        if (width is < 1 or > ClassicAssetSheet.Width || height is < 1 or > ClassicAssetSheet.Height)
        { throw new ArgumentOutOfRangeException(nameof(width), "Sprite dimensions must fit a classic sheet"); }
        if (pixels.Length != width * height)
        { throw new ArgumentException("Sprite pixels must match its dimensions", nameof(pixels)); }
        Width = width;
        Height = height;
        Key = key;
        this.pixels = pixels.ToArray();
    }

    public byte Pixel(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        { throw new ArgumentOutOfRangeException(nameof(x)); }
        return pixels[y * Width + x];
    }

    public void CopyPixels(Span<byte> destination) => pixels.CopyTo(destination);
}
