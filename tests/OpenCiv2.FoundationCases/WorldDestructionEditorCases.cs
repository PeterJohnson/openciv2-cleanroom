using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §3 with actual C01/U01/V01/V03 children; authored contract expectations.
    private static WorldDestructionEditor DestructionEditor(EliminationFixture life, Action<CityTarget>? removed = null)
    {
        var d = life.Data;
        var cities = new CityRemoval(life.World, d.Rules, d.Stacks, life.Loss, removed ?? (_ => { }));
        var incidents = new IncidentFixture(life.Random, d);
        return new(life.World, d.Stacks, life.Loss, cities, life.Elimination, incidents.Incidents);
    }

    private static void DestructionEditorStacks()
    {
        var life = new EliminationFixture(); var d = life.Data; var w = life.World; var point = new MapPoint(10, 8);
        d.AddUnit(0, 1, 4, point); d.AddUnit(1, 1, 4, point); d.AddUnit(2, 2, 4, new(14, 8));
        d.AddCity(0, 1, point); w.Civilizations[1].CityCount = 1;
        w.Civilizations[1].MilitaryCount = 2; w.Civilizations[1].UnitsActive[4] = 2; w.UnitTotals[1] = 2;
        w.Globals.ActiveUnit = new(2); w.MovementMode = MovementMode.MoveUnits;
        var editor = DestructionEditor(life);
        using var operation = editor.BeginUnits(point, "stack");
        Equal(true, d.Unit(0).Token.Occupied); Equal(null, operation.Resume()); Equal(ObjectEditResult.Applied, operation.Result);
        Equal(false, d.Unit(0).Token.Occupied || d.Unit(1).Token.Occupied); Equal(true, d.Unit(2).Token.Occupied);
        Equal(true, w.Entities.Cities.Storage[0].Token.Occupied); Equal((short)0, w.Civilizations[1].MilitaryCount);
        Equal((byte)0, w.Civilizations[1].UnitsActive[4]); Equal(0, w.UnitTotals[1]);
        Equal(false, w.Map.TileAt(point).Features.HasFlag(MapFeatures.Unit)); Equal(0, life.Order.Count);
        Equal(0, life.Checks); Equal(false, w.UnitDeletion.Active); Equal(0, life.Restarts);
        byte[] after = NativeWorldCodec.Encode(w, d.Process);
        operation.Resume(new(1)); BytesEqual(after, NativeWorldCodec.Encode(w, d.Process));
        foreach (var absent in new[] { point, new MapPoint(-1, -1) })
        {
            using var empty = editor.BeginUnits(absent, "empty"); Equal(null, empty.Resume()); Equal(ObjectEditResult.Applied, empty.Result);
            BytesEqual(after, NativeWorldCodec.Encode(w, d.Process));
        }
        life.Random.RequireChoicesConsumed();
    }

    private static void DestructionEditorCivilization()
    {
        foreach (int answer in new[] { 0, 1 })
        {
            var life = new EliminationFixture(); var f = new RestartGrantFixture(life.Data); var w = f.World;
            life.Recreate = _ => f.Create(); w.Globals.HumanPlayers = w.Globals.HumanPlayers.With(2);
            f.Data.AddCity(1, 2, new(10, 8)); f.Data.AddCity(2, 2, new(16, 8)); w.Civilizations[2].CityCount = 2;
            f.Data.AddUnit(0, 2, 4, new(20, 8)); f.Data.AddUnit(1, 2, 4, new(22, 8)); f.Data.Unit(1).Home = new(2);
            List<int> removed = [];
            var editor = DestructionEditor(life, city =>
            {
                Equal(false, w.Globals.HumanPlayers.Contains(2)); Equal(true, f.Data.Unit(0).Token.Occupied);
                removed.Add(city.Slot.Value);
            });
            using var operation = editor.BeginCivilization(new(2), "civilization");
            Equal(true, w.Globals.HumanPlayers.Contains(2));
            var pending = operation.Resume(); f.Pending(pending);
            Sequence(new[] { 2, 1 }, removed); Equal((short)0, w.Civilizations[2].CityCount);
            Equal(false, f.Data.Unit(0).Token.Occupied || f.Data.Unit(1).Token.Occupied);
            Equal(true, w.Entities.Cities.Storage[0].Token.Occupied); Equal(1, life.Destructions.Single().Killer);
            Equal(1, life.Restarts); Equal(0, life.Checks); Equal(EndReason.None, w.PendingEndReason);
            byte[] beforeReply = NativeWorldCodec.Encode(w, f.Data.Process);
            Equal(pending, operation.Resume()); BytesEqual(beforeReply, NativeWorldCodec.Encode(w, f.Data.Process));
            Equal(null, operation.Resume(new(answer))); Equal(ObjectEditResult.Applied, operation.Result);
            Equal(answer == 1 ? Government.Anarchy : Government.Despotism, w.Civilizations[1].Government);
            Equal(1, life.Restarts); Equal(1, life.MapRefreshes); Equal(1, f.Research.G.Acquisitions.Count);
            operation.Resume(new(answer)); Equal(1, life.Restarts); Equal(2, removed.Count);
            f.Random.RequireChoicesConsumed(); life.Random.RequireChoicesConsumed();
        }
    }

    private static void DestructionEditorRetainedScan()
    {
        var life = new EliminationFixture(); var f = new RestartGrantFixture(life.Data); var w = f.World;
        life.Recreate = owner => owner == 2 ? f.Create() : throw new InvalidOperationException("No target elimination with a surviving city");
        f.Data.AddCity(1, 3, new(10, 8)); w.Civilizations[3].CityCount = 1; w.Globals.HumanPlayers = w.Globals.HumanPlayers.With(3);
        f.Data.AddUnit(0, 2, 0, new(18, 8)); f.Data.Unit(0).Home = new(1); w.Civilizations[2].UnitsActive[0] = 1;
        f.Data.AddUnit(1, 3, 4, new(20, 8));
        List<int> removed = []; var editor = DestructionEditor(life, city => removed.Add(city.Slot.Value));
        using var operation = editor.BeginCivilization(new(3), "retained");
        f.Pending(operation.Resume()); Equal(true, w.Entities.Cities.Storage[1].Token.Occupied);
        Equal(false, w.Globals.HumanPlayers.Contains(3)); Equal(true, f.Data.Unit(1).Token.Occupied);
        // A real supported-unit loss suspends inside C01. Changes at that decision boundary
        // must not expand S03's captured city scan or turn it into a separate unit purge.
        f.Data.AddCity(2, 3, new(24, 8)); w.Civilizations[3].CityCount = 1;
        Equal(null, operation.Resume(new(0))); Equal(ObjectEditResult.Applied, operation.Result);
        Sequence(new[] { 1 }, removed); Equal(true, w.Entities.Cities.Storage[2].Token.Occupied);
        Equal(true, f.Data.Unit(1).Token.Occupied); Equal(0, life.Destructions.Count); Equal(1, life.Restarts);
        Equal(false, w.CityDeletionActive); f.Random.RequireChoicesConsumed(); life.Random.RequireChoicesConsumed();
    }

    private static void DestructionEditorFailures()
    {
        foreach (byte owner in new byte[] { 0, 2, 8, 255 })
        {
            var life = new EliminationFixture(); var editor = DestructionEditor(life);
            var before = NativeWorldCodec.Encode(life.World, life.Data.Process);
            using var unavailable = editor.BeginCivilization(new(owner), "invalid");
            unavailable.Resume(); Equal(ObjectEditResult.Unavailable, unavailable.Result);
            BytesEqual(before, NativeWorldCodec.Encode(life.World, life.Data.Process));
        }
        foreach (var input in new[] { OperationInputKind.Cancel, OperationInputKind.Timeout })
        {
            var life = new EliminationFixture(); life.Data.AddUnit(0, 1, 4, new(10, 8));
            int effects = 0; var context = new OperationContext(life.World, life.Data.Process, life.Random, new PresentationRandom(1, "cancel"),
                new(default, new(1)), default, (_, _) => ++effects, () => { });
            using var adapter = new WorldDestructionEditorOperation(DestructionEditor(life).BeginUnits(new(10, 8), "cancel"), _ => new(1));
            byte[] before = NativeWorldCodec.Encode(life.World, life.Data.Process);
            Equal(CommandStatus.Cancelled, adapter.Resume(context, new(input)).Status);
            Equal(CommandStatus.Cancelled, adapter.Resume(context, new()).Status);
            Equal(0, effects); BytesEqual(before, NativeWorldCodec.Encode(life.World, life.Data.Process));
        }
        var failed = new EliminationFixture(); failed.Data.AddCity(0, 1, new(10, 8)); failed.Data.AddUnit(0, 1, 4, new(16, 8));
        using var operation = DestructionEditor(failed, _ => throw new IOException("City removal presentation failed"))
            .BeginCivilization(new(1), "failure");
        Throws<IOException>(() => operation.Resume()); Equal(false, failed.World.Globals.HumanPlayers.Contains(1));
        Equal(false, failed.World.Entities.Cities.Storage[0].Token.Occupied); Equal(true, failed.Data.Unit(0).Token.Occupied);
        Throws<InvalidOperationException>(() => operation.Resume()); Equal(0, failed.Restarts);
        var remote = new EliminationFixture(); remote.World.Globals.Multiplayer = GameMode.Tcp;
        using var network = DestructionEditor(remote).BeginCivilization(new(1), "network");
        Throws<InvalidOperationException>(() => network.Resume()); Equal(true, remote.World.Globals.HumanPlayers.Contains(1));
    }

    private static void DestructionEditorPrivateChoices()
    {
        foreach (bool civilization in new[] { false, true })
            foreach (var input in new[] { OperationInputKind.Choice, OperationInputKind.Cancel })
            {
                using var runtime = new SessionRuntime(new(), new(501));
                var life = new EliminationFixture(data: CreationFixture(new(runtime.Process, runtime.World)));
                var f = new RestartGrantFixture(life.Data); life.Recreate = _ => f.Create();
                int type = civilization ? 4 : 0;
                f.Data.AddUnit(0, 2, type, new(12, 8)); f.World.Civilizations[2].UnitsActive[type] = 1;
                var editor = DestructionEditor(life); ParticipantId deciderSeat = default;
                runtime.RegisterCommand(new(new(1, "test.editor-destruction", "Authored S03 deletion", AccessClass.Player, new([]), new([])),
                    (_, _, _) => new(), _ => new WorldDestructionEditorOperation(civilization
                        ? editor.BeginCivilization(new(2), "private") : editor.BeginUnits(new(12, 8), "private"), _ => deciderSeat)));
                runtime.BeginClientSession(new()); var actor = SessionClient(runtime, 3); var decider = SessionClient(runtime, 1); var outsider = SessionClient(runtime, 4);
                deciderSeat = decider.Identity.Participant;
                var id = actor.Submit(new("test.editor-destruction", new([]))).Correlation.Command; Equal(true, runtime.AdvanceOne());
                var prompt = RequiredInteraction(decider, id); Equal(null, RequiredResult(actor, id).Interaction); Equal(null, outsider.Result(id));
                Equal(false, actor.Reply(prompt, 1).Accepted); Equal(false, outsider.Reply(prompt, 1).Accepted);
                Equal(false, f.Data.Unit(0).Token.Occupied); Equal(1, life.Restarts);
                if (input == OperationInputKind.Choice) { Equal(true, decider.Reply(prompt, 1).Accepted); }
                else { Equal(true, decider.Cancel(id).Accepted); }
                Equal(true, runtime.AdvanceOne()); var result = RequiredResult(actor, id);
                Equal(CommandStatus.Completed, result.Status);
                Equal(1, result.Committed.Count(e => e.Name == "editor.destruction.completed"));
                Equal(input == OperationInputKind.Choice ? Government.Anarchy : Government.Despotism, f.World.Civilizations[1].Government);
                Equal(false, runtime.AdvanceOne()); Equal(1, life.Restarts); Equal(1, f.Research.G.Acquisitions.Count);
                f.Random.RequireChoicesConsumed(); life.Random.RequireChoicesConsumed();
            }
        var timed = new EliminationFixture(); var grant = new RestartGrantFixture(timed.Data); timed.Recreate = _ => grant.Create();
        grant.Data.AddUnit(0, 2, 0, new(12, 8)); grant.World.Civilizations[2].UnitsActive[0] = 1;
        int effects = 0;
        var context = new OperationContext(grant.World, grant.Data.Process, grant.Random, new PresentationRandom(1, "timeout"),
            new(default, new(1)), default, (_, _) => ++effects, () => { });
        using var adapter = new WorldDestructionEditorOperation(DestructionEditor(timed).BeginUnits(new(12, 8), "timeout"), _ => new(1));
        Equal(CommandStatus.AwaitingInteraction, adapter.Resume(context, new()).Status);
        Equal(CommandStatus.Completed, adapter.Resume(context, new(OperationInputKind.Timeout)).Status);
        Equal(false, grant.Data.Unit(0).Token.Occupied); Equal(Government.Despotism, grant.World.Civilizations[1].Government);
        Equal(1, effects); Equal(1, timed.Restarts); grant.Random.RequireChoicesConsumed(); timed.Random.RequireChoicesConsumed();
    }
}
