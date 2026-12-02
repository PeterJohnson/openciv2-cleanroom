using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void ClassicAssetArchiveRoundTrip()
    {
        var source = SolidAssetSheet();
        uint[] palette = Enumerable.Range(0, 256).Select(i => (uint)(i * 0x010101)).ToArray();
        var snapshots = new List<ClassicAssetSnapshot>();
        foreach (var kind in new[] { ClassicAssetKind.Unit, ClassicAssetKind.TerrainOverlay, ClassicAssetKind.Terrain, ClassicAssetKind.City, ClassicAssetKind.Technology })
        {
            var family = ClassicAssetFamily.Load(kind, source);
            family.Replace(kind, 0, new(100, 70, 9, Enumerable.Repeat((byte)254, 7000).ToArray()));
            if (kind == ClassicAssetKind.Unit) { family.ReplaceUnitMarker(63, new(47, 14)); }
            snapshots.Add(new(family, palette, SolidAsset(9, 64, 48), SolidAsset(7, 64, 32)));
        }
        var archive = new ClassicAssetArchive(snapshots);
        Equal("CITIES,ICONS,TERRAIN1,TERRAIN2,UNITS", string.Join(',', archive.Families.Select(f => f.SheetName)));
        byte[] bytes = ClassicAssetArchiveCodec.Encode(archive);
        Equal("OC2GFX01", System.Text.Encoding.ASCII.GetString(bytes, 0, 8));
        var restored = ClassicAssetArchiveCodec.Decode(bytes);
        BytesEqual(bytes, ClassicAssetArchiveCodec.Encode(restored)); Equal(archive.Identity, restored.Identity);
        foreach (var kind in new[] { ClassicAssetKind.Unit, ClassicAssetKind.TerrainOverlay, ClassicAssetKind.Terrain, ClassicAssetKind.City, ClassicAssetKind.Technology })
        {
            var saved = restored.Family(ClassicAssetLayout.SheetName(kind))!;
            var sprite = saved.OpenFamily().Sprite(kind, 0);
            Equal((100, 70, (byte)9), (sprite.Width, sprite.Height, sprite.Key));
            Equal((byte)254, sprite.Pixel(99, 69)); Equal((byte)9, saved.UnitBackdrop!.Pixel(0, 0));
            Equal(0x808080u, saved.Palette[128]);
        }
        Equal(new ArtPoint(47, 14), restored.Family("UNITS")!.OpenFamily().UnitMarker(63));
        Equal(null, restored.Family("PEOPLE"));
        BytesEqual(ClassicAssetArchiveCodec.Encode(ClassicAssetArchive.Empty),
            ClassicAssetArchiveCodec.Encode(ClassicAssetArchiveCodec.Decode(ClassicAssetArchiveCodec.Encode(ClassicAssetArchive.Empty))));
    }

    private static void ClassicAssetArchiveOwnership()
    {
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Unit, SolidAssetSheet());
        uint[] palette = new uint[256]; palette[10] = 0x123456;
        var saved = new ClassicAssetSnapshot(family, palette);
        var archive = ClassicAssetArchive.Empty.With(saved); string identity = archive.Identity;
        family.Replace(ClassicAssetKind.Unit, 0, SolidAsset(42)); family.ReplaceUnitMarker(63, new(47, 14)); palette[10] = 0;
        Equal((byte)13, saved.OpenFamily().Sprite(ClassicAssetKind.Unit, 0).Pixel(0, 0));
        Equal(0x123456u, saved.Palette[10]); Equal(default(ArtPoint), saved.OpenFamily().UnitMarker(63));
        var opened = saved.OpenFamily(); opened.Replace(ClassicAssetKind.Unit, 0, SolidAsset(50));
        Equal(identity, archive.Identity); Equal((byte)13, saved.OpenFamily().Sprite(ClassicAssetKind.Unit, 0).Pixel(0, 0));
        var changed = archive.With(new(family, palette));
        Equal(1, changed.Families.Count); Equal(false, identity == changed.Identity); Equal(identity, archive.Identity);
        byte[] bytes = ClassicAssetArchiveCodec.Encode(changed); var decoded = ClassicAssetArchiveCodec.Decode(bytes); Array.Clear(bytes);
        Equal((byte)42, decoded.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 0).Pixel(0, 0));
        Throws<InvalidDataException>(() => new ClassicAssetArchive([saved, saved]));
        Throws<ArgumentException>(() => new ClassicAssetSnapshot(family, new uint[255]));
        palette[0] = uint.MaxValue; Throws<ArgumentException>(() => new ClassicAssetSnapshot(family, palette));
    }

    private static void ClassicAssetArchiveMalformed()
    {
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Unit, SolidAssetSheet());
        byte[] bytes = ClassicAssetArchiveCodec.Encode(new([new(family, new uint[256])]));
        foreach (int length in new[] { 0, 7, 43, bytes.Length - 1 })
        { Throws<InvalidDataException>(() => ClassicAssetArchiveCodec.Decode(bytes.AsSpan(0, length))); }
        var corrupt = bytes.ToArray(); corrupt[^1] ^= 1; Throws<InvalidDataException>(() => ClassicAssetArchiveCodec.Decode(corrupt));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8), 6));
        Reject(b => b[12] = 5); // unknown family
        Reject(b => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(13), uint.MaxValue));
        Reject(b => b[1037] = 2); // optional unit-backdrop flag
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(1039), 101));
        Reject(b => b[1043] = 12); // unknown sprite kind
        Reject(b => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(1044), 63)); // no live unit63
        Reject(b => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(1046), 0));
        Reject(b => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(1046), 641));
        Reject(b => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(4124), 0)); // duplicate unit0 in second record
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(b.Length - 164), 63));
        Reject(b => b[^33] = 48); // last marker Y
        void Reject(Action<byte[]> change)
        {
            byte[] bad = bytes.ToArray(); change(bad);
            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Throws<InvalidDataException>(() => ClassicAssetArchiveCodec.Decode(bad));
        }
    }

    private static void ClassicAssetArchiveBudgets()
    {
        var source = SolidAssetSheet();
        var icons = ClassicAssetFamily.Load(ClassicAssetKind.Technology, source);
        var large = SolidAsset(20, 640, 480);
        for (int i = 0; i < 14; i++) { icons.Replace(ClassicAssetKind.Technology, i, large); }
        var cities = ClassicAssetFamily.Load(ClassicAssetKind.City, source);
        var tall = SolidAsset(21, 640, 470);
        for (int i = 0; i < 13; i++) { cities.Replace(ClassicAssetKind.City, i, tall); }
        var a = new ClassicAssetSnapshot(cities, new uint[256]); var b = new ClassicAssetSnapshot(icons, new uint[256]);
        Throws<InvalidDataException>(() => new ClassicAssetArchive([a, b]));
        // Each family is individually valid. Compose their actual records to exercise the
        // decoder's cumulative pixel bound below the separate encoded-byte ceiling.
        byte[] first = ClassicAssetArchiveCodec.Encode(new([a])), second = ClassicAssetArchiveCodec.Encode(new([b]));
        byte[] combined = new byte[first.Length + second.Length - 44];
        first.AsSpan(0, 12).CopyTo(combined); BinaryPrimitives.WriteInt32LittleEndian(combined.AsSpan(8), 2);
        first.AsSpan(12, first.Length - 44).CopyTo(combined.AsSpan(12));
        second.AsSpan(12, second.Length - 44).CopyTo(combined.AsSpan(first.Length - 32));
        SHA256.HashData(combined.AsSpan(0, combined.Length - 32)).CopyTo(combined, combined.Length - 32);
        Equal(true, combined.Length < ClassicAssetArchiveCodec.MaximumBytes);
        Throws<InvalidDataException>(() => ClassicAssetArchiveCodec.Decode(combined));
        for (int i = 0; i < 28; i++) { icons.Replace(ClassicAssetKind.Building, i, large); }
        Throws<InvalidDataException>(() => new ClassicAssetSnapshot(icons, new uint[256]));
    }
}
