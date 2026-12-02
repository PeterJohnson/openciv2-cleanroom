namespace OpenCiv2.Formats.Graphics;

/// <summary>P03 Appendix B and palette initialization: the mode-0 source palette used
/// by true-color hosts. Image imports replace only their declared logical range.</summary>
public static class ClassicAssetPalette
{
    public static uint[] Create()
    {
        uint[] palette = new uint[256];
        uint[] low = [0x000000, 0x800000, 0x008000, 0x808000, 0x000080,
            0x800080, 0x008080, 0xc0c0c0, 0xc0dcc0, 0xa4c8f0];
        uint[] high = [0xfffbf0, 0xa0a0a4, 0x808080, 0xff0000, 0x00ff00,
            0xffff00, 0x0000ff, 0xff00ff, 0x00ffff, 0xffffff];
        low.CopyTo(palette, 0);
        high.CopyTo(palette, 246);
        return palette;
    }
}
