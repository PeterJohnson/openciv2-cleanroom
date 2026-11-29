using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>Authored pending host event for the isolated desktop file checks.</summary>
    public static void WithHotseatRoundEvent(bool accepted, Action<NativeHotseatOwnerState> run)
    {
        using var f = new HotseatLoadFixture(); ReachHotseatRoundEntry(f, true);
        ArmHotseatRoundEvent(f.Runtime, EventTrigger.Turn);
        var game = f.Game!;
        PumpHotseatOwner(game, () => game.Decision?.Interaction is not null);
        if (accepted) Equal(true, game.Player!.Reply(game.Decision!.Interaction!.Id, 0).Accepted);
        run(game.CaptureNativeOwner());
    }

    private static void ArmHotseatRoundEvent(SessionRuntime runtime, EventTrigger trigger)
    {
        var world = runtime.World;
        var entry = world.Events.Collection.At(0);
        entry.Values.Trigger = trigger; entry.Values.Turn = trigger == EventTrigger.Turn ? -1 : 0;
        entry.Values.Denominator = 1; entry.Values.Technology = -1; entry.Values.WhomCiv = world.Multiplayer.LocalHuman;
        entry.Values.Actions.Consumed = false; entry.Values.Actions.JustOnce = true;
        entry.Values.Actions.ChangeMoney = entry.Values.Actions.Text = true;
        entry.Values.MoneyReceiverCiv = world.Multiplayer.LocalHuman; entry.Values.MoneyAmount = 7;
        entry.Strings[Event.TextBegin].Value = "Hotseat retained event";
        world.Events.Loaded = true; world.Multiplayer.ResumeCiv = 1; world.Multiplayer.ResumeEvent = 1;
    }

    private static void ReachHotseatRoundEntry(HotseatLoadFixture f, bool initial, bool retainSeat = false)
    {
        f.Scenario(); _ = f.Load(); var game = f.Game!;
        PumpHotseatOwner(game, () => game.Ready);
        if (initial) return;
        PumpHotseatOwner(game, () => game.CanSave);
        if (retainSeat) f.Runtime.World.Globals.CivsAlive = f.Runtime.World.Globals.HumanPlayers;
        _ = game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CompletedRounds == 1 && !game.Busy);
    }

    // N04/S02: every pass, before the first seat and after a completed round; the
    // host command has no player actor, even when a recipient has accepted its reply.
    private static void NativeHotseatRoundEvents()
    {
        foreach (bool initial in new[] { true, false })
            foreach (var trigger in EntryTriggers)
                foreach (bool accepted in new[] { false, true })
                {
                    using var f = new HotseatLoadFixture(); ReachHotseatRoundEntry(f, initial);
                    var game = f.Game!; var runtime = f.Runtime; var world = runtime.World;
                    ArmHotseatRoundEvent(runtime, trigger);
                    int human = world.Multiplayer.LocalHuman, gold = world.Civilizations[human].Gold;
                    PumpHotseatOwner(game, () => game.Decision?.Interaction?.Spec.Prompt == "Hotseat retained event");
                    var prompt = game.Decision!;
                    Equal(gold + 7, world.Civilizations[human].Gold); Equal(false, world.Events.Collection.At(0).Values.Actions.Consumed);
                    Equal(false, game.CanSave); Equal(true, game.CanCaptureNativeOwner);
                    if (accepted) Equal(true, game.Player!.Reply(prompt.Interaction!.Id, 0).Accepted);
                    world.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == human ? "Secret" : ""));
                    var before = NativeWorldCodec.Encode(world, runtime.Process);
                    var saved = game.CaptureNativeOwner(); var bytes = NativeHotseatOwnerStateCodec.Encode(saved);
                    Equal(true, bytes.AsSpan().StartsWith("OC2HOT06"u8)); saved = RoundTripHotseatOwner(saved);
                    Sequence(before, NativeWorldCodec.Encode(world, runtime.Process));
                    if (initial && trigger == EventTrigger.Turn && !accepted)
                    {
                        foreach (byte version in "12345"u8)
                        {
                            var bad = (byte[])bytes.Clone(); bad[7] = version;
                            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
                            Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(bad));
                        }
                        var flags = (byte[])bytes.Clone(); flags[8] = 2;
                        SHA256.HashData(flags.AsSpan(0, flags.Length - 32)).CopyTo(flags, flags.Length - 32);
                        Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(flags));
                    }
                    using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(saved);
                    Equal(null, restored.Player); Equal(null, restored.Decision); Equal(false, restored.AdvanceOne());
                    Equal(false, restored.CanCaptureNativeOwner); Equal(0, target.Starts); Equal(0, target.Resumes); Equal(0, target.Conceals);
                    Equal(0, target.Input.Reads); Equal(0, target.Input.Parses);
                    SameNativeReplayWorld(runtime, target.Runtime);
                    Equal(false, restored.AnswerAccess(restored.PendingAccess!, true, "wrong"));
                    SameNativeReplayWorld(runtime, target.Runtime);
                    Equal(true, restored.AnswerAccess(restored.PendingAccess!, true, "Secret"));
                    Equal(game.Player!.Identity, restored.Player!.Identity); Equal(0, target.Resumes);
                    Equal(game.Player.Updates(), restored.Player.Updates());
                    Equal(accepted ? null : prompt, restored.Decision);
                    Sequence(NativeHotseatOwnerStateCodec.Encode(game.CaptureNativeOwner()), NativeHotseatOwnerStateCodec.Encode(restored.CaptureNativeOwner()));
                    foreach (var pair in new[] { (game, runtime), (restored, target.Runtime) })
                    {
                        pair.Item2.World.Multiplayer.Saved.Passwords = new(Enumerable.Repeat("", 8));
                        PumpHotseatOwner(pair.Item1, () => pair.Item1.CanSave);
                        Equal(gold + 7, pair.Item2.World.Civilizations[human].Gold);
                        Equal(true, pair.Item2.World.Events.Collection.At(0).Values.Actions.Consumed);
                    }
                    SameHotseatOwners(runtime, target.Runtime);
                }
    }

    private static void NativeHotseatRoundCreation()
    {
        foreach (bool accepted in new[] { false, true })
        {
            using var f = new HotseatLoadFixture(); ReachHotseatRoundEntry(f, false, true);
            var game = f.Game!; var runtime = f.Runtime; var world = runtime.World;
            ArmHotseatRoundEvent(runtime, EventTrigger.Turn);
            int normal = world.Multiplayer.LocalHuman, human = normal;
            var point = Enumerable.Range(0, world.Entities.Units.End).Select(i => world.Entities.Units.Storage[i])
                .First(u => u.Token.Occupied && u.Owner.Value == human && world.Map.Geometry.InBounds(u.Position)
                    && !world.Map.TileAt(u.Position).Ocean).Position;
            for (int a = 0; a < 8; ++a)
                for (int b = 0; b < 8; ++b)
                { world.Civilizations[a].Treaties[b] = new() { Contact = true, Peace = true }; world.Civilizations[a].LastContactTurn[b] = world.Globals.Turn; }
            PrepareScenarioCreationContact(world, human, point, aiNeighbor: true);
            var entry = world.Events.Collection.At(0);
            entry.Values.Actions.CreateUnit = true; entry.Values.CreateOwnerCiv = human; entry.Values.CreateUnitType = 0;
            entry.Values.CreateLocationCount = 1; entry.Values.CreateLocations[0] = point; entry.Values.CreateVeteran = true;
            int gold = world.Civilizations[normal].Gold; uint token = runtime.Process.Tokens.NextUnit;
            PumpHotseatOwner(game, () => game.Decision?.Interaction is not null);
            var prompt = game.Decision!;
            Equal(human, game.Player!.Identity.Observer.Value); Equal(token + 1, runtime.Process.Tokens.NextUnit);
            Equal(gold, world.Civilizations[normal].Gold); Equal(true, game.CanCaptureNativeOwner);
            if (accepted) Equal(true, game.Player.Reply(prompt.Interaction!.Id, 1).Accepted);
            var saved = RoundTripHotseatOwner(game.CaptureNativeOwner());
            RejectVersions(NativeHotseatOwnerStateCodec.Encode(saved), "12345"u8.ToArray(), b => NativeHotseatOwnerStateCodec.Decode(b));
            using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(saved);
            Equal(false, restored.AdvanceOne()); SameNativeReplayWorld(runtime, target.Runtime);
            Equal(human, restored.PendingAccess!.Civilization.Value); Equal(true, restored.AnswerAccess(restored.PendingAccess, true));
            Equal(game.Decision, restored.Decision);
            if (!accepted)
            {
                Equal(true, game.Player.Reply(prompt.Interaction!.Id, 1).Accepted);
                Equal(true, restored.Player!.Reply(prompt.Interaction.Id, 1).Accepted);
            }
            foreach (var pair in new[] { (game, runtime), (restored, target.Runtime) })
            {
                PumpHotseatOwner(pair.Item1, () => pair.Item1.Decision?.Interaction?.Spec.Prompt == "Hotseat retained event");
                Equal(normal, pair.Item1.Player!.Identity.Observer.Value);
                Equal(gold + 7, pair.Item2.World.Civilizations[normal].Gold); Equal(token + 1, pair.Item2.Process.Tokens.NextUnit);
                Equal(false, pair.Item2.World.Events.Collection.At(0).Values.Actions.Consumed);
                RoundTripHotseatOwner(pair.Item1.CaptureNativeOwner());
            }
            SameNativeReplayWorld(runtime, target.Runtime);
            using var tail = new HotseatNativeRestoreFixture(); var third = tail.Restore(RoundTripHotseatOwner(restored.CaptureNativeOwner()));
            Equal(true, third.AnswerAccess(third.PendingAccess!, true));
            foreach (var owner in new[] { game, restored, third }) PumpHotseatOwner(owner, () => owner.CanSave);
            SameHotseatOwners(runtime, target.Runtime); SameHotseatOwners(runtime, tail.Runtime);
            Equal(true, world.Events.Collection.At(0).Values.Actions.Consumed);
        }
    }

    private static void NativeHotseatRoundAuthority()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (bool accepted in new[] { false, true })
                WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
                {
                    IScenarioClient? script = profile == 2 ? game.BindDeclaredScenarioScript("task.main") : null;
                    if (script is not null)
                    {
                        var command = script.Submit(ScenarioMoneyRequest(3, 2));
                        PumpHotseatOwner(game, () => script.Result(command.Correlation.Command)!.Status.Terminal());
                    }
                    runtime.World.Globals.CivsAlive = runtime.World.Globals.HumanPlayers;
                    int last = Enumerable.Range(0, 8).Last(c => runtime.World.Globals.HumanPlayers.Contains(c));
                    if (game.Player!.Identity.Observer.Value != last)
                    {
                        _ = game.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
                        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == last);
                    }
                    var player = game.Bind(ControllerKind.Automation);
                    var approved = new OwnedList<ClientIdentity>([player.Identity]);
                    long rounds = game.CompletedRounds;
                    _ = game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
                    PumpHotseatOwner(game, () => game.CompletedRounds == rounds + 1 && !game.Busy);
                    ArmHotseatRoundEvent(runtime, EventTrigger.Turn);
                    PumpHotseatOwner(game, () => game.Decision?.Interaction is not null);
                    var prompt = game.Decision!;
                    if (accepted) Equal(true, player.Reply(prompt.Interaction!.Id, 0).Accepted);
                    var saved = RoundTripHotseatOwner(profile == 0 ? game.CaptureNativeOwner(approved) : game.CaptureNativeScenarioOwner(approved));
                    using var target = new HotseatNativeRestoreFixture();
                    Throws<InvalidDataException>(() => target.Restore(saved, playWave: _ => { }, playMusic: _ => { }));
                    var restored = target.Restore(saved, approved, playWave: _ => { }, playMusic: _ => { },
                        scenarios: profile == 0 ? null : saved.ScenarioAuthorizations);
                    Equal(false, restored.AdvanceOne()); SameNativeReplayWorld(runtime, target.Runtime);
                    Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                    Equal(player.Identity, restored.RestorePlayerBinding(player.Identity).Identity);
                    if (script is not null) Equal(script.Identity, restored.RestoreDeclaredScenarioScript("task.main").Identity);
                    Equal(game.Decision, restored.Decision);
                    foreach (var owner in new[] { game, restored }) PumpHotseatOwner(owner, () => owner.CanSave);
                    SameHotseatOwners(runtime, target.Runtime);
                }, enabled: profile != 0);
    }

    private static void NativeHotseatRoundTechnology()
    {
        foreach (bool accepted in new[] { false, true })
        {
            using var f = new HotseatLoadFixture(); ReachHotseatRoundEntry(f, false, true);
            var game = f.Game!; var runtime = f.Runtime; var world = runtime.World;
            ArmHotseatRoundEvent(runtime, EventTrigger.Turn);
            int other = PrepareNativeGrant(runtime, game.Player!, library: false);
            var entry = world.Events.Collection.At(0);
            entry.Values.Actions.GiveTechnology = true; entry.Values.GiveTechCiv = other; entry.Values.GiveTech = AdvanceIds.Monarchy;
            int human = world.Multiplayer.LocalHuman, gold = world.Civilizations[human].Gold;
            PumpHotseatOwner(game, () => game.Decision?.Interaction is not null);
            var prompt = game.Decision!;
            Equal(true, prompt.Interaction!.Spec.Prompt.StartsWith("Receive an emissary", StringComparison.Ordinal));
            // S02 commits treasury before the technology action's private decision.
            Equal(gold + 7, world.Civilizations[human].Gold); Equal(true, world.Civilizations[other].Advances.Contains(AdvanceIds.Monarchy));
            if (accepted) Equal(true, game.Player!.Reply(prompt.Interaction.Id, 1).Accepted);
            using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(RoundTripHotseatOwner(game.CaptureNativeOwner()));
            Equal(false, restored.AdvanceOne()); SameNativeReplayWorld(runtime, target.Runtime);
            Equal(true, restored.AnswerAccess(restored.PendingAccess!, true)); Equal(game.Decision, restored.Decision);
            foreach (var owner in new[] { game, restored })
            {
                if (!accepted) Equal(true, owner.Player!.Reply(prompt.Interaction.Id, 1).Accepted);
                PumpHotseatOwner(owner, () => owner.Decision?.Interaction?.Spec.Prompt == "Hotseat retained event");
                RoundTripHotseatOwner(owner.CaptureNativeOwner());
            }
            Equal(gold + 7, world.Civilizations[human].Gold); Equal(false, entry.Values.Actions.Consumed);
            SameNativeReplayWorld(runtime, target.Runtime);
            foreach (var owner in new[] { game, restored }) PumpHotseatOwner(owner, () => owner.CanSave);
            Equal(true, entry.Values.Actions.Consumed); SameHotseatOwners(runtime, target.Runtime);
        }
    }
}
