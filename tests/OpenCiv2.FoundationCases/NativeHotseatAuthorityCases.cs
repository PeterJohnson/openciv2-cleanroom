using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Native package authority and N04: the displayed decision recipient is not a new
    // turn actor. An engine image restores both roles and the exact accepted input.
    public static void WithRestoredHotseatScenario(NativeHotseatOwnerState saved, Action<HotseatGame, SessionRuntime> run)
    {
        using var fixture = new HotseatNativeRestoreFixture();
        var restored = fixture.Restore(RoundTripHotseatOwner(saved), saved.PlayerAuthorizations,
            playWave: _ => { }, playMusic: _ => { }, scenarios: saved.ScenarioAuthorizations);
        run(restored, fixture.Runtime);
    }

    private static void NativeHotseatAuthorityResume()
    {
        WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
        {
            var empty = RoundTripHotseatOwner(game.CaptureNativeScenarioOwner());
            Equal(true, empty.ScenarioScriptsEnabled); Equal(0, empty.ActivatedScenarioScripts.Count);
            using (var denied = new HotseatNativeRestoreFixture())
            { Throws<InvalidDataException>(() => denied.Restore(empty, playWave: _ => { }, playMusic: _ => { })); }
            WithRestoredHotseatScenario(empty, (restored, _) =>
            {
                Throws<InvalidOperationException>(() => restored.BindDeclaredScenarioScript("task.main"));
                Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                Equal(game.BindDeclaredScenarioScript("task.main").Identity, restored.BindDeclaredScenarioScript("task.main").Identity);
            });
            var task = runtime.CaptureScenarioCommands().Authorizations[0];
            // The source lease is already activated by the comparison above.
            var saved = RoundTripHotseatOwner(game.CaptureNativeScenarioOwner());
            Equal(true, NativeHotseatOwnerStateCodec.Encode(saved).AsSpan().StartsWith("OC2HOT05"u8));
            WithRestoredHotseatScenario(saved, (restored, target) =>
            {
                Equal(null, restored.Player); Equal(false, restored.AdvanceOne());
                Throws<InvalidOperationException>(() => restored.RestoreDeclaredScenarioScript("task.main"));
                Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                var client = restored.RestoreDeclaredScenarioScript("task.main");
                Equal(task.Identity, client.Identity); Equal(task.Grant, client.Grant);
                Throws<InvalidOperationException>(() => restored.RestoreDeclaredScenarioScript("task.main"));
                Throws<InvalidOperationException>(() => restored.BindDeclaredScenarioScript("task.main"));
                SameHotseatOwners(runtime, target);
                int gold = target.World.Civilizations[2].Gold;
                var money = client.Submit(ScenarioMoneyRequest(17, 2));
                Equal(true, restored.AdvanceOne()); Equal(CommandStatus.Completed, client.Result(money.Correlation.Command)!.Status);
                Equal(gold + 17, target.World.Civilizations[2].Gold);
                var retained = RoundTripHotseatOwner(restored.CaptureNativeScenarioOwner());
                WithRestoredHotseatScenario(retained, (again, final) =>
                {
                    Equal(true, again.AnswerAccess(again.PendingAccess!, true));
                    var claimed = again.RestoreDeclaredScenarioScript("task.main");
                    Equal(client.SubmissionCursor, claimed.SubmissionCursor);
                    Equal(client.Result(money.Correlation.Command), claimed.Result(money.Correlation.Command));
                    Equal(false, again.AdvanceOne()); SameHotseatOwners(target, final);
                });
            });
            game.Revoke(task.Identity);
            var revoked = RoundTripHotseatOwner(game.CaptureNativeScenarioOwner());
            Equal(0, revoked.ScenarioAuthorizations.Count); Equal(1, revoked.ActivatedScenarioScripts.Count);
            WithRestoredHotseatScenario(revoked, (restored, _) =>
            {
                Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                Throws<InvalidOperationException>(() => restored.RestoreDeclaredScenarioScript("task.main"));
                Throws<InvalidOperationException>(() => restored.BindDeclaredScenarioScript("task.main"));
            });
        });
    }

    private static void NativeHotseatAuthorityChoices()
    {
        foreach (string stage in new[] { "queued", "original", "private", "accepted", "timeout", "revoked", "accepted-revoked", "restore-revoked" })
        {
            WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
            {
                var original = game.Player!.Identity;
                var task = game.BindDeclaredScenarioScript("task.main"); var identity = task.Identity;
                var foreign = task.Grant.Recipients.Single(r => r.Participant != original.Participant);
                runtime.World.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == foreign.Civilization.Value ? "Secret" : ""));
                var choice = task.Submit(ScenarioChoiceRequest(foreign.Participant, timeout: true)).Correlation.Command;
                if (stage != "queued") { Equal(true, game.AdvanceOne()); }
                if (stage is not ("queued" or "original"))
                {
                    PumpHotseatOwner(game, () => game.PendingAccess is not null);
                    Equal(false, game.CanCaptureNativeScenarioOwner);
                    Equal(true, game.AnswerAccess(game.PendingAccess!, true, "Secret"));
                }
                if (stage is "accepted" or "accepted-revoked")
                { Equal(true, game.Player!.Reply(game.Decision!.Interaction!.Id, 0).Accepted); }
                if (stage == "timeout")
                { Equal(1, game.ExpireInteractions(game.Decision!.Interaction!.Spec.Deadline!.Value)); }
                if (stage is "revoked" or "accepted-revoked") { game.Revoke(identity); }
                Equal(false, game.CanCaptureNativeOwner); Equal(true, game.CanCaptureNativeScenarioOwner);
                var saved = RoundTripHotseatOwner(game.CaptureNativeScenarioOwner());
                var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch); clock.Advance(1000);
                using var target = new HotseatNativeRestoreFixture();
                var restored = target.Restore(saved, clock: clock, playWave: _ => { }, playMusic: _ => { }, scenarios: saved.ScenarioAuthorizations);
                Equal(null, restored.Player); Equal(null, restored.Decision); Equal(false, restored.AdvanceOne());
                if (stage == "restore-revoked") { game.Revoke(identity); restored.Revoke(identity); }
                clock.Advance(900000); Equal(0, restored.ExpireInteractions(clock.Milliseconds));
                if (restored.PendingAccess!.PasswordRequired)
                { Equal(false, restored.AnswerAccess(restored.PendingAccess, true, "secret")); }
                Throws<InvalidOperationException>(() => restored.RestoreDeclaredScenarioScript("task.main"));
                Equal(true, restored.AnswerAccess(restored.PendingAccess!, true, "Secret"));
                SameHotseatOwners(runtime, target.Runtime);
                Equal(game.Player!.Identity, restored.Player!.Identity);
                IScenarioClient? resumed = null;
                if (stage is "revoked" or "accepted-revoked" or "restore-revoked")
                { Throws<InvalidOperationException>(() => restored.RestoreDeclaredScenarioScript("task.main")); }
                else
                {
                    resumed = restored.RestoreDeclaredScenarioScript("task.main");
                    Equal(identity, resumed.Identity); Equal(task.SubmissionCursor, resumed.SubmissionCursor);
                }
                if (stage is "private" or "original")
                {
                    var prompt = resumed!.Result(choice)!.Interaction!;
                    Equal(true, prompt.Spec.Deadline >= 901000 && prompt.Spec.Deadline <= 901100);
                    Equal(0, restored.ExpireInteractions(prompt.Spec.Deadline!.Value - 1));
                }
                foreach (var owner in new[] { game, restored })
                {
                    if (stage is "queued" or "original" or "private")
                    {
                        PumpHotseatOwner(owner, () => owner.Decision is not null && owner.Player!.Identity.Participant == foreign.Participant);
                        Equal(true, owner.Player!.Reply(owner.Decision!.Interaction!.Id, 0).Accepted);
                    }
                    PumpHotseatOwner(owner, () => owner.CanSave && !owner.Busy && owner.Player!.Identity.Participant == original.Participant);
                    Equal(original.Observer, owner.Player!.Identity.Observer); Equal(null, owner.Decision);
                    Equal(false, owner.AdvanceOne());
                }
                if (resumed is not null)
                { Equal(task.Result(choice), resumed.Result(choice)); }
                SameHotseatOwners(runtime, target.Runtime);
                // The next real handoff must still begin from the interrupted turn.
                foreach (var owner in new[] { game, restored })
                {
                    _ = owner.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
                    PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer != original.Observer);
                }
                SameHotseatOwners(runtime, target.Runtime);
            });
        }
    }

    private static void NativeHotseatAuthorityAdmission()
    {
        WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
        {
            var task = game.BindDeclaredScenarioScript("task.main");
            var player = game.Bind(ControllerKind.Automation); var players = new OwnedList<ClientIdentity>([player.Identity]);
            Equal(false, game.CanCaptureNativeScenarioOwner); Equal(true, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
            var money = task.Submit(ScenarioMoneyRequest(7, 2)); Equal(true, game.AdvanceOne());
            var dialog = player.Submit(PlayerDialog.Request(NativePlayerMessage)); Equal(true, game.AdvanceOne());
            var saved = RoundTripHotseatOwner(game.CaptureNativeScenarioOwner(players));
            using (var denied = new HotseatNativeRestoreFixture())
            {
                Throws<InvalidDataException>(() => denied.Restore(saved, players, playWave: _ => { }, playMusic: _ => { }, scenarios: new([])));
                var changed = saved.ScenarioAuthorizations[0] with { Grant = new(ScenarioReadScope.None, new([]), new([])) };
                Throws<InvalidDataException>(() => denied.Restore(saved, players, playWave: _ => { }, playMusic: _ => { }, scenarios: new([changed])));
            }
            WithRestoredHotseatScenario(saved, (restored, target) =>
            {
                Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                var resumed = restored.RestoreDeclaredScenarioScript("task.main");
                var resumedPlayer = restored.RestorePlayerBinding(player.Identity);
                Equal(task.Result(money.Correlation.Command), resumed.Result(money.Correlation.Command));
                Equal(true, restored.Player!.Reply(restored.Decision!.Interaction!.Id, 0).Accepted);
                Equal(true, restored.AdvanceOne()); Equal(CommandStatus.Completed, resumedPlayer.Result(dialog.Correlation.Command)!.Status);
                Equal(true, game.Player!.Reply(game.Decision!.Interaction!.Id, 0).Accepted); Equal(true, game.AdvanceOne());
                SameHotseatOwners(runtime, target);
            });
            byte[] bytes = NativeHotseatOwnerStateCodec.Encode(saved);
            Reject(b => b[7] = (byte)'4');
            var name = new OpenCiv2.IO.ByteWriter(); name.I32(9); name.Append(System.Text.Encoding.Unicode.GetBytes("task.main"));
            int offset = bytes.AsSpan(0, bytes.Length - 32).IndexOf(name.ToArray()); Equal(true, offset > 0);
            Reject(b => b[offset + 4] = (byte)'x');
            Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(offset + name.Count + 16), player.Identity.Controller.Value));
            Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(offset + name.Count + 8), 0));
            // Last metadata fields are the interrupted participant and temporary-access flag.
            int block = 8;
            for (int i = 0; i < 4; ++i) { block += 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(block)); }
            int end = block + 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(block));
            Reject(b => b[end - 1] = 1);
            Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(end - 9), 0));
            void Reject(Action<byte[]> edit)
            {
                byte[] invalid = (byte[])bytes.Clone(); edit(invalid);
                SHA256.HashData(invalid.AsSpan(0, invalid.Length - 32)).CopyTo(invalid, invalid.Length - 32);
                Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(invalid));
            }
        });
    }
}
