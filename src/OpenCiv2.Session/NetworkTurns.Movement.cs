using System.Buffers.Binary;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private bool pendingStack, draining;
    private int stackStart;
    private readonly byte[] tiles = new byte[1024];
    private int used = 1;
    private int records;

    void INetworkMovement.SynchronizeMovement() => Synchronize(true);

    void INetworkMovement.RequestStack(UnitSlot unit, MovementStep step, Action present)
    {
        if (pendingStack || Host || step.Owner != Local)
        {
            throw new InvalidOperationException("Unexpected remote movement");
        }
        pendingStack = draining = true;
        inbox.Send(0, Messages.EncodeArguments(90, [step.Owner, step.DestinationOwner ?? -1, unit.Value,
            step.DestinationTerrain == Terrain.Ocean ? 1 : 0, step.To.X, step.To.Y], [], 0));
        inbox.FlushThen(milliseconds, 5000, () =>
        {
            // A queued write resumes from inbox polling, outside the command
            // step. Publish the slide before processing the host state reply.
            var previous = current;
            current ??= runtime.NetworkContext();
            try
            { present(); }
            finally { current = previous; }
            stackStart = GameTicks;
        });
    }

    bool INetworkMovement.WaitingForStack
    {
        get
        {
            if (inbox.WaitingForFlush)
            { return true; }
            if (pendingStack && unchecked(GameTicks - stackStart) >= 3600)
            {
                ServerTimeout();
                pendingStack = false;
            }
            draining = draining && (pendingStack || inbox.Priority != 0 || inbox.Ordinary != 0);
            if (!draining)
            {
                unlockPending = false;
            }
            return draining;
        }
    }

    // N02 §4. Only the receiving host mutates stack links. Send the updated records before acknowledging.
    private void Stack(ushort sender, ArgumentMessage message)
    {
        var a = message.Arguments;
        int slot = a[2];
        var destination = new MapPoint(a[4], a[5]);
        var units = World.Entities.Units;
        if (!Owns(sender, a[0]) || slot < 0 || slot >= units.End || !units.Scanned[slot].Token.Occupied ||
            units.Scanned[slot].Owner.Value != a[0] || !World.Map.Geometry.InBounds(destination) || a[1] is < -1 or > 7)
        {
            return;
        }
        var stacks = Gameplay.Stacks;
        Gameplay.Cargo.Lift(slot, false);
        stacks.ClearVisibility(slot);
        if (a[3] == 0)
        {
            stacks.MarkSeen(slot, a[1]);
        }
        stacks.RelocateStack(slot, destination, false);
        if (stacks.Next(slot) >= 0 && runtime.Process.Rules.Definitions.Units[units.Scanned[slot].Type.Value].Attack == 0)
        {
            stacks.MoveToBottom(slot, false);
        }
        if (simultaneous)
        {
            Release(a[0], Acknowledge);
        }
        else
        { Acknowledge(); }

        void Acknowledge()
        {
            Synchronize(true);
            inbox.Header(sender, 91);
            inbox.FlushThen(milliseconds, 60000);
        }
    }

    void INetworkMovement.Remember(MapPoint point, int observer, MapFeatures features) =>
        Append([7, point.X, point.Y, StateConversion.EncodeMapFeatures(features), observer, 0]);
    void INetworkMovement.Explore(MapPoint point, int observer) =>
        Append([2, point.X, point.Y, 1 << observer, 1]);

    private void Append(ReadOnlySpan<int> record)
    {
        if (Host)
        {
            return;
        }
        if (256 - used < record.Length + 1)
        {
            FlushTiles();
        }
        records++;
        foreach (int value in record)
        {
            BinaryPrimitives.WriteInt32LittleEndian(tiles.AsSpan(used++ * 4), value);
        }
    }

    void INetworkDecisions.RequestApollo() => inbox.Header(0, 88);

    void INetworkDecisions.PublishApollo()
    {
        FlushTiles();
        inbox.Header(255, 116);
        if (!World.Multiplayer.Saved.AutoplayActive)
        { inbox.Send(255, Messages.EncodeArguments(106, [73, 0, 0, 0, 0, 0], [], 0)); }
    }

    private IEnumerable<IContinuation?> Apollo(bool announceOnly)
    {
        var cities = presentation.Cities;
        if (announceOnly)
        { cities.Astronauts(); }
        else
        { ApolloRevelation.Run(World, cities.RedrawMaps, cities.Astronauts); }
        yield break;
    }

    private void FlushTiles()
    {
        if (Host)
        {
            Synchronize();
        }
        else if (records > 0)
        {
            BinaryPrimitives.WriteInt32LittleEndian(tiles, records);
            inbox.Send(0, Messages.EncodeArguments(89, [0, 0, 0, 0, 0, 0], tiles.AsSpan(0, used * 4), 0));
            used = 1;
            records = 0;
        }
    }

    private void ApplyTiles(ArgumentMessage message)
    {
        var bytes = message.Payload.ToArray();
        int offset = 0;
        int Read()
        {
            int result = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset));
            offset += 4;
            return result;
        }
        int count = Read();
        var map = World.Map;
        for (int i = 0; i < count; i++)
        {
            int kind = Read();
            var point = new MapPoint(Read(), Read());
            byte value = unchecked((byte)Read());
            if (kind == 7)
            {
                int observer = Read();
                bool merge = Read() != 0;
                if (observer is < 1 or > 7 || !map.Geometry.InBounds(point))
                {
                    throw new InvalidDataException("Invalid remembered tile");
                }
                ref var memory = ref map.Remembered(observer, point);
                var features = StateConversion.DecodeMapFeatures(value);
                memory = merge ? memory | features : features;
                continue;
            }
            TileChange change = kind switch
            {
                0 => new TileChange.Features(point, StateConversion.DecodeMapFeatures(value), Read() != 0),
                1 => new TileChange.Terrain(point, (Terrain)(value & 0x3f), (value & 128) != 0, (value & 64) != 0),
                2 => new TileChange.Revelation(point, StateConversion.DecodeCivilizations(value), Read() != 0),
                3 => new TileChange.Fertility(point, value),
                4 => new TileChange.Owner(point, value == 255 ? null : value),
                5 => new TileChange.Region(point, value),
                6 => new TileChange.Claimant(point, value),
                _ => throw new InvalidDataException("Unknown tile update")
            };
            map.Mutate(change, true);
        }
        Synchronize();
    }
}
