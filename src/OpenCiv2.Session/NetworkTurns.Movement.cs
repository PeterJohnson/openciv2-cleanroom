using System.Buffers.Binary;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private bool pendingStack, draining;
    private int stackStart;
    private Func<bool>? stackTimeout;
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
            if (stackTimeout != null || pendingStack && unchecked(GameTicks - stackStart) >= 3600)
            {
                stackTimeout ??= BeginServerTimeout(drain: true);
                if (!stackTimeout())
                { return true; }
                stackTimeout = null;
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

    // N03 suppresses individual setters during host AI upkeep and movement.
    // The actor also retains the last seat between turns. Only the stages
    // holding the AI children imply suppression in the sequential loop.
    private bool DirectTilesEnabled => !Host || (simultaneous
        ? stage is not (Stage.AIProduction or Stage.AIMovement or Stage.BeginHuman)
        : actor == Local || stage is not (Stage.Movement or Stage.Finish));

    void INetworkMovement.ChangeFeatures(TileChange.Features change) =>
        ApplyDirectChange(new(ClassicTileField.Features, change.Position,
            StateConversion.EncodeMapFeatures(change.Components), change.Set ? 1 : 0, true));

    void INetworkMovement.ChangeOwner(MapPoint point, int owner) =>
        ApplyDirectChange(new(ClassicTileField.Owner, point, owner, Synchronize: true));

    void INetworkMovement.ChangeClaimant(MapPoint point, int owner) =>
        ApplyDirectChange(new(ClassicTileField.Claimant, point, owner, Synchronize: true));

    void INetworkMovement.ChangeTerrain(MapPoint point, TerrainResult result) =>
        ApplyDirectChange(new(ClassicTileField.Terrain, point, (int)result, Synchronize: true));

    // Compare the complete stored field, including opaque terrain flags.
    // Send only changed operands and preserve the caller's original value.
    private void ApplyDirectChange(ClassicTileMutation change)
    {
        World.Map.ApplyClassic(change, new((int)World.Globals.Multiplayer, !Host, false, DirectTilesEnabled), effect =>
        {
            var mutation = effect.Mutation;
            var point = mutation.Position;
            int request = effect.Route == TileSyncRoute.RequestHost ? 1 : 0;
            bool feature = mutation.Field == ClassicTileField.Features;
            inbox.Send(request == 1 ? (ushort)0 : (ushort)255, Messages.EncodeArguments(144u + (uint)mutation.Field,
                [point.X, point.Y, mutation.Operand, feature ? mutation.Set : request, feature ? request : 0, 0], [], 0));
        }, NetworkWorldImage.TileBytes(runtime));
    }

    void INetworkMovement.Remember(MapPoint point, int observer, MapFeatures features, bool immediate)
    {
        int value = StateConversion.EncodeMapFeatures(features);
        if (!immediate)
        { Append([7, point.X, point.Y, value, observer, 0]); }
        else if (DirectTilesEnabled)
        {
            inbox.Send(Host ? (ushort)255 : (ushort)0, Messages.EncodeArguments(151,
                [point.X, point.Y, value, observer, 0, Host ? 0 : 1], [], 0));
        }
    }

    void INetworkMovement.Explore(MapPoint point, int observer) =>
        Append([2, point.X, point.Y, 1 << observer, 1]);

    void INetworkDecisions.BeginTileBatch()
    {
        Array.Clear(tiles);
        used = 1;
        records = 0;
    }

    void INetworkDecisions.BatchFertility(MapPoint point, int value) =>
        Append([3, point.X, point.Y, value]);

    void INetworkDecisions.BatchClaim(MapPoint point, int owner) =>
        Append([6, point.X, point.Y, owner]);

    void INetworkDecisions.BlastFeature(MapPoint point, MapFeatures feature, bool set) =>
        Append([0, point.X, point.Y, StateConversion.EncodeMapFeatures(feature), set ? 1 : 0]);

    Func<bool>? INetworkDecisions.EndTileBatch()
    {
        FlushTiles();
        return inbox.WaitingForFlush ? () => !inbox.WaitingForFlush : null;
    }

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
            Array.Clear(tiles);
            used = 1;
            records = 0;
        }
        else
        { return; }
        // A pending drain already observes all queued writes, including
        // later fragments of the same tile batch.
        if (!inbox.WaitingForFlush)
        { inbox.FlushThen(milliseconds, 5000); }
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
        for (int i = 0; i < count; i++)
        {
            int kind = Read();
            var point = new MapPoint(Read(), Read());
            int value = Read();
            int selector = kind is 0 or 2 or 7 ? Read() : 0;
            int merge = kind == 7 ? Read() : 0;
            ApplyTile(kind, point, value, selector, merge, false);
        }
        Synchronize();
    }

    // N02 §§4,8. A direct message ends in a synchronization flag. The
    // equivalent batch omits that flag and publishes only the final diff.
    private void DirectTile(ArgumentMessage message)
    {
        int kind = (int)message.Header.Kind - 144;
        var args = message.Arguments;
        int forward = kind switch { 0 or 2 => 4, 7 => 5, _ => 3 };
        ApplyTile(kind, new(args[0], args[1]), args[2], args[3], args[4], Host && args[forward] != 0);
    }

    private void ApplyTile(int kind, MapPoint point, int value, int selector, int merge, bool forward)
    {
        var map = World.Map;
        if (kind == 7)
        {
            if ((uint)selector >= 8 || !map.Geometry.InBounds(point) || map.RememberedLayer(selector).Length != map.Geometry.Area)
            { throw new InvalidDataException("Invalid remembered tile"); }
            ref var memory = ref map.Remembered(selector, point);
            var features = StateConversion.DecodeMapFeatures(unchecked((byte)value));
            var previous = memory;
            memory = merge != 0 ? memory | features : features;
            if (forward && memory != previous)
            {
                inbox.Send(255, Messages.EncodeArguments(151,
                    [point.X, point.Y, StateConversion.EncodeMapFeatures(features), selector, merge, 0], [], 0));
            }
            return;
        }
        if ((uint)kind > 6)
        { throw new InvalidDataException("Unknown tile update"); }
        map.ApplyClassic(new((ClassicTileField)kind, point, value, selector, forward),
            new((int)World.Globals.Multiplayer, false, false, true), effect =>
            {
                var mutation = effect.Mutation;
                inbox.Send(255, Messages.EncodeArguments((uint)(144 + kind),
                    [point.X, point.Y, mutation.Operand, kind is 0 or 2 ? mutation.Set : 0, 0, 0], [], 0));
            }, NetworkWorldImage.TileBytes(runtime));
    }
}
