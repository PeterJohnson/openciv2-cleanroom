using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns : INetworkEntities
{
    // N02 §§3–4. A continuation retains the pending request across pumps. Later
    // replies still update the shared result while the remaining queues drain.
    private uint requested;
    private int sentAt;
    private bool drainingEntity;
    private Func<bool>? entityTimeout;
    private readonly int?[] results = new int?[99];
    int? INetworkEntities.NewCivilization(int civilization) => Request(95, civilization);
    int? INetworkEntities.CheckCivilization(int civilization, int killer) => Request(96, civilization, killer);
    bool INetworkEntities.Retire(int civilization) => Request(52, civilization) != null;

    int? INetworkEntities.CreateCity(MapPoint position, int civilization) =>
        Request(59, position.X, position.Y, civilization);
    int? INetworkEntities.CreateUnit(UnitType type, CivilizationSlot owner, MapPoint position) =>
        Request(61, type.Value, owner.Value, position.X, position.Y);
    bool INetworkEntities.Detach(UnitSlot unit) => Request(63, unit.Value) != null;
    bool INetworkEntities.Attach(UnitSlot unit, MapPoint position) => Request(65, unit.Value, position.X, position.Y) != null;
    bool INetworkEntities.Bottom(UnitSlot unit) => Request(67, unit.Value) != null;
    int? INetworkEntities.Gather(UnitSlot unit, bool lift) => Request(73, unit.Value, lift ? 1 : 0);

    // A retained placement loop can hold this interface across promotion.
    // Drain the old host's reply once, then execute new steps as the host.
    bool INetworkEntities.Lift(UnitSlot unit)
    {
        if (!Host || requested != 0)
        { return Request(75, unit.Value) != null; }
        Gameplay.Cargo.Lift(unit.Value, true);
        return true;
    }

    bool INetworkEntities.Relocate(UnitSlot unit, MapPoint position)
    {
        if (!Host || requested != 0)
        { return Request(69, unit.Value, position.X, position.Y) != null; }
        Gameplay.Stacks.Relocate(unit.Value, position, true);
        return true;
    }

    bool INetworkEntities.EraseCargo(UnitSlot unit) => Request(77, unit.Value) != null;
    bool INetworkEntities.Destroy(UnitSlot unit) => Request(79, unit.Value) != null;
    int? INetworkEntities.AcquireWonder(int owner, CitySlot city, int wonder, int cost, int improvement) =>
        Request(71, owner, city.Value, wonder, cost, improvement);
    bool INetworkEntities.DeleteUnit(UnitSlot unit) => Request(55, unit.Value) != null;
    bool INetworkEntities.DeleteCity(CitySlot city) => Request(57, city.Value) != null;

    private int? Request(uint kind, int a, int b = 0, int c = 0, int d = 0, int e = 0)
    {
        uint ack = kind is 95 or 96 ? kind + 2 : kind + 1;
        int pending = kind is 95 or 96 ? -27 : -2;
        if (requested == 0)
        {
            // Publish the attacker's loss counter and damage before the host
            // deletes the unit and synchronizes the owning civilization.
            if (kind is 55 or 71 or 77 or 79)
            { Synchronize(true); }
            requested = kind;
            results[ack] = pending;
            drainingEntity = false;
            inbox.Send(0, Messages.EncodeArguments(kind, [a, b, c, d, e, 0], [], 0));
            sentAt = GameTicks;
        }
        if (requested != kind)
        {
            throw new InvalidOperationException("Another entity operation is still waiting");
        }
        // U01, C01 and V01 leave the wait once. During the notice and drain
        // later replies can overwrite even a previously acknowledged result.
        if (!drainingEntity)
        {
            if (results[ack] == pending)
            {
                if (unchecked(GameTicks - sentAt) < 3600)
                { return null; }
                if (kind == 71)
                { return FinishRequest(0); }
                entityTimeout = BeginServerTimeout(drain: true);
            }
            drainingEntity = true;
        }
        if (entityTimeout != null ? !entityTimeout() : inbox.Priority != 0 || inbox.Ordinary != 0)
        { return null; }
        entityTimeout = null;
        return FinishRequest(results[ack]);
    }

    private int? FinishRequest(int? result)
    {
        requested = 0;
        if (Host)
        { World.RemoteEntities = null; }
        return result;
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

    // The same nested contact continuation is used for unit creation and a
    // city creation that supplies defenders. The request owns no local player.
    private sealed class Creating(NetworkTurns owner, Func<ResearchReply?, DiplomaticContactDecision?> resume,
        Func<bool> complete, Action release) : IContinuation
    {
        private DiplomaticContactDecision? pending;
        private InteractionSpec? window;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            var previous = pending;
            pending = resume(DiplomaticContactInteraction.Reply(previous, input));
            if (!ReferenceEquals(previous, pending))
            { window = null; }
            if (pending != null)
            {
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: DiplomaticContactInteraction.Prompt(context, pending, owner.recipient, owner.presentation.Intelligence, ref window));
            }
            return complete() ? new() : new(CommandStatus.Pending) { ReadyToContinue = true };
        }
        public void Dispose() => release();
    }

    // A private call for help can break an alliance during another player's turn.
    // A08 reviews can also return marked intruders to their nearest city.
    private bool ExpulsionRequest(ushort sender, ArgumentMessage message)
    {
        if (simultaneous || Finished || Transferring)
        { return false; }
        int participant = lobby.Players.FirstOrDefault(p => p.Connection == sender && p.Active == 1 &&
            p.Civilization > 0 && !pendingHumans.Contains(p.Civilization))?.Civilization ?? -1;
        int slot = message.Arguments[0];
        if (participant < 1 || (uint)slot >= World.Entities.Units.End || !World.Entities.Units.Scanned[slot].Token.Occupied)
        { return false; }
        if (message.Header.Kind == 75)
        { return Gameplay.Diplomacy.War.CanExpel(new((ushort)slot), participant); }
        var unit = World.Entities.Units.Scanned[slot];
        var point = new MapPoint(message.Arguments[1], message.Arguments[2]);
        if (unit.Owner.Value == participant && unit.Flags.BorderIntruder && unit.Position != point &&
            World.Map.Geometry.InBounds(unit.Position) && CityQueries.Nearest(World, unit.Position, participant).Slot is { } home)
        { return World.Entities.Cities.At(home).Position == point; }
        return unit.Position == UnitStaging.Lifted(unit.Owner.Value) && World.Map.Geometry.InBounds(point)
            && CityQueries.At(World, point) is { } city && World.Entities.Cities.At(city).Owner == unit.Owner;
    }

    private IEnumerable<IContinuation?> ExecuteEntity(ushort sender, ArgumentMessage message)
    {
        var a = message.Arguments;
        int slot = a[0];
        var units = World.Entities.Units;
        var cities = World.Entities.Cities;
        uint kind = message.Header.Kind;
        if (kind is 55 or 63 or 65 or 67 or 69 or 73 or 75 or 77 or 79 &&
            (slot < 0 || slot >= units.End || !units.Scanned[slot].Token.Occupied))
        { yield break; }
        var life = Gameplay.Lifecycle;
        void Reply(uint id, int value) => inbox.Send(sender, Messages.EncodeArguments(id, [value, 0, 0, 0, 0, 0], [], 0));
        switch (kind)
        {
            case 52 when slot is >= 1 and <= 7:
                yield return new CivilizationRemovalOperation(life.Civilizations.Begin(slot, 0, 0, Call + "/retire"), recipient, presentation.Intelligence);
                Synchronize();
                inbox.Header(sender, 53);
                break;
            case 95 when slot is >= 1 and <= 7:
                var created = life.Create(slot, Call + "/new-civ");
                yield return new CivilizationCreationOperation(created, recipient, presentation.Intelligence);
                Synchronize();
                Reply(97, created.Result!.Value);
                break;
            case 96 when slot is >= 0 and <= 7 && a[1] is >= -1 and <= 7:
                var check = life.Elimination.Begin(slot, a[1], Call + "/check-civ", life.Incidents);
                yield return new CivilizationEliminationOperation(check, recipient, presentation.Intelligence);
                Synchronize();
                Reply(98, check.Result!.Value);
                break;
            case 71 when slot is >= 0 and <= 7 && a[1] >= 0 && a[1] < cities.End && cities.Scanned[a[1]].Token.Occupied &&
                a[2] is >= 0 and < RuleLimits.Wonders && a[4] == 39 + a[2]:
                int won = CityProduction.AcquireWonder(World, slot, new((ushort)a[1]), a[2], a[4]);
                if (won != 0)
                { yield return null; }
                Reply(72, won);
                break;
            case 63:
                Gameplay.Stacks.Detach(slot, true);
                yield return null;
                inbox.Header(sender, 64);
                break;
            case 65:
                Gameplay.Stacks.AttachAtFront(slot, new(a[1], a[2]), true);
                yield return null;
                inbox.Header(sender, 66);
                break;
            case 67:
                bool changed = units.Scanned[slot].Next != null;
                Gameplay.Stacks.MoveToBottom(slot, true);
                if (changed)
                { yield return null; }
                inbox.Header(sender, 68);
                break;
            case 69:
                Gameplay.Stacks.Relocate(slot, new(a[1], a[2]), true);
                yield return null;
                inbox.Header(sender, 70);
                break;
            case 73:
                int gathered = Gameplay.Cargo.Gather(slot, a[1] != 0, true);
                yield return null;
                inbox.Send(sender, Messages.EncodeArguments(74, [gathered, 0, 0, 0, 0, 0], [], 0));
                break;
            case 75:
                Gameplay.Cargo.Lift(slot, true);
                yield return null;
                inbox.Header(sender, 76);
                break;

            case 55 or 77 or 79:
                var position = units.Scanned[slot].Position;
                var loss = kind switch
                {
                    55 => life.Elimination.BeginDelete(slot, true, Call + "/delete", life.Incidents),
                    77 => life.Elimination.BeginEraseCargo(life.Loss, slot, Call + "/cargo", life.Incidents),
                    _ => life.Elimination.BeginDestroy(life.Loss, slot, Call + "/destroy", life.Incidents)
                };
                yield return new CivilizationEliminationOperation(loss, recipient, presentation.Intelligence);
                if (kind == 79)
                {
                    inbox.Send(255, Messages.EncodeArguments(114, [position.X, position.Y, 0, 0, 0, 0], [], 0));
                }
                else
                { yield return null; }
                if (kind == 55)
                { EntityReply(sender, 56, slot); }
                else
                { inbox.Header(sender, kind + 1); }
                break;
            case 57 when slot >= 0 && slot < cities.End && cities.Scanned[slot].Token.Occupied:
                yield return new CivilizationEliminationOperation(life.Elimination.BeginRemoveCity(life.Cities, slot, Call + "/remove-city", life.Incidents), recipient, presentation.Intelligence);
                EntityReply(sender, 58, slot);
                break;
            case 59 when a[2] is >= 0 and <= 7 && World.Map.Geometry.InBounds(new(a[0], a[1])):
                var city = Gameplay.Movement.Cities.Begin(new((byte)a[2]), new(a[0], a[1]), Call + "/create-city");
                yield return new Creating(this, city.Resume, () => city.Completed, city.Dispose);
                EntityReply(sender, 60, city.Result is { } target ? target.Value : -1);
                break;
            case 61 when slot >= 0 && slot < runtime.Process.Rules.Definitions.Units.Length && a[1] is >= 0 and <= 7:
                var unit = life.Units.Begin(new((byte)slot), new((byte)a[1]), new(a[2], a[3]), Call + "/create-unit");
                yield return new Creating(this, unit.Resume, () => unit.Completed, unit.Dispose);
                yield return null;
                EntityReply(sender, 62, unit.Result is { } result ? result.Value : -1);
                break;
            default:
                yield break;
        }
        if (kind is >= 55 and <= 71)
        { yield return null; }
    }
}
