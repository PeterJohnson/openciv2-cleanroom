using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Authored U02/W06/V03 path: charged land arrival -> scroll -> government choice.
    // Uses the real owner command and seeded RNG, not an injected continuation.
    public static void WithDesktopHutMove(Action<SinglePlayerGame, SessionRuntime, UnitTarget> run)
        => WithOrdinaryOwner((game, runtime) =>
        {
            var rules = runtime.Process.Rules.Definitions;
            rules.Governments[(int)Government.Despotism] = rules.Governments[(int)Government.Despotism] with { Identity = new("despotism", "Despotism") };
            rules.Governments[(int)Government.Monarchy] = rules.Governments[(int)Government.Monarchy] with { Identity = new("monarchy", "Monarchy") };
            for (int i = 0; i < RuleLimits.Advances; ++i)
                rules.Advances[i] = rules.Advances[i] with { Enabled = i == AdvanceIds.Monarchy };
            var selected = PrepareDesktopHutMove(game, runtime);
            run(game, runtime, selected);
        });

    private static UnitTarget PrepareDesktopHutMove(SinglePlayerGame game, SessionRuntime runtime)
    {
        var world = runtime.World;
        var selected = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        var from = new MapPoint(18, 12); var to = new MapPoint(20, 12);
        foreach (var point in new[] { from, to })
        {
            ref var tile = ref world.Map.TileAt(point);
            tile.Terrain = Terrain.Grassland; tile.Features = default;
        }
        new StackOperations(world, new(100_000, 100)).Relocate(selected.Slot.Value, from, false);
        ref var unit = ref world.Entities.Units.At(selected.Slot);
        unit.MovesUsed = 0; unit.Orders = UnitOrder.None;
        world.Map.TileAt(to).Owner = null;
        for (int seed = 0; !world.Map.Hut(to) && seed < 65536; ++seed) world.Map.PatternSeed = (ushort)seed;
        Equal(true, world.Map.Hut(to));
        world.Globals.Turn = 12;
        world.Civilizations[game.Player.Identity.Observer.Value].Government = Government.Despotism;
        world.Civilizations[game.Player.Identity.Observer.Value].Advances = default;
        // Find a deterministic ordinary RNG seed whose first hut outcome is scrolls.
        for (ulong seed = 0; ; ++seed)
        {
            var random = new GameplayRandom(seed, runtime.GameplayRandom.Context);
            if (random.PrimaryModulo(new ChoiceKey("fixture", "hut"), 5) != 4) continue;
            runtime.GameplayRandom.Restore(new GameplayRandom(seed, runtime.GameplayRandom.Context).Capture(), 0);
            break;
        }
        return new(selected.Slot, selected.Token);
    }

    private static CommandRequest ArrivalMoveRequest(UnitTarget unit) => new(PlayerMovementCommands.Move,
        new([new("unit", new CommandValue.Unit(unit)), new("direction", new CommandValue.Integer(1))]));

    private static void SameArrivalMoveWorld(SessionRuntime a, SessionRuntime b)
    {
        Sequence(NativeWorldCodec.Encode(a.World, a.Process), NativeWorldCodec.Encode(b.World, b.Process));
        Equal(a.GameplayRandom.Capture(), b.GameplayRandom.Capture());
        Equal(a.PresentationRandom.Capture(), b.PresentationRandom.Capture());
    }

    public static void CompareArrivalMoveOwners(NativeSinglePlayerOwnerState first, NativeSinglePlayerOwnerState second)
        => WithRestoredOrdinaryOwner(first, (a, left) => WithRestoredOrdinaryOwner(second, (b, right) =>
        {
            SameArrivalMoveWorld(left, right);
            Equal(first.PendingPlayerCommand, second.PendingPlayerCommand);
            if (first.PendingPlayerCommand is { } command)
                Equal(a.Game.Player.Result(command), b.Game.Player.Result(command));
        }));

    private static void HutMoveNativeResume()
    {
        foreach (bool accepted in new[] { false, true })
            foreach (int choice in new[] { -1, 0, 1 })
                WithDesktopHutMove((game, runtime, unit) =>
                {
                    var command = game.Player.Submit(ArrivalMoveRequest(unit)).Correlation.Command;
                    Equal(false, game.CanCaptureNativeOwner); // The queued movement has no admitted checkpoint.
                    for (int i = 0; i < 100 && game.Player.Result(command)!.Status == CommandStatus.Pending; ++i)
                        Equal(true, game.AdvanceOne());
                    var update = game.Player.Result(command)!;
                    Equal(CommandStatus.AwaitingInteraction, update.Status);
                    var prompt = update.Interaction!;
                    Equal(true, prompt.Spec.Prompt.Contains("Begin a revolution", StringComparison.Ordinal));
                    var world = runtime.World; int human = game.Player.Identity.Observer.Value;
                    Equal(new MapPoint(20, 12), world.Entities.Units.At(unit.Slot).Position);
                    Equal(true, world.Entities.Units.At(unit.Slot).MovesUsed > 0);
                    Equal(false, world.Map.Hut(new(20, 12)));
                    Equal(true, world.Civilizations[human].Advances.Contains(AdvanceIds.Monarchy));
                    Equal(false, game.Player.Reply(prompt.Id, 99).Accepted);
                    if (accepted) Equal(true, Answer(game).Accepted);
                    Equal(true, game.CanCaptureNativeOwner);
                    byte[] bytes = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner());
                    Equal("OC2ONE15", Encoding.ASCII.GetString(bytes, 0, 8));
                    var saved = NativeSinglePlayerOwnerStateCodec.Decode(bytes);
                    Sequence(bytes, NativeSinglePlayerOwnerStateCodec.Encode(saved));
                    WithRestoredOrdinaryOwner(saved, (restoration, target) =>
                    {
                        var restored = restoration.Game;
                        Equal(command, saved.PendingPlayerCommand);
                        SameArrivalMoveWorld(runtime, target);
                        Equal(game.Player.Result(command), restored.Player.Result(command));
                        Equal(game.Player.Updates(), restored.Player.Updates());
                        if (!accepted)
                        {
                            Equal(false, restored.AdvanceOne());
                            Equal(true, Answer(game).Accepted);
                            Equal(true, Answer(restored).Accepted);
                        }
                        Equal(false, restored.Player.Reply(prompt.Id, choice).Accepted);
                        for (int i = 0; i < 100 && !game.Player.Result(command)!.Status.Terminal(); ++i)
                        { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                        Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                        Equal(game.Player.Result(command), restored.Player.Result(command));
                        Equal(1, restored.Player.Result(command)!.Committed.Count(e => e.Name == "movement.completed"));
                        Equal(1, restored.Player.Result(command)!.Committed.Count(e => e.Name == "unit.move.completed"));
                        SameArrivalMoveWorld(runtime, target);
                        Equal(choice != 1 ? Government.Despotism : Government.Anarchy, target.World.Civilizations[human].Government);
                        Equal(false, target.World.UnitMovementActive);
                        Equal(false, restored.AdvanceOne());
                        Equal(true, restored.CanCaptureNativeOwner);
                    });
                    InputReceipt Answer(SinglePlayerGame owner) => choice < 0 ? owner.Player.Cancel(command) : owner.Player.Reply(prompt.Id, choice);
                });
    }

    private static void HutMoveNativeAdmission()
    {
        foreach (bool complete in new[] { false, true })
        {
            var choices = HutStart(4, HutDraw("scroll-start", 100, AdvanceIds.Monarchy))
                .Select(c => c with { Key = c.Key with { Call = "move/0/finish/hut" } }).ToList();
            var f = new DispatcherFixture(choices, CreationFixture(), retainGrants: true);
            f.World.Globals.HumanPlayers = CivilizationSet.Only(1);
            f.World.Civilizations[1].Government = Government.Despotism;
            f.Data.Rules.Advances[AdvanceIds.Monarchy] = f.Data.Rules.Advances[AdvanceIds.Monarchy] with { Enabled = true };
            var target = Enumerable.Range(4, 28).SelectMany(x => Enumerable.Range(4, 16).Select(y => new MapPoint(x, y)))
                .First(p => f.World.Map.Geometry.InBounds(p) && f.World.Map.HutCandidate(p) && f.Data.Stacks.FirstAt(p) < 0 && f.World.Map.CityOwner(p) is null);
            f.World.Map.TileAt(target).Owner = null;
            f.Data.Stacks.Relocate(0, new(target.X - 2, target.Y), false);
            using var original = f.Begin();
            Equal(true, original.Resume() is MovementDecision.Finish { Decision: MovementCompletionDecision.Grant });
            var saved = original.CaptureArrival();
            original.Dispose();
            f.World.UnitMovementActive = true; // Restore the saved world's lease, without rerunning its prefix.
            using var resumed = f.Dispatcher.RestoreArrival(saved);
            Equal(saved, resumed.CaptureArrival());
            if (complete) { resumed.Resume(new(0)); f.Complete(resumed); }
            else resumed.Dispose();
            Equal(false, f.World.UnitMovementActive);
            f.World.UnitMovementActive = true; // A later operation owns the lease now.
            resumed.Dispose();
            Equal(true, f.World.UnitMovementActive);
            f.World.UnitMovementActive = false;
        }
        WithDesktopHutMove((game, runtime, unit) =>
        {
            var command = game.Player.Submit(ArrivalMoveRequest(unit)).Correlation.Command;
            while (game.Player.Result(command)!.Status == CommandStatus.Pending) Equal(true, game.AdvanceOne());
            var outsider = runtime.AddParticipant(new(2));
            var observer = runtime.Bind(outsider, ControllerKind.Scripted);
            var prompt = game.Player.Result(command)!.Interaction!;
            Equal(null, observer.Result(command));
            Equal(false, observer.Reply(prompt.Id, 1).Accepted);
            Equal(false, game.CanCaptureNativeOwner);
            runtime.Revoke(observer.Identity.Controller);
            runtime.RemoveParticipant(outsider);
            var automation = game.Bind(ControllerKind.Automation);
            Equal(false, game.CanCaptureNativeOwnerWithPlayers(new([automation.Identity])));
            game.Revoke(automation.Identity);
            byte[] image = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner());
            foreach (string version in new[] { "01", "02", "07", "14" })
            {
                byte[] bad = image[..^32]; Encoding.ASCII.GetBytes(version).CopyTo(bad, 6);
                Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(NativeRecordSeal(bad)));
            }
            Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(NativeRecordSeal(image[..^33])));
            Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(NativeRecordSeal(image[..^32].Concat(new byte[1]).ToArray())));
            // The request's generation token must still identify the committed moving unit.
            runtime.World.Entities.Units.At(unit.Slot).Token = new(unit.Token.Value + 1);
            var invalid = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
            using var fixture = new LoadedOwnerFixture();
            Throws<InvalidDataException>(() => SinglePlayerGame.RestoreNativeOwner(invalid, NativeOwnerRestoreServices(fixture), new ManualPlatformClock(DateTimeOffset.UnixEpoch)));
            Equal(null, fixture.Candidate);
        });
        WithDesktopHutMove((game, runtime, unit) =>
        {
            var actor = game.Bind(ControllerKind.Automation);
            var command = actor.Submit(ArrivalMoveRequest(unit)).Correlation.Command;
            while (actor.Result(command)!.Status == CommandStatus.Pending) Equal(true, game.AdvanceOne());
            Equal(false, game.CanCaptureNativeOwnerWithPlayers(new([actor.Identity])));
        });
    }
}
