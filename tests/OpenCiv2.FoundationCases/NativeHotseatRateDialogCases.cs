using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static void WithHotseatRateDialog(int boundary, bool accepted, Action<NativeHotseatOwnerState> run)
    {
        WithHotseatRateOwner(0, (game, _) =>
        {
            var command = OpenHotseatRates(game);
            foreach (int choice in HotseatRateNavigation.Take(boundary)) HotseatRateReply(game, command, choice);
            if (accepted) Equal(true, game.Player!.Reply(game.Player.Result(command)!.Interaction!.Id, HotseatRateNavigation[boundary]).Accepted);
            run(CaptureHotseatRates(game, new([])));
        });
    }
    private static readonly int[] HotseatRateNavigation = [5, 2, 2, 2, 3, 4, 4, 0, 1];
    private static void WithHotseatRateOwner(int profile, Action<HotseatGame, SessionRuntime> run)
    {
        if (profile == 2)
        { WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) => { game.BindDeclaredScenarioScript("task.main"); run(game, runtime); }); return; }
        using var generated = profile == 0 ? new HotseatOwnerFixture() : null;
        using var scenario = profile == 1 ? new HotseatScenarioFixture(protect: false) : null;
        var owner = profile == 0 ? generated!.Start()! : StartNativeHotseat(scenario!, NativeHotseatSelection(scenario!, [])).Game!;
        PumpHotseatOwner(owner, () => owner.CanSave);
        run(owner, profile == 0 ? generated!.Runtime : scenario!.Runtime);
    }
    private static NativeHotseatOwnerState CaptureHotseatRates(HotseatGame game, OwnedList<ClientIdentity> players) =>
        game.ScenarioScriptsEnabled ? game.CaptureNativeScenarioOwner(players) : game.CaptureNativeOwner(players);
    private static void RestoreHotseatRates(HotseatGame game, OwnedList<ClientIdentity> players,
        Action<HotseatGame, SessionRuntime> run)
    {
        var saved = CaptureHotseatRates(game, players);
        byte[] bytes = NativeHotseatOwnerStateCodec.Encode(saved);
        Equal("OC2HOT08", Encoding.ASCII.GetString(bytes, 0, 8));
        saved = NativeHotseatOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeHotseatOwnerStateCodec.Encode(saved));
        using var target = new HotseatNativeRestoreFixture();
        var restored = target.Restore(saved, players, playWave: _ => { }, playMusic: _ => { }, scenarios: saved.ScenarioAuthorizations);
        Equal(null, restored.Player); Equal(null, restored.Decision); Equal(false, restored.AdvanceOne());
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
        foreach (var player in players) restored.RestorePlayerBinding(player);
        if (game.ScenarioScriptsEnabled) restored.RestoreDeclaredScenarioScript("task.main");
        var recaptured = CaptureHotseatRates(restored, players);
        // Scenario clocks intentionally rebase to the replacement platform clock.
        if (!game.ScenarioScriptsEnabled) BytesEqual(bytes, NativeHotseatOwnerStateCodec.Encode(recaptured));
        Equal(saved.PlayerAuthorizations, recaptured.PlayerAuthorizations);
        Equal(saved.ScenarioAuthorizations, recaptured.ScenarioAuthorizations);
        Equal(saved.PendingPlayerCommand, recaptured.PendingPlayerCommand);
        run(restored, target.Runtime);
    }
    // V02 §1 and §§6–7 / N04: retained drafts and input are separate from live rates.
    private static void NativeHotseatRateDialogChoices()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (bool automation in new[] { false, true })
                foreach (bool accepted in new[] { false, true })
                    for (int boundary = 0; boundary < HotseatRateNavigation.Length; ++boundary)
                        WithHotseatRateOwner(profile, (game, runtime) =>
                        {
                            var task = automation ? game.Bind(ControllerKind.Automation) : null;
                            var actor = task ?? game.Player!;
                            var players = new OwnedList<ClientIdentity>(task is null ? [] : [task.Identity]);
                            var command = actor.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                            Equal(true, game.AdvanceOne());
                            foreach (int choice in HotseatRateNavigation.Take(boundary)) HotseatRateReply(game, command, choice);
                            var prompt = game.Player!.Result(command)!.Interaction!;
                            if (accepted) Equal(true, actor.Reply(prompt.Id, HotseatRateNavigation[boundary]).Accepted);
                            var saved = CaptureHotseatRates(game, players);
                            Equal(command, saved.PendingPlayerCommand); Equal(automation, saved.HasPendingAutomationCommand);
                            if (task is not null)
                            { saved.ValidatePlayerTask(task.Identity, task.SubmissionCursor, 0, new([command]), command, false); }
                            RestoreHotseatRates(game, players, (restored, target) =>
                            {
                                SameNativeReplayWorld(runtime, target); Equal(game.Decision, restored.Decision);
                                Equal(game.Player.Updates(), restored.Player!.Updates());
                                if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                                foreach (int choice in HotseatRateNavigation.Skip(boundary + (accepted ? 1 : 0)))
                                { HotseatRateReply(game, command, choice); HotseatRateReply(restored, command, choice); }
                                Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                                Equal(game.Player.Result(command), restored.Player.Result(command));
                                SameHotseatOwners(runtime, target);
                                Equal(null, CaptureHotseatRates(restored, players).PendingPlayerCommand);
                                // The recovered player-input tail still admits the normal N04 handoff.
                                foreach (var owner in new[] { game, restored })
                                {
                                    int old = owner.Player!.Identity.Observer.Value;
                                    owner.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
                                    PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value != old);
                                }
                                SameHotseatOwners(runtime, target);
                            });
                        });
    }
    private static void NativeHotseatRateDialogCancellation()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (bool automation in new[] { false, true })
                foreach (int boundary in new[] { -1, 0, 2, 4, 6, 8 })
                    foreach (bool cancelBeforeSave in new[] { false, true })
                        WithHotseatRateOwner(profile, (game, runtime) =>
                        {
                            var task = automation ? game.Bind(ControllerKind.Automation) : null;
                            var actor = task ?? game.Player!;
                            var players = new OwnedList<ClientIdentity>(task is null ? [] : [task.Identity]);
                            var command = actor.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                            if (boundary >= 0)
                            {
                                Equal(true, game.AdvanceOne());
                                foreach (int choice in HotseatRateNavigation.Take(boundary)) HotseatRateReply(game, command, choice);
                            }
                            if (cancelBeforeSave) Equal(true, game.Player!.Cancel(command).Accepted);
                            RestoreHotseatRates(game, players, (restored, target) =>
                            {
                                if (!cancelBeforeSave)
                                { Equal(true, game.Player!.Cancel(command).Accepted); Equal(true, restored.Player!.Cancel(command).Accepted); }
                                Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                                Equal(CommandStatus.Cancelled, restored.Player!.Result(command)!.Status);
                                Equal(game.Player!.Result(command), restored.Player.Result(command));
                                SameHotseatOwners(runtime, target);
                                RoundTripHotseatOwner(CaptureHotseatRates(restored, players));
                            });
                        });
    }
    private static void NativeHotseatRateDialogQueued()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (bool automation in new[] { false, true })
                WithHotseatRateOwner(profile, (game, runtime) =>
                {
                    var task = automation ? game.Bind(ControllerKind.Automation) : null;
                    var players = new OwnedList<ClientIdentity>(task is null ? [] : [task.Identity]);
                    var command = (task ?? game.Player!).Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                    RestoreHotseatRates(game, players, (restored, target) =>
                    {
                        Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                        Equal(game.Decision, restored.Decision); SameNativeReplayWorld(runtime, target);
                        foreach (int choice in HotseatRateNavigation)
                        { HotseatRateReply(game, command, choice); HotseatRateReply(restored, command, choice); }
                        Equal(game.Player!.Result(command), restored.Player!.Result(command));
                        SameHotseatOwners(runtime, target);
                    });
                });
        WithHotseatRateOwner(0, (game, runtime) =>
        {
            var command = OpenHotseatRates(game);
            ref var civ = ref runtime.World.Civilizations[game.Player!.Identity.Observer.Value];
            civ.TaxRate = (byte)((civ.TaxRate + 1) % 7);
            RestoreHotseatRates(game, new([]), (restored, target) =>
            {
                HotseatRateReply(game, command, 1); HotseatRateReply(restored, command, 1);
                Equal("rates_changed", restored.Player!.Result(command)!.Code);
                Equal(game.Player!.Result(command), restored.Player.Result(command));
                SameHotseatOwners(runtime, target);
            });
        });
    }
    private static void NativeHotseatRateDialogValidation()
    {
        WithHotseatRateOwner(0, (game, _) =>
        {
            var command = OpenHotseatRates(game);
            HotseatRateReply(game, command, 5); HotseatRateReply(game, command, 2);
            byte[] bytes = NativeHotseatOwnerStateCodec.Encode(CaptureHotseatRates(game, new([])));
            foreach (byte version in "1234567"u8) Reject(b => b[7] = version);
            Reject(b => b[10] = 1); // Competing host-round profile.
            int prompt = bytes.AsSpan().LastIndexOf(Encoding.Unicode.GetBytes("Hold: Science"));
            Equal(true, prompt > 0); Reject(b => b[prompt] = (byte)'X');
            var truncated = bytes[..^33].Concat(new byte[32]).ToArray(); Rehash(truncated);
            Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(truncated));
            var trailing = bytes[..^32].Concat(new byte[33]).ToArray(); Rehash(trailing);
            Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(trailing));
            Equal(true, game.Player!.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
            // Foreign saved state never consumes the original pending command.
            Equal(CommandStatus.Cancelled, game.Player.Result(command)!.Status);
            void Reject(Action<byte[]> change)
            {
                var invalid = (byte[])bytes.Clone(); change(invalid); Rehash(invalid);
                Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(invalid));
            }
        });
        static void Rehash(byte[] value) => SHA256.HashData(value.AsSpan(0, value.Length - 32)).CopyTo(value, value.Length - 32);
    }
}
