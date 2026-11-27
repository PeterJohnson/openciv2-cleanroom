using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

/// <summary>W01 native spatial component. Retains allocation/shape, logical tile fields,
/// remembered and nullable coarse layers and regional summaries without rebuilding them.</summary>
public static class NativeMapCodec
{
    public const int MaximumBytes = 4 * 1024 * 1024, MaximumBarbarianCells = 1024 * 1024;
    private static ReadOnlySpan<byte> Magic => "OC2MAP01"u8;
    public static byte[] Encode(MapStorage map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var saved = map.Capture();
        MapStorage.ValidateState(saved);
        if (saved.RememberedBarbarian.Count > MaximumBarbarianCells)
        { throw new InvalidDataException("Native barbarian map backing exceeds its budget"); }
        var output = new ByteWriter();
        output.Append(Magic);
        Flag(output, saved.Geometry is not null);
        if (saved.Geometry is { } geometry)
        { output.I32(geometry.Width); output.I32(geometry.Height); }
        Flag(output, saved.Allocated);
        output.U16(saved.PatternSeed);
        output.U16(saved.StoredTopology);
        if (saved.Allocated)
        {
            foreach (var tile in saved.Tiles)
            {
                output.U8((byte)tile.Terrain);
                Flag(output, tile.River);
                Flag(output, tile.ResourceSuppressed);
                output.U8((byte)tile.Features);
                output.U8(tile.Claimant);
                output.U8(tile.Region);
                output.U8(StateConversion.EncodeCivilizations(tile.RevealedTo));
                output.U8(tile.Fertility);
                Optional(output, tile.Owner);
            }
            foreach (var layer in saved.Remembered)
            { foreach (var cell in layer) { output.U8((byte)cell); } }
            foreach (var layer in saved.Coarse)
            { foreach (var cell in layer) { Optional(output, cell); } }
        }
        foreach (var region in saved.Regions)
        {
            output.I16(region.Land);
            output.I16(region.Fertile);
            output.I16(region.Water);
            ulong members = 0;
            for (int i = 0; i < 64; ++i)
            { if (region.NeighboringWater.Contains(i)) { members |= 1UL << i; } }
            output.U64(members);
        }
        output.I32(saved.RememberedBarbarian.Count);
        foreach (var cell in saved.RememberedBarbarian)
        { output.U8((byte)cell); }
        if (output.Count + 32 > MaximumBytes)
        { throw new InvalidDataException("Native map budget exceeded"); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    public static MapStorageState Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 40 or > MaximumBytes || !bytes.StartsWith(Magic))
        { throw new InvalidDataException("Unsupported native map component"); }
        if (!SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Native map integrity failure"); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            Geometry? geometry = Flag(ref input) ? new(input.I32(), input.I32()) : null;
            bool allocated = Flag(ref input);
            ushort pattern = input.U16(), topology = input.U16();
            if (allocated && geometry is null)
            { throw new InvalidDataException("Allocated native map has no geometry"); }
            Tile[] tiles = allocated ? new Tile[geometry!.Area] : [];
            List<OwnedList<MapFeatures>> remembered = [];
            List<OwnedList<byte?>> coarse = [];
            if (allocated)
            {
                for (int i = 0; i < tiles.Length; ++i)
                {
                    tiles[i] = new()
                    {
                        Terrain = (Terrain)input.U8(),
                        River = Flag(ref input),
                        ResourceSuppressed = Flag(ref input),
                        Features = (MapFeatures)input.U8(),
                        Claimant = input.U8(),
                        Region = input.U8(),
                        RevealedTo = StateConversion.DecodeCivilizations(input.U8()),
                        Fertility = input.U8(),
                        Owner = Optional(ref input)
                    };
                }
                for (int c = 1; c < 8; ++c)
                {
                    var layer = new MapFeatures[geometry!.Area];
                    for (int i = 0; i < layer.Length; ++i)
                    { layer[i] = (MapFeatures)input.U8(); }
                    remembered.Add(new(layer));
                }
                for (int grid = 0; grid < 4; ++grid)
                {
                    var layer = new byte?[geometry!.CoarseWidth * geometry.CoarseHeight];
                    for (int i = 0; i < layer.Length; ++i)
                    { layer[i] = Optional(ref input); }
                    coarse.Add(new(layer));
                }
            }
            var regions = new RegionSummary[64];
            for (int i = 0; i < regions.Length; ++i)
            {
                short land = input.I16(), fertile = input.I16(), water = input.I16();
                ulong members = input.U64();
                RegionSet neighbors = default;
                for (int n = 0; n < 64; ++n)
                { neighbors = neighbors.With(n, (members & (1UL << n)) != 0); }
                regions[i] = new(land, fertile, water, neighbors);
            }
            int count = input.I32();
            if (count is < 0 or > MaximumBarbarianCells)
            { throw new InvalidDataException("Invalid native barbarian map backing length"); }
            var cells = input.Take(count);
            var barbarian = new MapFeatures[count];
            for (int i = 0; i < count; ++i)
            { barbarian[i] = (MapFeatures)cells[i]; }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing native map bytes"); }
            var result = new MapStorageState(geometry, allocated, pattern, topology, new(tiles), new(remembered), new(coarse), new(regions), new(barbarian));
            MapStorage.ValidateState(result);
            return result;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native map component", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid native map geometry or layers", error); }
    }
    private static void Flag(ByteWriter output, bool value) => output.U8(value ? (byte)1 : (byte)0);
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Noncanonical native map flag") };
    private static void Optional(ByteWriter output, byte? value)
    { Flag(output, value.HasValue); if (value is { } cell) { output.U8(cell); } }
    private static byte? Optional(ref ByteReader input) => Flag(ref input) ? input.U8() : null;
}
