using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V02 §1 persistent holds / N04 handoff / native owner continuation contract.
    private static CommandId OpenHotseatRates(HotseatGame game)
    {
        var command = game.Player!.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
        Equal(true, game.AdvanceOne());
        Equal(CommandStatus.AwaitingInteraction, game.Player.Result(command)!.Status);
        return command;
    }
    private static void HotseatRateReply(HotseatGame game, CommandId command, int choice)
    {
        Equal(true, game.Player!.Reply(game.Player.Result(command)!.Interaction!.Id, choice).Accepted);
        Equal(true, game.AdvanceOne());
    }
    private static void SetHotseatHold(HotseatGame game, int choice)
    {
        var command = OpenHotseatRates(game);
        HotseatRateReply(game, command, 5); HotseatRateReply(game, command, choice);
        Equal(true, game.Player!.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
        Equal(CommandStatus.Cancelled, game.Player.Result(command)!.Status);
    }
    private static void CheckHotseatHold(HotseatGame game, string expected)
    {
        var command = OpenHotseatRates(game);
        Equal(true, game.Player!.Result(command)!.Interaction!.Spec.Prompt.Contains("Hold: " + expected, StringComparison.Ordinal));
        // Exercise balancing under the retained hold, not just its displayed name.
        HotseatRateReply(game, command, 2); HotseatRateReply(game, command, 2); HotseatRateReply(game, command, 1);
        Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
    }
    private static void NativeHotseatRateHolds()
    {
        foreach (bool native in new[] { false, true })
            foreach (bool automation in new[] { false, true })
            {
                using var generated = native ? null : new HotseatOwnerFixture();
                using var scenario = native ? new HotseatScenarioFixture(protect: false) : null;
                var game = native ? StartNativeHotseat(scenario!, NativeHotseatSelection(scenario!, [])).Game! : generated!.Start()!;
                var runtime = native ? scenario!.Runtime : generated!.Runtime;
                PumpHotseatOwner(game, () => game.CanSave);
                SetHotseatHold(game, 2);
                var task = automation ? game.Bind(ControllerKind.Automation) : null;
                var players = new OwnedList<ClientIdentity>(task is null ? [] : [task.Identity]);
                var saved = RoundTripHotseatOwner(game.CaptureNativeOwner(players));
                Equal(true, NativeHotseatOwnerStateCodec.Encode(saved).AsSpan().StartsWith("OC2HOT07"u8));
                using var target = new HotseatNativeRestoreFixture();
                var restored = target.Restore(saved, players, playWave: _ => { }, playMusic: _ => { });
                Equal(null, restored.Player); Equal(false, restored.AdvanceOne());
                Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                if (task is not null) Equal(task.Identity, restored.RestorePlayerBinding(task.Identity).Identity);
                SameHotseatOwners(runtime, target.Runtime);
                for (int handoff = 0; handoff < 3; ++handoff)
                {
                    foreach (var owner in new[] { game, restored }) CheckHotseatHold(owner, "Science");
                    SameHotseatOwners(runtime, target.Runtime);
                    if (handoff == 2) break;
                    foreach (var owner in new[] { game, restored })
                    {
                        int departing = owner.Player!.Identity.Observer.Value;
                        _ = owner.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
                        PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value != departing);
                    }
                    SameHotseatOwners(runtime, target.Runtime);
                }
                // Clearing the shared hold selects the prior profile again.
                SetHotseatHold(restored, 0);
                Equal(false, NativeHotseatOwnerStateCodec.Encode(restored.CaptureNativeOwner()).AsSpan().StartsWith("OC2HOT07"u8));
            }
    }
    private static void NativeHotseatRateHoldAuthority()
    {
        WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
        {
            var task = game.BindDeclaredScenarioScript("task.main");
            SetHotseatHold(game, 3);
            var saved = RoundTripHotseatOwner(game.CaptureNativeScenarioOwner());
            WithRestoredHotseatScenario(saved, (restored, target) =>
            {
                Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                Equal(task.Identity, restored.RestoreDeclaredScenarioScript("task.main").Identity);
                CheckHotseatHold(game, "Luxury"); CheckHotseatHold(restored, "Luxury");
                SameHotseatOwners(runtime, target);
                RoundTripHotseatOwner(restored.CaptureNativeScenarioOwner());
            });
        });
    }
    private static void NativeHotseatRateHoldRound()
    {
        foreach (bool accepted in new[] { false, true })
        {
            using var f = new HotseatLoadFixture();
            f.Scenario(); _ = f.Load(); var game = f.Game!;
            PumpHotseatOwner(game, () => game.CanSave); SetHotseatHold(game, 1);
            _ = game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(game, () => game.CompletedRounds == 1 && !game.Busy);
            ArmHotseatRoundEvent(f.Runtime, EventTrigger.Turn);
            PumpHotseatOwner(game, () => game.Decision?.Interaction?.Spec.Prompt == "Hotseat retained event");
            if (accepted) Equal(true, game.Player!.Reply(game.Decision!.Interaction!.Id, 0).Accepted);
            var saved = RoundTripHotseatOwner(game.CaptureNativeOwner());
            Equal(true, NativeHotseatOwnerStateCodec.Encode(saved).AsSpan().StartsWith("OC2HOT07"u8));
            using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(saved);
            Equal(null, restored.Player); Equal(false, restored.AdvanceOne());
            Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
            foreach (var owner in new[] { game, restored })
            { PumpHotseatOwner(owner, () => owner.CanSave); CheckHotseatHold(owner, "Tax"); }
            SameHotseatOwners(f.Runtime, target.Runtime);
        }
    }
    private static void NativeHotseatRateHoldValidation()
    {
        using var f = new HotseatOwnerFixture(); var game = f.Start()!;
        PumpHotseatOwner(game, () => game.CanSave); SetHotseatHold(game, 2);
        byte[] bytes = NativeHotseatOwnerStateCodec.Encode(game.CaptureNativeOwner());
        int tail = bytes.Length - 44; // Last metadata fields: three full-width signed holds.
        foreach (byte version in "123456"u8) Reject(b => b[7] = version);
        Reject(b => b[8] = 2); Reject(b => b[9] = 1); Reject(b => b[10] = 2);
        Reject(b => b[10] = 1); Reject(b => b.AsSpan(tail, 12).Clear());
        byte[] imported = (byte[])bytes.Clone();
        BinaryPrimitives.WriteInt32LittleEndian(imported.AsSpan(tail), int.MinValue);
        BinaryPrimitives.WriteInt32LittleEndian(imported.AsSpan(tail + 4), 17);
        BinaryPrimitives.WriteInt32LittleEndian(imported.AsSpan(tail + 8), int.MaxValue);
        Rehash(imported);
        var decoded = NativeHotseatOwnerStateCodec.Decode(imported);
        Sequence(imported, NativeHotseatOwnerStateCodec.Encode(decoded));
        using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(decoded);
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
        Sequence(imported, NativeHotseatOwnerStateCodec.Encode(restored.CaptureNativeOwner()));
        CheckHotseatHold(restored, "Tax");
        var truncated = bytes[..^33].Concat(new byte[32]).ToArray(); Rehash(truncated);
        Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(truncated));
        var trailing = bytes[..^32].Concat(new byte[33]).ToArray(); Rehash(trailing);
        Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(trailing));
        void Reject(Action<byte[]> change)
        {
            byte[] invalid = (byte[])bytes.Clone(); change(invalid); Rehash(invalid);
            Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(invalid));
        }
        static void Rehash(byte[] value) => SHA256.HashData(value.AsSpan(0, value.Length - 32)).CopyTo(value, value.Length - 32);
    }
}
