using System.Text;
using OpenCiv2.Base;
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
    // P07 §10, S02 Negotiation and N04: the accepted local report command
    // survives a cold owner restore behind the original seat's authentication.
    public static void WithHotseatForeignOwner(int profile, bool accepted, Action<NativeHotseatOwnerState> run)
        => WithHotseatRateOwner(profile, (game, runtime) =>
        {
            var (actor, other) = PrepareHotseatForeign(game, runtime);
            var command = game.Player!.Submit(new(LocalGameplaySession.Foreign, new([]))).Correlation.Command;
            Equal(true, game.AdvanceOne()); HotseatRateReply(game, command, 8 + other);
            if (accepted) Equal(true, game.Player.Reply(game.Decision!.Interaction!.Id, 6).Accepted);
            runtime.World.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == actor ? "Secret" : ""));
            run(CaptureHotseatRates(game, new([])));
        });
    private static (int Actor, int Other) PrepareHotseatForeign(HotseatGame game, SessionRuntime runtime)
    {
        var world = runtime.World; int actor = game.Player!.Identity.Observer.Value;
        int other = CaptureHotseatRates(game, new([])).Participants.First(p => p.Civilization.Value != actor).Civilization.Value;
        world.Globals.WonderCity[WonderIds.UnitedNations] = BuildingQueries.Destroyed;
        world.Multiplayer.Saved.ShowHumanStarts = 1; world.Multiplayer.Saved.AutoplayActive = false;
        world.Civilizations[actor].Treaties[other] = world.Civilizations[other].Treaties[actor] = new() { Embassy = true, Peace = true, Alliance = true };
        world.Civilizations[other].Advances = default(AdvanceSet).With(1);
        return (actor, other);
    }
    private static void RestoreHotseatForeign(HotseatGame game, OwnedList<ClientIdentity> players,
        Action<HotseatGame, SessionRuntime> run, string? password = null)
    {
        Equal(true, game.ScenarioScriptsEnabled ? game.CanCaptureNativeScenarioOwnerWithPlayers(players) : game.CanCaptureNativeOwnerWithPlayers(players));
        var saved = CaptureHotseatRates(game, players);
        byte[] bytes = NativeHotseatOwnerStateCodec.Encode(saved);
        Equal("OC2HOT10", Encoding.ASCII.GetString(bytes, 0, 8));
        saved = NativeHotseatOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeHotseatOwnerStateCodec.Encode(saved));
        Equal(true, saved.PendingPlayerCommand is not null);
        using var target = new HotseatNativeRestoreFixture();
        var restored = target.Restore(saved, players, playWave: _ => { }, playMusic: _ => { }, scenarios: saved.ScenarioAuthorizations);
        Equal(null, restored.Player); Equal(null, restored.Decision); Equal(false, restored.AdvanceOne());
        Equal(false, restored.CanCaptureNativeOwner || restored.CanCaptureNativeScenarioOwner);
        if (password is not null)
        {
            var before = NativeWorldCodec.Encode(target.Runtime.World, target.Runtime.Process);
            Equal(false, restored.AnswerAccess(restored.PendingAccess!, true, "wrong"));
            BytesEqual(before, NativeWorldCodec.Encode(target.Runtime.World, target.Runtime.Process));
        }
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true, password));
        foreach (var player in players) restored.RestorePlayerBinding(player);
        if (game.ScenarioScriptsEnabled) restored.RestoreDeclaredScenarioScript("task.main");
        Equal(game.Player!.Identity, restored.Player!.Identity);
        Equal(game.Decision, restored.Decision);
        if (!game.ScenarioScriptsEnabled) BytesEqual(bytes, NativeHotseatOwnerStateCodec.Encode(CaptureHotseatRates(restored, players)));
        Equal(game.Player.Updates(), restored.Player.Updates());
        run(restored, target.Runtime);
    }
    private static void HotseatForeignNavigation()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (bool automation in new[] { false, true })
                foreach (bool accepted in new[] { false, true })
                    WithHotseatRateOwner(profile, (game, runtime) =>
                    {
                        var (actor, other) = PrepareHotseatForeign(game, runtime);
                        var task = automation ? game.Bind(ControllerKind.Automation) : null;
                        var client = task ?? game.Player!;
                        OwnedList<ClientIdentity> players = new(task is null ? [] : [task.Identity]);
                        var command = client.Submit(new(LocalGameplaySession.Foreign, new([]))).Correlation.Command;
                        Equal(true, game.AdvanceOne());
                        foreach (int choice in new[] { other, 3, 101, 0, 0, 0, 8 + other, -2, 8 + other, 6, -1 })
                        {
                            var saved = CaptureHotseatRates(game, players);
                            Equal(command, saved.PendingPlayerCommand); Equal(automation, saved.HasPendingAutomationCommand);
                            if (task is not null) saved.ValidatePlayerTask(task.Identity, task.SubmissionCursor, 0, new([command]), command, false);
                            if (accepted) Equal(true, client.Reply(game.Decision!.Interaction!.Id, choice).Accepted);
                            RestoreHotseatForeign(game, players, (restored, target) =>
                            {
                                SameNativeReplayWorld(runtime, target);
                                if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                                else { HotseatRateReply(game, command, choice); HotseatRateReply(restored, command, choice); }
                                Equal(game.Player!.Result(command), restored.Player!.Result(command)); SameNativeReplayWorld(runtime, target);
                            });
                        }
                        Equal((byte)82, runtime.World.Civilizations[actor].Attitude[other]);
                        Equal(CommandStatus.Completed, game.Player!.Result(command)!.Status);
                    });
    }
    private static void HotseatForeignQueuedCancellation()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (bool automation in new[] { false, true })
                foreach (bool started in new[] { false, true })
                    foreach (bool cancelled in new[] { false, true })
                        WithHotseatRateOwner(profile, (game, runtime) =>
                        {
                            PrepareHotseatForeign(game, runtime);
                            var task = automation ? game.Bind(ControllerKind.Automation) : null;
                            OwnedList<ClientIdentity> players = new(task is null ? [] : [task.Identity]);
                            var command = (task ?? game.Player!).Submit(new(LocalGameplaySession.Foreign, new([]))).Correlation.Command;
                            if (started) Equal(true, game.AdvanceOne());
                            if (cancelled) Equal(true, game.Player!.Cancel(command).Accepted);
                            RestoreHotseatForeign(game, players, (restored, target) =>
                            {
                                SameNativeReplayWorld(runtime, target);
                                if (!started || cancelled) { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                                if (!cancelled) { HotseatRateReply(game, command, -1); HotseatRateReply(restored, command, -1); }
                                Equal(cancelled && !started ? CommandStatus.Cancelled : CommandStatus.Completed, restored.Player!.Result(command)!.Status);
                                Equal(game.Player!.Result(command), restored.Player.Result(command)); SameNativeReplayWorld(runtime, target);
                                foreach (var owner in new[] { game, restored })
                                {
                                    int old = owner.Player!.Identity.Observer.Value;
                                    owner.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
                                    PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value != old);
                                }
                                SameNativeReplayWorld(runtime, target);
                            });
                        });
    }
    private static void HotseatForeignVeto()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (bool automation in new[] { false, true })
                foreach (bool accepted in new[] { false, true })
                    WithHotseatRateOwner(profile, (game, runtime) =>
                    {
                        var (actor, other) = PrepareHotseatForeign(game, runtime); var world = runtime.World;
                        var entry = world.Events.Collection.Count == 0 ? world.Events.Collection.Append() : world.Events.Collection.At(0);
                        world.Events.Loaded = true;
                        entry.Values = new()
                        {
                            Trigger = EventTrigger.Negotiation,
                            WhoCiv = actor,
                            WhomCiv = other,
                            TalkerType = 4,
                            ListenerType = 4,
                            DenyNegotiation = true,
                            Actions = new() { Text = true, ChangeMoney = true, JustOnce = true },
                            MoneyReceiverCiv = actor,
                            MoneyAmount = 11
                        };
                        entry.SetString(4, new("Hotseat retained permission"));
                        var task = automation ? game.Bind(ControllerKind.Automation) : null;
                        OwnedList<ClientIdentity> players = new(task is null ? [] : [task.Identity]);
                        var command = (task ?? game.Player!).Submit(new(LocalGameplaySession.Foreign, new([]))).Correlation.Command;
                        Equal(true, game.AdvanceOne()); HotseatRateReply(game, command, 16 + other);
                        var prompt = game.Decision!.Interaction!;
                        Equal(true, prompt.Spec.Prompt == "Hotseat retained permission");
                        Equal(actor, game.Player!.Identity.Observer.Value);
                        if (accepted) Equal(true, game.Player.Reply(prompt.Id, 0).Accepted);
                        world.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == actor ? "Secret" : ""));
                        int gold = world.Civilizations[actor].Gold; uint token = runtime.Process.Tokens.NextUnit;
                        RestoreHotseatForeign(game, players, (restored, target) =>
                        {
                            SameNativeReplayWorld(runtime, target);
                            foreach (var owner in new[] { game, restored })
                            {
                                if (!accepted) Equal(true, owner.Player!.Reply(prompt.Id, 0).Accepted);
                                PumpHotseatOwner(owner, () => owner.Decision?.Interaction?.Spec.Prompt == "Scenario rules prohibit this negotiation.");
                                Equal(actor, owner.Player!.Identity.Observer.Value);
                                HotseatRateReply(owner, command, 0);
                                Equal(CommandStatus.Completed, owner.Player!.Result(command)!.Status);
                            }
                            Equal(gold, world.Civilizations[actor].Gold); Equal(token, runtime.Process.Tokens.NextUnit);
                            Equal(true, entry.Values.Actions.Consumed); SameNativeReplayWorld(runtime, target);
                        }, "Secret");
                    });
    }

    private static void HotseatForeignAudience()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (bool accepted in new[] { false, true })
                WithHotseatRateOwner(profile, (game, runtime) =>
                {
                    var (actor, other) = PrepareHotseatForeign(game, runtime); var world = runtime.World;
                    world.Civilizations[other].Attitude[actor] = 0; world.Civilizations[other].DiploRequestCount = 0;
                    world.Civilizations[actor].Gold = 200; world.Civilizations[other].Gold = 300;
                    var command = game.Player!.Submit(new(LocalGameplaySession.Foreign, new([]))).Correlation.Command;
                    Equal(true, game.AdvanceOne()); HotseatRateReply(game, command, 16 + other);
                    for (int i = 0; i < 100 && !game.Decision!.Interaction!.Spec.Prompt.StartsWith("Speak with"); ++i)
                    { Step(game.Decision.Interaction.Spec.Choices.Contains(0) ? 0 : game.Decision.Interaction.Spec.Choices[0]); }
                    Equal(true, game.Decision!.Interaction!.Spec.Prompt.StartsWith("Speak with"));
                    Step(8); Step(2);
                    int amount = game.Decision!.Interaction!.Spec.Choices.First(c => c > 0);
                    int gold = world.Civilizations[actor].Gold;
                    Step(amount); Equal(gold - amount, world.Civilizations[actor].Gold);
                    Step(0); Equal(gold - amount, world.Civilizations[actor].Gold);
                    Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                    Equal(false, world.Diplomacy.AiMeetingActive);
                    void Step(int choice)
                    {
                        if (accepted) Equal(true, game.Player.Reply(game.Decision!.Interaction!.Id, choice).Accepted);
                        RestoreHotseatForeign(game, new([]), (restored, target) =>
                        {
                            SameNativeReplayWorld(runtime, target);
                            if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                            else { HotseatRateReply(game, command, choice); HotseatRateReply(restored, command, choice); }
                            Equal(game.Player.Result(command), restored.Player!.Result(command)); SameNativeReplayWorld(runtime, target);
                        });
                    }
                });
    }

    private static void HotseatForeignValidation()
    {
        foreach (int profile in new[] { 0, 1 })
            WithHotseatForeignOwner(profile, false, saved =>
            {
                byte[] image = NativeHotseatOwnerStateCodec.Encode(saved);
                int offset = image.AsSpan().LastIndexOf("OC2FOR01"u8); Equal(true, offset > 4);
                int length = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(offset - 4));
                var component = NativeScenarioOwnerStateCodec.DecodeForeignMinister(image.AsSpan(offset, length));
                Reject(component with { Foreign = component.Foreign! with { Actor = 0 } });
                var prompt = component.Prompt! with { Recipient = new ParticipantId(999) };
                Reject(component with { Prompt = prompt, Chooser = component.Chooser! with { Recipient = prompt.Recipient } });
                prompt = component.Prompt! with { Prompt = new string('X', component.Prompt.Prompt.Length) };
                Reject(component with { Prompt = prompt });
                var oldVersion = image[..^32]; Encoding.ASCII.GetBytes("OC2HOT07").CopyTo(oldVersion, 0);
                DecodeRejected(NativeRecordSeal(oldVersion));
                DecodeRejected(NativeRecordSeal(image[..^33]));
                DecodeRejected(NativeRecordSeal(image[..^32].Concat(new byte[1]).ToArray()));
                void Reject(ForeignMinisterOperationState state)
                {
                    var bytes = NativeScenarioOwnerStateCodec.EncodeForeignMinister(state);
                    Equal(length, bytes.Length);
                    var changed = image[..^32]; bytes.CopyTo(changed, offset);
                    DecodeRejected(NativeRecordSeal(changed));
                }
                void DecodeRejected(byte[] bytes) => Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(bytes));
            });
    }
}
