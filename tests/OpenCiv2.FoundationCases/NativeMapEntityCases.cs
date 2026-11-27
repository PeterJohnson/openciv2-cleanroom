using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static byte[] NativeRecordSeal(byte[] body) => [.. body, .. SHA256.HashData(body)];

    private static void NativeEntityBacking()
    {
        var source = new EntityPools(); source.Units.SetEnd(2); source.Cities.SetEnd(1);
        source.Units.Storage[0] = new()
        {
            Token = new(uint.MaxValue),
            Position = new(70000, -70000),
            Type = new(61),
            Owner = new(7),
            Flags = StateConversion.DecodeUnitStatus(ushort.MaxValue),
            Visibility = CivilizationSet.Only(0).With(7),
            MovesUsed = 255,
            Damage = 239,
            LastDirection = 13,
            AiTask = 47,
            Counter = 56,
            AuxiliaryTimer = 61,
            Orders = UnitOrder.Sleeping,
            Home = new(65535),
            Destination = new(int.MinValue, int.MaxValue),
            Carrier = new(2047),
            Previous = new(65535),
            Next = null
        };
        source.Units.Storage[1] = source.Units.Storage[0] with { Token = default, Orders = UnitOrder.None, Carrier = new(65535) };
        source.Units.Storage[2047] = source.Units.Storage[0] with { Token = new(991) };
        source.Cities.Storage[0] = new()
        {
            Token = new(1729),
            Position = new(-70000, 70000),
            Owner = new(7),
            Founder = new(3),
            Size = -12,
            Flags = StateConversion.DecodeCityStatus(StateConversion.CityStatusMask),
            TurnsCaptured = 255,
            KnownTo = CivilizationSet.Only(0).With(6),
            SpecialistCount = 255,
            FoodBox = short.MinValue,
            ShieldBox = short.MaxValue,
            BaseTrade = -915,
            Name = "世界\0𐐀\ud800\udfff",
            Production = -127,
            RouteCount = 255,
            Science = -41,
            Tax = 32767,
            Trade = -39,
            TotalFood = 255,
            TotalShields = 254,
            Happy = 253,
            Unhappy = 252
        };
        ref var city = ref source.Cities.Storage[0];
        for (int i = 0; i < 8; ++i) { city.RememberedSize[i] = (byte)(i + 197); }
        for (int i = 0; i < 16; ++i) { city.Specialists[i] = (SpecialistKind)(i - 7); }
        for (int i = 0; i < 21; ++i) { city.WorkedTiles = city.WorkedTiles.With(i, i % 2 == 0); }
        for (int i = 0; i < 40; ++i) { city.Improvements = city.Improvements.With(i, i % 3 == 0); }
        for (int i = 0; i < 3; ++i)
        { city.Supplies[i] = (sbyte)(i - 100); city.Demands[i] = (sbyte)(i + 110); city.RouteGoods[i] = (sbyte)(i - 12); city.RoutePartners[i] = i == 1 ? null : new((ushort)(65535 - i)); }
        source.Cities.Storage[255] = default; // Preserve a null default-record name, independently of empty text.
        byte[] bytes = NativeEntityCodec.Encode(source); var decoded = NativeEntityCodec.Decode(bytes);
        var first = new EntityPools(); var second = new EntityPools(); decoded.Apply(first); decoded.Apply(second);
        Equal(2, first.Units.End); Equal(1, first.Cities.End);
        Sequence(source.Units.Storage.ToArray(), first.Units.Storage.ToArray());
        Sequence(source.Cities.Storage.ToArray(), first.Cities.Storage.ToArray());
        Equal(false, first.Units.Live(new(1))); Equal(false, first.Units.Live(new(2047)));
        Equal(new UnitToken(991), first.Units.Storage[2047].Token); Equal(null, first.Cities.Storage[255].Name);
        first.Cities.Storage[0].RememberedSize[7] = 0; first.Units.Storage[2047].Token = default;
        source.Cities.Storage[0].Name = "changed"; Array.Clear(bytes);
        Equal((byte)204, second.Cities.Storage[0].RememberedSize[7]);
        decoded.Apply(first); Sequence(NativeEntityCodec.Encode(second), NativeEntityCodec.Encode(first));
        first.Units.SetEnd(2048); first.Cities.SetEnd(256);
        NativeEntityCodec.Decode(NativeEntityCodec.Encode(first)).Apply(second);
        Equal(true, second.Units.Live(new(2047))); Equal(256, second.Cities.End);
    }

    private static void NativeEntityAdmission()
    {
        var source = new EntityPools(); byte[] valid = NativeEntityCodec.Encode(source);
        var bad = valid.ToArray(); bad[28] ^= 1;
        Throws<InvalidDataException>(() => NativeEntityCodec.Decode(bad));
        var body = valid[..^32]; BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), 2049);
        Throws<InvalidDataException>(() => NativeEntityCodec.Decode(NativeRecordSeal(body)));
        body = valid[..^32]; body[40] = 2; // Unit 0's Home presence tag.
        Throws<InvalidDataException>(() => NativeEntityCodec.Decode(NativeRecordSeal(body)));
        body = valid[..^32]; body[16 + 2048 * 36 + 15] = 0x80; // City 0 unassigned high status bit.
        Throws<InvalidDataException>(() => NativeEntityCodec.Decode(NativeRecordSeal(body)));
        body = valid[..^32]; BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(16 + 2048 * 36 + 100), 65537);
        Throws<InvalidDataException>(() => NativeEntityCodec.Decode(NativeRecordSeal(body)));
        Throws<InvalidDataException>(() => NativeEntityCodec.Decode(NativeRecordSeal(valid[..^33])));
        Throws<InvalidDataException>(() => NativeEntityCodec.Decode(NativeRecordSeal([.. valid[..^32], 0])));
        source.Cities.Storage[0].Name = new string('\ud800', NativeEntityCodec.MaximumNameUnits);
        var target = new EntityPools(); NativeEntityCodec.Decode(NativeEntityCodec.Encode(source)).Apply(target);
        Equal(source.Cities.Storage[0].Name, target.Cities.Storage[0].Name);
        source.Cities.Storage[0].Name += "x";
        Throws<InvalidDataException>(() => NativeEntityCodec.Encode(source));
        Equal(NativeEntityCodec.MaximumNameUnits, target.Cities.Storage[0].Name.Length);
    }

    private static void NativeMapLayers()
    {
        var source = new MapStorage(new()); source.Allocate(new(10, 7));
        source.PatternSeed = 65535; source.StoredTopology = 0x8001;
        for (int i = 0; i < source.Tiles.Length; ++i)
        {
            source.Tiles[i] = new()
            {
                Terrain = (Terrain)(i % 11),
                River = i % 2 == 0,
                ResourceSuppressed = i % 3 == 0,
                Features = (MapFeatures)(255 - i),
                Claimant = (byte)(i + 197),
                Region = (byte)i,
                RevealedTo = CivilizationSet.Only(0).With(i % 8),
                Fertility = (byte)(i + 101),
                Owner = i % 2 == 0 ? null : (byte)255
            };
        }
        for (int c = 1; c < 8; ++c)
        { for (int i = 0; i < source.Tiles.Length; ++i) { source.RememberedLayer(c)[i] = (MapFeatures)(c * 31 + i); } }
        for (int grid = 0; grid < 4; ++grid)
        { for (int i = 0; i < source.CoarseGrid(grid).Length; ++i) { source.CoarseGrid(grid)[i] = i % 2 == 0 ? null : (byte)(grid * i); } }
        for (int r = 0; r < 64; ++r)
        { source.Regions[r] = new((short)(r - 300), (short)(r * 100), short.MinValue, new RegionSet().With(0).With(63).With(r)); }
        source.RememberedBarbarian = [(MapFeatures)255, MapFeatures.None];
        byte[] bytes = NativeMapCodec.Encode(source); var saved = NativeMapCodec.Decode(bytes);
        var fallback = new TileCell { Value = new() { Region = 91 } };
        var first = new MapStorage(fallback); var second = new MapStorage(new());
        first.Allocate(new(2, 2)); object old = first.StorageIdentity;
        first.Restore(saved); second.Restore(saved);
        Equal(false, ReferenceEquals(old, first.StorageIdentity)); Equal((byte)91, first.TileAt(new(-2, -2)).Region);
        Sequence(bytes, NativeMapCodec.Encode(first)); Sequence(bytes, NativeMapCodec.Encode(second));
        Throws<InvalidOperationException>(() => first.Coarse(0, new(0, 0))); Equal((byte)0, first.Coarse(0, new(1, 0)));
        first.Tiles[0].Region = 9; first.RememberedLayer(7)[0] = 0; first.CoarseGrid(0)[0] = 255;
        first.RememberedBarbarian[0] = 0; first.Regions[63] = new(0, 0, 0, default); Array.Clear(bytes);
        first.Restore(saved); Sequence(NativeMapCodec.Encode(second), NativeMapCodec.Encode(first));
        var prior = first.Capture(); old = first.StorageIdentity;
        Throws<ArgumentException>(() => first.Restore(prior with { Tiles = new([]) }));
        Equal(true, ReferenceEquals(old, first.StorageIdentity));
        source.Release(); first.Restore(NativeMapCodec.Decode(NativeMapCodec.Encode(source)));
        Equal(false, first.Allocated); Equal(10, first.Geometry.Width); Equal(2, first.RememberedBarbarian.Length);
        var cold = new MapStorage(new()); first.Restore(NativeMapCodec.Decode(NativeMapCodec.Encode(cold)));
        Equal(false, first.Allocated); Throws<InvalidOperationException>(() => _ = first.Geometry);
    }

    private static void NativeMapAdmissionAndContinuation()
    {
        var source = new PathFixture(); Equal(-1, source.Run(25));
        var target = new PathFixture(); target.Data.World.Map.Release(); target.Data.World.Entities.Units.SetEnd(0);
        target.Data.World.Map.Restore(NativeMapCodec.Decode(NativeMapCodec.Encode(source.Data.World.Map)));
        NativeEntityCodec.Decode(NativeEntityCodec.Encode(source.Data.World.Entities)).Apply(target.Data.World.Entities);
        NativeWorkspaceCodec.Decode(NativeWorkspaceCodec.Encode(source.Data.World)).Apply(target.Data.World);
        foreach (var f in new[] { source, target })
        { f.Data.Rules.Terrain[(int)Terrain.Grassland] = new() { MovementCost = 7 }; Equal(1, f.Run(1)); Equal(0, f.State.ResultCost); }
        Equal(source.State.Capture(), target.State.Capture());
        byte[] valid = NativeMapCodec.Encode(source.Data.World.Map);
        var body = valid[..^32]; body[8] = 2;
        Throws<InvalidDataException>(() => NativeMapCodec.Decode(NativeRecordSeal(body)));
        body = valid[..^32]; BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(9), 3);
        Throws<InvalidDataException>(() => NativeMapCodec.Decode(NativeRecordSeal(body)));
        Throws<InvalidDataException>(() => NativeMapCodec.Decode(NativeRecordSeal(valid[..^33])));
        Throws<InvalidDataException>(() => NativeMapCodec.Decode(NativeRecordSeal([.. valid[..^32], 0])));
        Throws<InvalidDataException>(() => NativeMapCodec.Decode(new byte[NativeMapCodec.MaximumBytes + 1]));
        var edge = new MapStorage(new()); edge.Allocate(new(32766, 2)); edge.CoarseGrid(3)[8191] = 255;
        target.Data.World.Map.Restore(NativeMapCodec.Decode(NativeMapCodec.Encode(edge)));
        Equal(32766, target.Data.World.Map.Tiles.Length); Equal((byte?)255, target.Data.World.Map.CoarseGrid(3)[8191]);
    }
}
