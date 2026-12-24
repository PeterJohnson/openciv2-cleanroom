using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.IO;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkWorldImage
{
    internal Leader[]? ScenarioLeaders { get; set; }

    /// <summary>N02 §6. A MapStruct replaces map storage before reception of the full world.</summary>
    public NetworkWorldImage ReceiveMap(ArgumentMessage message, SessionRuntime receiver)
    {
        if (message.Header.Kind != 10)
        {
            throw new ArgumentException("Expected MapStruct", nameof(message));
        }
        var bytes = message.Payload.ToArray();
        if (message.Arguments[0] != 0)
        {
            Compression.ExpandByteImage(ref bytes);
        }
        var world = receiver.World;
        var options = world.Globals.GameOptions;
        var messages = world.Globals.MessageOptions;
        world.Map.Release();
        int offset = 0;
        foreach (int id in new[] { 1, 12 })
        {
            if (bytes.Length - offset < Sections.PrefixSize)
            {
                throw new DecodeException(offset, "Truncated map descriptor");
            }
            var descriptor = Sections.DecodeDescriptor(bytes.AsSpan(offset, Sections.PrefixSize));
            if (descriptor.Id != id || descriptor.Size != Data[id].Descriptor.Size ||
                bytes.Length - offset - Sections.PrefixSize < descriptor.Size)
            {
                throw new DecodeException(offset, "Invalid map section");
            }
            int length = Sections.PrefixSize + descriptor.Size;
            Sections.ApplyRawImage(Data, bytes.AsSpan(offset, length));
            if (id == 1)
            {
                Publish(receiver, id);
            }
            offset += length;
        }
        world.Globals.GameOptions = options;
        world.Globals.MessageOptions = messages;
        var header = ClassicRecords.DecodeMapHeader(Data[12].Backing.AsSpan(0, 14));
        var geometry = new Geometry(header.Width, header.Height);
        if (geometry.Area != header.Area || geometry.CoarseWidth != header.CoarseWidth ||
            geometry.CoarseHeight != header.CoarseHeight)
        {
            throw new DecodeException(offset, "Map dimensions disagree with the supplied layers");
        }
        world.Map.Allocate(geometry);
        world.Map.StoredTopology = header.Topology;
        world.Map.PatternSeed = header.Seed;
        var replacement = new NetworkWorldImage(geometry, false) { Rules = Rules, ScenarioLeaders = ScenarioLeaders };
        for (int i = 0; i < Sections.Count; i++)
        {
            if (i is < 13 or > 22)
            {
                Data[i].Backing.CopyTo(replacement.Data[i].Backing, 0);
            }
        }
        ClassicRecords.Encode(StateConversion.ToStored(world.Globals)).CopyTo(replacement.Data[1].Backing, 0);
        Sections.AllocateMirror(replacement.Mirror, replacement.Data, false);
        return replacement;
    }

    private void Publish(SessionRuntime runtime, int id)
    {
        var world = runtime.World;
        var map = world.Map;
        var bytes = Data[id].Backing;
        switch (id)
        {
            case 1:
                world.Globals = StateConversion.ToLive(ClassicRecords.DecodeStoredGlobals(bytes.AsSpan(0, 330)));
                break;
            case 2:
                for (int i = 0; i < 8; i++)
                {
                    world.Names[i] = StateConversion.ToLive(ClassicRecords.DecodeStoredCivilizationNames(bytes.AsSpan(i * 242, 242)));
                }
                break;
            case 3:
                for (int i = 0; i < 8; i++)
                {
                    world.Civilizations[i] = StateConversion.ToLive(ClassicRecords.DecodeStoredCivilization(bytes.AsSpan(i * 1428, 1428)));
                }
                break;
            case 4:
                for (int i = 0; i < map.Regions.Length; i++)
                {
                    map.Regions[i] = StateConversion.ToLive(ClassicRecords.DecodeRegion(bytes.AsSpan(i * 16, 16)));
                }
                break;
            case 5:
                var units = world.Entities.Units;
                units.SetEnd(world.Globals.UnitEnd);
                world.UnitTotals = default;
                for (int i = 0; i < units.End; i++)
                {
                    units.Scanned[i] = StateConversion.ToLive(ClassicRecords.DecodeStoredUnit(bytes.AsSpan(i * 32, 32)));
                    ref var unit = ref units.Scanned[i];
                    if (unit.Token.Occupied && unit.Owner.Value < 8)
                    { world.UnitTotals[unit.Owner.Value]++; }
                }
                break;
            case 6:
                var cities = world.Entities.Cities;
                var retained = Records(runtime).Cities;
                retained.Clear();
                cities.SetEnd(world.Globals.CityEnd);
                for (int i = 0; i < cities.End; i++)
                {
                    var city = ClassicRecords.DecodeStoredCity(bytes.AsSpan(i * 88, 88));
                    cities.Scanned[i] = StateConversion.ToLive(city);
                    if (city.Token.Occupied)
                    { retained[city.Token] = city; }
                }
                break;
            case 7:
                var leaders = runtime.Process.Rules.Leaders;
                for (int i = 0; i < leaders.Length; i++)
                {
                    PublishLeader(leaders[i], ClassicRecords.DecodeStoredLeader(bytes.AsSpan(i * 48, 48)), ScenarioLeaders?[i] ?? leaders[i]);
                }
                ScenarioLeaders = null;
                break;
            case 8:
                for (int i = 0; i < 1200; i++)
                {
                    world.PowerHistory[i / 8][i % 8] = bytes[i];
                }
                break;
            case 9:
                world.Scenario = StateConversion.ToLive(ClassicRecords.DecodeScenarioParameters(bytes));
                break;
            case 10:
                world.Eliminations = StateConversion.ToLive(ClassicRecords.DecodeEliminationHistory(bytes.AsSpan(0, 338)));
                break;
            case 11:
                world.Multiplayer.Saved = StateConversion.ToLive(ClassicRecords.DecodeMultiplayerRecord(bytes));
                break;
            case 12:
                var header = ClassicRecords.DecodeMapHeader(bytes.AsSpan(0, 14));
                map.StoredTopology = header.Topology;
                map.PatternSeed = header.Seed;
                break;
            case 13 or 14:
                var grid = map.CoarseGrid(id - 13);
                for (int i = 0; i < grid.Length; i++)
                {
                    grid[i] = bytes[i];
                }
                break;
            case >= 15 and <= 21:
                var layer = map.RememberedLayer(id - 14);
                for (int i = 0; i < layer.Length; i++)
                {
                    layer[i] = StateConversion.DecodeMapFeatures(bytes[i]);
                }
                break;
            case 22:
                var tiles = TileBytes(runtime);
                for (int i = 0; i < map.Tiles.Length; i++)
                {
                    tiles.ImportTile(map, i, ClassicRecords.DecodeTile(bytes.AsSpan(i * 6, 6)));
                }
                break;
        }
    }

    // F06 leader references select custom vs installed text. Never dereference a peer address.
    private static void PublishLeader(Leader leader, StoredLeader record, Leader local)
    {
        leader.Attack = record.Attack;
        leader.Expand = record.Expand;
        leader.Civilize = record.Civilize;
        leader.TimesUsed = record.TimesUsed;
        leader.Female = record.Female != 0;
        leader.CityNameIndex = record.CityNameIndex;
        leader.Color = record.Color;
        leader.CityStyle = record.CityStyle;
        // A running join can take over an AI whose gender differs from the
        // installed tribe default. Select the local F03 text before applying
        // the sign that redirects custom names to the civilization record.
        leader.LeaderName = local.Names[leader.Female ? 1 : 0] with { Custom = record.LeaderName < 0 };
        leader.Plural = local.Plural with { Custom = record.Plural < 0 };
        leader.Adjective = local.Adjective with { Custom = record.Adjective < 0 };
        for (int gender = 0; gender < 2; gender++)
        {
            leader.Names[gender] = local.Names[gender] with { Custom = record.Names[gender] < 0 };
            for (int government = 0; government < leader.Titles.Length; government++)
            {
                var row = leader.Titles[government];
                row[gender] = local.Titles[government][gender] with { Custom = record.Titles[government][gender] < 0 };
            }
        }
    }
}
