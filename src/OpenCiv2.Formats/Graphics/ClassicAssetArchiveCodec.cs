using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.IO;

namespace OpenCiv2.Formats.Graphics;

/// <summary>OC2GFX01: bounded, canonical, lossless accepted sprite state. This is a native
/// continuation component, separate from S04's original BMP export.</summary>
public static class ClassicAssetArchiveCodec
{
    public const int MaximumBytes = ClassicAssetArchive.MaximumPixels + 64 * 1024;
    private static readonly string[] Names = ["CITIES", "ICONS", "TERRAIN1", "TERRAIN2", "UNITS"];

    public static byte[] Encode(ClassicAssetArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        var w = new ByteWriter();
        w.Append("OC2GFX01"u8);
        w.I32(archive.Families.Count);
        foreach (var saved in archive.Families)
        {
            w.U8((byte)Array.IndexOf(Names, saved.SheetName));
            foreach (uint color in saved.Palette)
            { w.U32(color); }
            Optional(w, saved.UnitBackdrop);
            Optional(w, saved.TileBackdrop);
            var entries = saved.Saved.Entries.ToArray();
            w.I32(entries.Length);
            foreach (var entry in entries)
            { w.U8((byte)entry.Kind); w.U16((ushort)entry.Cell); Sprite(w, entry.Sprite); }
            w.I32(saved.Saved.Markers.Length);
            foreach (var marker in saved.Saved.Markers)
            { w.U8((byte)marker.X); w.U8((byte)marker.Y); }
        }
        w.Append(SHA256.HashData(w.ToArray()));
        byte[] bytes = w.ToArray();
        if (bytes.Length > MaximumBytes)
        { throw new InvalidDataException("Saved graphics byte budget exceeded"); }
        return bytes;
    }

    public static ClassicAssetArchive Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 44 or > MaximumBytes || !bytes.StartsWith("OC2GFX01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid saved graphics envelope"); }
        try
        {
            var r = new ByteReader(bytes[8..^32]);
            int count = r.I32();
            if (count is < 0 or > 5)
            { throw new InvalidDataException("Invalid saved graphics family count"); }
            var families = new List<ClassicAssetSnapshot>();
            int previous = -1, pixels = 0;
            for (int i = 0; i < count; i++)
            {
                int id = r.U8();
                if (id <= previous || id >= Names.Length)
                { throw new InvalidDataException("Invalid saved graphics family order"); }
                previous = id;
                uint[] palette = new uint[256];
                for (int c = 0; c < palette.Length; c++)
                { palette[c] = r.U32(); }
                var unit = Optional(ref r, ref pixels);
                var tile = Optional(ref r, ref pixels);
                int size = r.I32();
                if (size is < 1 or > 100)
                { throw new InvalidDataException("Invalid saved graphics sprite count"); }
                var entries = new List<(ClassicAssetKind Kind, int Cell, ClassicIndexedSprite Sprite)>();
                int lastKind = -1, lastCell = -1;
                for (int j = 0; j < size; j++)
                {
                    int kind = r.U8(), cell = r.U16();
                    if (kind < lastKind || kind == lastKind && cell <= lastCell || kind > (int)ClassicAssetKind.Unit)
                    { throw new InvalidDataException("Invalid saved graphics sprite order"); }
                    lastKind = kind;
                    lastCell = cell;
                    entries.Add(((ClassicAssetKind)kind, cell, Sprite(ref r, ref pixels)));
                }
                int markerCount = r.I32();
                if (markerCount != (Names[id] == "UNITS" ? 64 : 0))
                { throw new InvalidDataException("Invalid saved graphics marker count"); }
                var markers = new ArtPoint[markerCount];
                for (int m = 0; m < markers.Length; m++)
                { markers[m] = new(r.U8(), r.U8()); }
                families.Add(new(ClassicAssetFamily.Restore(Names[id], entries, markers), palette, unit, tile));
            }
            if (!r.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing saved graphics bytes"); }
            return new(families);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated saved graphics", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid saved graphics values", error); }
    }

    private static void Optional(ByteWriter w, ClassicIndexedSprite? sprite)
    { w.U8(sprite is null ? (byte)0 : (byte)1); if (sprite is not null) { Sprite(w, sprite); } }
    private static ClassicIndexedSprite? Optional(ref ByteReader r, ref int pixels) => r.U8() switch
    { 0 => null, 1 => Sprite(ref r, ref pixels), _ => throw new InvalidDataException("Invalid saved graphics presence flag") };
    private static void Sprite(ByteWriter w, ClassicIndexedSprite sprite)
    {
        w.U16((ushort)sprite.Width);
        w.U16((ushort)sprite.Height);
        w.U8(sprite.Key);
        byte[] pixels = new byte[sprite.Width * sprite.Height];
        sprite.CopyPixels(pixels);
        w.Append(pixels);
    }
    private static ClassicIndexedSprite Sprite(ref ByteReader r, ref int pixels)
    {
        int width = r.U16(), height = r.U16();
        byte key = r.U8();
        if (width is < 1 or > 640 || height is < 1 or > 480 || (long)pixels + width * height > ClassicAssetArchive.MaximumPixels)
        { throw new InvalidDataException("Invalid saved graphics dimensions or pixel budget"); }
        pixels += width * height;
        return new(width, height, key, r.Take(width * height));
    }
}
