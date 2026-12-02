using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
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
    // S02 §9 / U01 §5 / W03: use the real local gameplay graph and recorded native commands.
    public static void WithScenarioCreationOwner(Action<SinglePlayerGame, SessionRuntime, MapPoint> run, bool contact = false, string? home = null)
        => WithNativeScenarioOwner((game, runtime) =>
        {
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            var world = runtime.World;
            for (int a = 0; a < 8; ++a)
                for (int b = 0; b < 8; ++b)
                {
                    world.Civilizations[a].Treaties[b] = new() { Contact = true, Peace = true };
                    world.Civilizations[a].LastContactTurn[b] = world.Globals.Turn;
                }
            int human = game.Player.Identity.Observer.Value;
            var point = game.Player.OwnUnits().Records.First(u => world.Map.Geometry.InBounds(u.Position)
                && !world.Map.TileAt(u.Position).Ocean).Position;
            if (contact)
            {
                PrepareScenarioCreationContact(world, human, point);
            }
            run(game, runtime, point);
        }, home);

    private static void PrepareScenarioCreationContact(GameState world, int human, MapPoint point, bool aiNeighbor = false)
    {
        int slot = Enumerable.Range(0, world.Entities.Units.End).First(i => world.Entities.Units.Storage[i].Token.Occupied
            && world.Entities.Units.Storage[i].Owner.Value != human
            && (!aiNeighbor || !world.Globals.HumanPlayers.Contains(world.Entities.Units.Storage[i].Owner.Value)));
        int other = world.Entities.Units.Storage[slot].Owner.Value;
        var adjacent = MapNeighborhoods.Directions.Select(d => MapNeighborhoods.Offset(world.Map.Geometry, point, d, world.Globals.Rules.FlatWorld))
            .First(p => world.Map.Geometry.InBounds(p) && world.Map.CityOwner(p) is null && world.Map.UnitOwner(p) is null);
        world.Map.TileAt(adjacent).Terrain = Terrain.Grassland;
        new StackOperations(world, new(1_000_000, 64)).Relocate(slot, adjacent, false);
        world.Globals.Turn = 10;
        world.Globals.CivsAlive = world.Globals.CivsAlive.With(other);
        world.Civilizations[human].Treaties[other] = default;
        world.Civilizations[other].Treaties[human] = default;
        world.Civilizations[human].LastContactTurn[other] = -1;
        world.Diplomacy.AskedEmissary = world.Diplomacy.MeetingActive = world.Diplomacy.InitialEvaluationDone = false;
        world.Diplomacy.EmissaryResponse = 0;
    }

    private static CommandRequest ScenarioCreationRequest(CivilizationSlot owner, MapPoint point, string? locations = null, int type = 0)
        => new(SessionRuntime.ScenarioCreateUnit, new([
            new("civilization", new CommandValue.Civilization(owner)), new("type", new CommandValue.Integer(type)),
            new("locations", new CommandValue.Text(locations ?? JsonSerializer.Serialize(new[] { new[] { -1, -1 }, new[] { point.X, point.Y } }))),
            new("veteran", new CommandValue.Boolean(true))]));

    private static void ScenarioCreationCommandOperands()
    {
        foreach (int variant in Enumerable.Range(0, 8))
        {
            var data = new RevelationFixture(); var point = new MapPoint(20, 12);
            int type = variant < 3 ? 1 : variant == 5 ? 2 : 0;
            data.World.Globals.CivsAlive = CivilizationSet.Only(1);
            if (variant is 0 or 4 or 5) data.World.Map.TileAt(point).Terrain = Terrain.Ocean;
            if (variant == 0) data.AddUnit(0, 2, 0, point);
            if (variant is 1 or 2 or 3)
            { data.AddCity(0, variant == 3 ? 2 : 1, point); data.World.Entities.Cities.Storage[0].Flags.Coastal = variant == 1; }
            if (variant == 6) data.AddUnit(0, 2, 0, point);
            if (variant == 7) data.AddUnit(0, 1, 0, point);
            using var operation = UnitActions(data).BeginCreate(new ScenarioUnitCreation(1, type, new([new(-1, -1), point]), true, null), "native-create");
            Equal(null, operation.Resume());
            bool allowed = variant is 0 or 1 or 5 or 7;
            Equal(allowed ? 1 : 0, operation.Result); Equal(allowed, operation.Invoked);
            if (allowed)
            { Equal(point, data.World.Entities.Units.At(operation.Created!.Value.Slot).Position); }
        }
        foreach (bool foreign in new[] { false, true })
        {
            var data = new RevelationFixture(); data.World.Globals.CivsAlive = CivilizationSet.Only(1);
            data.AddCity(0, foreign ? 2 : 1, new(20, 10)); data.AddCity(1, 1, new(24, 12));
            data.World.Entities.Cities.Storage[0].Name = "HOME"; data.World.Entities.Cities.Storage[1].Name = "home";
            using var operation = UnitActions(data).BeginCreate(new ScenarioUnitCreation(1, 0, new([new(20, 12)]), true, "Home"), "native-home");
            operation.Resume(); Equal(1, operation.Result);
            var created = data.World.Entities.Units.At(operation.Created!.Value.Slot);
            Equal(true, created.Flags.Veteran); Equal(foreign ? null : new CitySlot(0), created.Home);
        }
        var barbarians = new RevelationFixture(); barbarians.World.Globals.CivsAlive = CivilizationSet.Only(0);
        using var barbarian = UnitActions(barbarians).BeginCreate(new ScenarioUnitCreation(0, 0, new([new(20, 12)]), false, null), "native-barbarian");
        barbarian.Resume(); Equal(1, barbarian.Result);
        Equal(new CivilizationSlot(0), barbarians.World.Entities.Units.At(barbarian.Created!.Value.Slot).Owner);
        var contact = CreationContact();
        using var held = RetainedCreation(contact).Begin(new(10), new(1), new(20, 12), "native-identity");
        held.Resume(); var original = held.Created!.Value;
        contact.Data.Unit(original.Slot.Value).Token = new(original.Token.Value + 1);
        held.Resume(new(1)); Equal(true, held.Completed); Equal(original, held.Created);
        Equal(false, original.Token == contact.Data.Unit(original.Slot.Value).Token);
        var full = new RevelationFixture(); full.World.Globals.CivsAlive = CivilizationSet.Only(1);
        full.World.Entities.Units.SetEnd(EntityLimits.Units);
        for (int i = 0; i < EntityLimits.Units; ++i) full.Unit(i).Token = new((uint)i + 1);
        using var capacity = UnitActions(full).BeginCreate(new ScenarioUnitCreation(1, 0, new([new(20, 12)]), false, null), "native-capacity");
        capacity.Resume(); Equal(0, capacity.Result); Equal(true, capacity.Invoked); Equal(null, capacity.Created);
        WithScenarioCreationOwner((game, runtime, point) =>
        {
            runtime.Process.Tokens.NextUnit = 0; // F02 wrapping allocation retains zero; the returned target is already stale.
            var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioCreateUnit]));
            var command = client.Submit(ScenarioCreationRequest(game.Player.Identity.Observer, point)).Correlation.Command;
            Equal(true, game.AdvanceOne()); var result = client.Result(command)!;
            Equal(CommandStatus.Completed, result.Status);
            Equal(0u, ((CommandValue.Unit)CommandDescriptor.Value(result.Result, "unit")).Value.Token.Value);
            RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        });
    }

    private static void ScenarioCreationCommandOwner() => WithScenarioCreationOwner((game, runtime, point) =>
    {
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.Units, [SessionRuntime.ScenarioCreateUnit]));
        var request = ScenarioCreationRequest(game.Player.Identity.Observer, point);
        Equal("command_not_available", game.Player.Submit(request).Code);
        var page = client.Units();
        uint next = runtime.Process.Tokens.NextUnit;
        using var recording = BeginFixtureNativeReplay(game);
        var command = client.Submit(request).Correlation.Command;
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
        {
            Equal(next, target.Process.Tokens.NextUnit);
            Equal(true, restored.Game.AdvanceOne());
            Equal(CommandStatus.Completed, restored.Scenarios[0].Result(command)!.Status);
            Equal(false, restored.Game.AdvanceOne());
        });
        Equal(true, game.AdvanceOne());
        var result = client.Result(command)!;
        Equal(CommandStatus.Completed, result.Status);
        Equal(new CommandValue.Integer(1), CommandDescriptor.Value(result.Result, "result"));
        Equal(new CommandValue.Boolean(true), CommandDescriptor.Value(result.Result, "invoked"));
        Equal(1, result.Committed.Count); Equal(request.Arguments, result.Committed[0].Values);
        var created = ((CommandValue.Unit)CommandDescriptor.Value(result.Result, "unit")).Value;
        Equal(next, created.Token.Value);
        ref readonly var unit = ref runtime.World.Entities.Units.At(created.Slot);
        Equal(created.Token, unit.Token); Equal(point, unit.Position); Equal(true, unit.Flags.Veteran); Equal(null, unit.Home);
        Equal(true, client.Units(revision: page.Revision).Stale);
        Equal(false, page.Items.Any(u => u.Target == created));
        byte[] current = ScenarioCommandStateCodec.Encode(runtime.CaptureScenarioCommands());
        byte[] damaged = current[..^32];
        // A terminal one-command image ends with four false flags and an empty ready list.
        // Remove the newly added absent slots to exercise both older encodings.
        Sequence(new byte[8], damaged[^8..]);
        foreach (bool versionTwo in new[] { false, true })
        {
            byte[] legacy = [.. damaged[..^(versionTwo ? 6 : 7)], .. damaged[^5..]];
            legacy[7] = (byte)(versionTwo ? '2' : '1');
            // Compare the same capture: a later capture may sample a newer clock.
            Sequence(current,
                ScenarioCommandStateCodec.Encode(ScenarioCommandStateCodec.Decode(NativeRecordSeal(legacy))));
        }
        string locations = ((CommandValue.Text)CommandDescriptor.Value(request.Arguments, "locations")).Value;
        int locationOffset = damaged.AsSpan().IndexOf(Encoding.Unicode.GetBytes(locations));
        Equal(true, locationOffset >= 0); damaged[locationOffset] = (byte)'{';
        Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(NativeRecordSeal(damaged)));
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
        {
            Equal(result, restored.Scenarios[0].Result(command)); Equal(false, restored.Game.AdvanceOne());
            SameNativeReplayWorld(runtime, target);
        });
        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
    });

    private static void ScenarioCreationCommandAdmission()
    {
        foreach (string mode in new[] { "dead", "ocean", "empty", "cancel", "revoke" })
            WithScenarioCreationOwner((game, runtime, point) =>
            {
                var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioCreateUnit]));
                var denied = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, []));
                var owner = game.Player.Identity.Observer;
                var request = ScenarioCreationRequest(owner, point, mode == "empty" ? "[]" : null);
                Equal("command_not_available", denied.Submit(request).Code);
                foreach (string malformed in new[] { "{}", "[[1]]", "[[1,2,3]]", "[[1.5,2]]", "[[2147483648,2]]", "[[null,2]]", "[", "[[]]",
                    "[" + string.Join(',', Enumerable.Repeat("[0,0]", 11)) + "]" })
                { Equal(CommandStatus.Rejected, client.Submit(ScenarioCreationRequest(owner, point, malformed)).Status); }
                Equal("invalid_creation_operands", client.Submit(ScenarioCreationRequest(owner, point, type: -1)).Code);
                uint next = runtime.Process.Tokens.NextUnit;
                var command = client.Submit(request).Correlation.Command;
                if (mode == "dead") runtime.World.Globals.CivsAlive = runtime.World.Globals.CivsAlive.With(owner.Value, false);
                if (mode == "ocean") runtime.World.Map.TileAt(point).Terrain = Terrain.Ocean;
                if (mode == "cancel") Equal(true, client.Cancel(command).Accepted);
                if (mode == "revoke") game.Revoke(client.Identity);
                while (game.AdvanceOne()) { }
                Equal(next, runtime.Process.Tokens.NextUnit);
                RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                if (mode == "revoke") return;
                var result = client.Result(command)!; Equal(0, result.Committed.Count);
                Equal(mode == "cancel" ? CommandStatus.Cancelled : CommandStatus.Completed, result.Status);
                if (mode != "cancel") Equal(new CommandValue.Integer(0), CommandDescriptor.Value(result.Result, "result"));
            });
    }

    private static void ScenarioCreationCommandContact()
    {
        foreach (string mode in new[] { "decline", "cancel", "denied", "revoke" })
            WithScenarioCreationOwner((game, runtime, point) =>
            {
                var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.Units, [SessionRuntime.ScenarioCreateUnit],
                    mode == "denied" ? [] : [new(game.Player.Identity.Participant, game.Player.Identity.Observer)]));
                uint next = runtime.Process.Tokens.NextUnit;
                using var recording = BeginFixtureNativeReplay(game);
                var command = client.Submit(ScenarioCreationRequest(game.Player.Identity.Observer, point)).Correlation.Command;
                Equal(true, game.AdvanceOne());
                var update = client.Result(command)!; Equal(1, update.Committed.Count);
                Equal(next + 1, runtime.Process.Tokens.NextUnit);
                if (mode == "denied")
                {
                    Equal(CommandStatus.Failed, update.Status);
                    Equal(false, client.Units().Items.Single(u => u.Target.Token.Value == next).Orders == UnitOrder.GoTo);
                }
                else
                {
                    Equal(CommandStatus.AwaitingInteraction, update.Status);
                    Equal(game.Player.Identity.Participant, update.Interaction!.Recipient);
                    Equal(0, game.Player.Result(command)!.Committed.Count);
                    Equal(true, game.CanCaptureNativeScenarioOwner);
                    if (mode == "decline")
                    {
                        byte[] image = ScenarioCommandStateCodec.Encode(runtime.CaptureScenarioCommands());
                        Equal(true, image.AsSpan().StartsWith("OC2CMD03"u8));
                        int start = image.AsSpan().IndexOf("OC2CON01"u8);
                        Equal(true, start > 4);
                        int length = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(start - 4));
                        var retained = NativeContactStateCodec.DecodeScenarioCreation(image.AsSpan(start, length));
                        var changed = NativeContactStateCodec.Encode(retained with
                        { Resolved = retained.Resolved! with { Veteran = !retained.Resolved.Veteran } });
                        Equal(length, changed.Length);
                        changed.CopyTo(image, start);
                        Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(NativeRecordSeal(image[..^32])));
                    }
                    var waiting = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                    WithRestoredNativeOwnerState(waiting, (restored, target) =>
                    {
                        Equal(update, restored.Scenarios[0].Result(command));
                        Equal(0, restored.Game.Player.Result(command)!.Committed.Count);
                        SameNativeReplayWorld(runtime, target);
                        Equal(false, restored.Game.AdvanceOne());
                        Equal(true, restored.Game.Player.Reply(update.Interaction.Id, 1).Accepted);
                        Equal(true, restored.Game.AdvanceOne());
                        Equal(CommandStatus.Completed, restored.Scenarios[0].Result(command)!.Status);
                        Equal(next + 1, target.Process.Tokens.NextUnit);
                    });
                    if (mode == "revoke") game.Revoke(client.Identity);
                    else if (mode == "cancel") Equal(true, client.Cancel(command).Accepted);
                    else Equal(true, game.Player.Reply(update.Interaction.Id, 1).Accepted);
                    var accepted = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                    WithRestoredNativeOwnerState(accepted, (restored, target) =>
                    {
                        SameNativeReplayWorld(runtime, target);
                        for (int i = 0; i < 100 && game.AdvanceOne(); ++i) { }
                        for (int i = 0; i < 100 && restored.Game.AdvanceOne(); ++i) { }
                        if (mode != "revoke") Equal(client.Result(command), restored.Scenarios[0].Result(command));
                        SameNativeReplayWorld(runtime, target);
                        Equal(next + 1, target.Process.Tokens.NextUnit);
                        RoundTripNativeOwner(restored.Game.CaptureNativeScenarioOwner());
                    });
                    if (mode != "revoke") Equal(CommandStatus.Completed, client.Result(command)!.Status);
                }
                Equal(next + 1, runtime.Process.Tokens.NextUnit);
                RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
            }, contact: true);
        ScenarioCreationConversationCheckpoints();
    }

    private static void ScenarioCreationConversationCheckpoints()
    {
        foreach (bool intelligence in new[] { false, true })
            WithScenarioCreationOwner((game, runtime, point) =>
            {
                if (intelligence)
                    for (int other = 1; other < EntityLimits.Civilizations; ++other)
                    { runtime.World.Civilizations[game.Player.Identity.Observer.Value].Treaties[other].Embassy = true; }
                var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioCreateUnit],
                    [new(game.Player.Identity.Participant, game.Player.Identity.Observer)]));
                uint next = runtime.Process.Tokens.NextUnit;
                using var recording = BeginFixtureNativeReplay(game);
                var command = client.Submit(ScenarioCreationRequest(game.Player.Identity.Observer, point)).Correlation.Command;
                Equal(true, game.AdvanceOne());
                int decisions = 0;
                bool visitedIntelligence = false, offeredGift = false;
                for (int step = 0; step < 50 && !client.Result(command)!.Status.Terminal(); ++step)
                {
                    if (client.Result(command)!.Interaction is not { } prompt)
                    { Equal(true, game.AdvanceOne()); continue; }
                    ++decisions;
                    int reply = prompt.Spec.Choices[0];
                    if (prompt.Spec.Prompt.StartsWith("Receive an emissary", StringComparison.Ordinal)
                        && intelligence && !visitedIntelligence && prompt.Spec.Choices.Contains(2))
                    { reply = 2; visitedIntelligence = true; }
                    else if (prompt.Spec.Prompt.StartsWith("Speak with", StringComparison.Ordinal)
                        && !offeredGift && prompt.Spec.Choices.Contains(8))
                    { reply = 8; offeredGift = true; }
                    var waiting = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                    WithRestoredNativeOwnerState(waiting, (restored, target) =>
                    {
                        Equal(client.Result(command), restored.Scenarios[0].Result(command));
                        SameNativeReplayWorld(runtime, target);
                        Equal(true, game.Player.Reply(prompt.Id, reply).Accepted);
                        Equal(true, restored.Game.Player.Reply(prompt.Id, reply).Accepted);
                        var accepted = RoundTripNativeOwner(restored.Game.CaptureNativeScenarioOwner());
                        WithRestoredNativeOwnerState(accepted, (again, final) =>
                        {
                            Equal(true, game.AdvanceOne()); Equal(true, again.Game.AdvanceOne());
                            Equal(client.Result(command), again.Scenarios[0].Result(command));
                            SameNativeReplayWorld(runtime, final);
                            Equal(next + 1, final.Process.Tokens.NextUnit);
                        });
                    });
                }
                Equal(true, decisions > 1);
                Equal(intelligence, visitedIntelligence);
                Equal(true, offeredGift);
                Equal(CommandStatus.Completed, client.Result(command)!.Status);
                Equal(next + 1, runtime.Process.Tokens.NextUnit);
                WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
            }, contact: true);
    }

    private static void ScenarioCreationCommandHotseat()
    {
        using var fixture = new HotseatScenarioFixture(protect: false);
        var selection = NativeHotseatSelection(fixture, [], configure: pack =>
        {
            var task = ScenarioTaskInput(pack); task["operations"] = new JsonArray(SessionRuntime.ScenarioCreateUnit);
            DeclareScenarioTask(pack, task);
        }) with
        { EnableScripts = true };
        var game = StartNativeHotseat(fixture, selection).Game!;
        PumpHotseatOwner(game, () => game.CanSave);
        var player = game.Player!;
        var point = player.OwnUnits().Records[0].Position;
        fixture.Runtime.World.Globals.Turn = 0; // S02 creation still runs; V04 has no audience on turn zero.
        var client = game.BindDeclaredScenarioScript("task.main");
        var command = client.Submit(ScenarioCreationRequest(player.Identity.Observer, point)).Correlation.Command;
        WithRestoredHotseatScenario(game.CaptureNativeScenarioOwner(), (restored, runtime) =>
        {
            Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
            var resumed = restored.RestoreDeclaredScenarioScript("task.main");
            Equal(true, restored.AdvanceOne());
            var result = resumed.Result(command)!; Equal(CommandStatus.Completed, result.Status);
            var target = ((CommandValue.Unit)CommandDescriptor.Value(result.Result, "unit")).Value;
            Equal(point, runtime.World.Entities.Units.At(target.Slot).Position);
            Equal(player.Identity.Observer, runtime.World.Entities.Units.At(target.Slot).Owner);
            Equal(true, restored.CanSave);
        });
    }
}
