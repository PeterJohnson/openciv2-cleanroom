using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns : INetworkEntities
{
    // N02 §§3–4. A continuation retains the pending request across pumps. Later
    // replies still update the shared result while the remaining queues drain.
    private uint requested;
    private int sentAt;
    private readonly int?[] results = new int?[81];

    int? INetworkEntities.CreateCity(MapPoint position, int civilization) =>
        Request(59, position.X, position.Y, civilization);
    int? INetworkEntities.CreateUnit(UnitType type, CivilizationSlot owner, MapPoint position) =>
        Request(61, type.Value, owner.Value, position.X, position.Y);
    bool INetworkEntities.Lift(UnitSlot unit) => Request(75, unit.Value) != null;
    bool INetworkEntities.Relocate(UnitSlot unit, MapPoint position) => Request(69, unit.Value, position.X, position.Y) != null;
    bool INetworkEntities.DeleteUnit(UnitSlot unit) => Request(55, unit.Value) != null;
    bool INetworkEntities.DeleteCity(CitySlot city) => Request(57, city.Value) != null;

    private int? Request(uint kind, int a, int b = 0, int c = 0, int d = 0)
    {
        if (requested == 0)
        {
            // Publish the attacker's loss counter and damage before the host
            // deletes the unit and synchronizes the owning civilization.
            if (kind == 55)
            { Synchronize(true); }
            requested = kind;
            results[kind + 1] = null;
            inbox.Send(0, Messages.EncodeArguments(kind, [a, b, c, d, 0, 0], [], 0));
            sentAt = GameTicks;
        }
        if (requested != kind)
        {
            throw new InvalidOperationException("Another entity operation is still waiting");
        }
        if (results[kind + 1] == null)
        {
            if (unchecked(GameTicks - sentAt) < 3600)
            {
                return null;
            }
            RequestStop();
        }
        if (inbox.Priority != 0 || inbox.Ordinary != 0)
        {
            return null;
        }
        requested = 0;
        return results[kind + 1] ?? -1;
    }

    private void ReceiveResult(ArgumentMessage message)
    {
        var values = message.Arguments;
        int slot = values[0];
        uint kind = message.Header.Kind;
        results[kind] = kind is 56 or 58 ? 1 : slot;
        if (slot == -1)
        {
            return;
        }
        if (kind is 58 or 60)
        {
            var cities = World.Entities.Cities;
            if ((uint)slot >= cities.Storage.Length || message.Payload.Count != 88)
            {
                throw new InvalidDataException("Invalid network city record");
            }
            var bytes = message.Payload.ToArray();
            cities.Storage[slot] = StateConversion.ToLive(ClassicRecords.DecodeStoredCity(bytes));
            bytes.CopyTo(image.Data[6].Backing, slot * 88);
            if (kind == 60)
            {
                cities.SetEnd(checked((short)values[1]));
                World.Globals.CityEnd = (short)cities.End;
            }
        }
        if (kind == 62)
        {
            World.Entities.Units.SetEnd(checked((short)values[1]));
            World.Globals.UnitEnd = (short)World.Entities.Units.End;
        }
    }

    private void EntityReply(ushort sender, uint kind, int slot)
    {
        var pools = World.Entities;
        bool city = kind is 58 or 60;
        int count = slot < 0 ? 0 : city ? pools.Cities.End : pools.Units.End;
        byte[] payload = slot < 0 ? [] : city ?
            ClassicRecords.Encode(StateConversion.ToStored(pools.Cities.Storage[slot])) :
            ClassicRecords.Encode(StateConversion.ToStored(pools.Units.Storage[slot]));
        if (slot >= 0)
        {
            payload.CopyTo(image.Data[city ? 6 : 5].Backing, slot * payload.Length);
        }
        Synchronize();
        inbox.Send(sender, Messages.EncodeArguments(kind, [slot, count, 0, 0, 0, 0], payload, 0));
    }

    private void ExecuteEntity(ushort sender, ArgumentMessage message)
    {
        if (current != null)
        {
            throw new InvalidOperationException("Cannot enter a second gameplay operation");
        }
        var a = message.Arguments;
        int slot = a[0];
        var units = World.Entities.Units;
        var cities = World.Entities.Cities;
        if (message.Header.Kind is >= 63 and <= 79 && (slot < 0 || slot >= units.End || !units.Scanned[slot].Token.Occupied))
        {
            return;
        }
        // Use a separate context for the remote operation. Preserve the local player's command and dialogs.
        current = new(World, runtime.Process, runtime.GameplayRandom, runtime.PresentationRandom,
            null, default, (_, _) => runtime.Publish(), runtime.Publish);
        try
        {
            switch (message.Header.Kind)
            {
                case 63:
                    Gameplay.Stacks.Detach(slot, true);
                    inbox.Header(sender, 64);
                    break;
                case 65:
                    Gameplay.Stacks.AttachAtFront(slot, new(a[1], a[2]), true);
                    inbox.Header(sender, 66);
                    break;
                case 67:
                    Gameplay.Stacks.MoveToBottom(slot, true);
                    inbox.Header(sender, 68);
                    break;
                case 69:
                    Gameplay.Stacks.Relocate(slot, new(a[1], a[2]), true);
                    inbox.Header(sender, 70);
                    break;
                case 73:
                    int gathered = Gameplay.Cargo.Gather(slot, a[1] != 0, true);
                    inbox.Send(sender, Messages.EncodeArguments(74, [gathered, 0, 0, 0, 0, 0], [], 0));
                    break;
                case 75:
                    Gameplay.Cargo.Lift(slot, true);
                    inbox.Header(sender, 76);
                    break;
                case 77:
                    Gameplay.Lifecycle.Loss.EraseWithCargo(slot, true);
                    inbox.Header(sender, 78);
                    break;
                case 79:
                    Gameplay.Lifecycle.Loss.DestroyAndRedraw(slot, true);
                    inbox.Header(sender, 80);
                    break;
                case 55 when slot >= 0 && slot < units.End && units.Scanned[slot].Token.Occupied:
                    Gameplay.Deletion.Erase(slot, true);
                    EntityReply(sender, 56, slot);
                    break;
                case 57 when slot >= 0 && slot < cities.End && cities.Scanned[slot].Token.Occupied:
                    Gameplay.Lifecycle.Cities.Delete(slot);
                    EntityReply(sender, 58, slot);
                    break;
                case 59 when a[2] is >= 0 and <= 7 && World.Map.Geometry.InBounds(new(a[0], a[1])):
                    var city = Gameplay.Movement.Cities.Create(new((byte)a[2]), new(a[0], a[1]));
                    EntityReply(sender, 60, city is { } target ? target.Value : -1);
                    break;
                case 61 when slot >= 0 && slot < runtime.Process.Rules.Definitions.Units.Length && a[1] is >= 0 and <= 7:
                    using (var operation = Gameplay.Lifecycle.Units.Begin(new((byte)slot), new((byte)a[1]),
                        new(a[2], a[3]), Call + "/create"))
                    {
                        while (!operation.Completed)
                        {
                            if (operation.Resume() != null)
                            {
                                RequestStop();
                                return;
                            }
                        }
                        EntityReply(sender, 62, operation.Result is { } unit ? unit.Value : -1);
                    }
                    break;
            }
        }
        finally
        {
            current = null;
        }
    }
}
