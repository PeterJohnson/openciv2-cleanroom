using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // OC2HOT03: approval is host authority; password acceptance is player access.
    // Neither alone exposes a saved automation binding or its private deliveries.
    private static void NativeHotseatPlayerResume()
    {
        using var f = new HotseatOwnerFixture(); var game = f.Start()!;
        PumpHotseatOwner(game, () => game.CanSave);
        var departed = game.Bind(ControllerKind.Automation);
        var earlier = departed.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        CheckRevoked(departed, AccessFailure.Revoked);
        var change = game.BeginPasswordChange(); game.AnswerPasswordChange(change, true, "Secret");
        game.AnswerPasswordChange(game.PendingPasswordChange!, true);
        var a = game.Bind(ControllerKind.Automation); var b = game.Bind(ControllerKind.Automation);
        var accepted = a.Submit(new(LocalGameplaySession.Rates,
            new([new("tax", new CommandValue.Integer(4)), new("science", new CommandValue.Integer(4))])));
        PumpHotseatOwner(game, () => a.Result(accepted.Correlation.Command)!.Status.Terminal());
        Equal(CommandStatus.Completed, a.Result(accepted.Correlation.Command)!.Status);
        Equal(CommandStatus.Rejected, b.Submit(new("missing", new([]))).Status);
        a.Updates();
        var players = new OwnedList<ClientIdentity>([a.Identity, b.Identity]);
        var saved = RoundTripHotseatOwner(game.CaptureNativeOwner(players));
        Equal(players, saved.PlayerAuthorizations);
        Equal(true, NativeHotseatOwnerStateCodec.Encode(saved).AsSpan().StartsWith("OC2HOT03"u8));
        using (var denied = new HotseatNativeRestoreFixture())
        { Throws<InvalidDataException>(() => denied.Restore(saved)); }
        using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(saved, players);
        Equal(null, restored.Player); Equal(false, restored.AdvanceOne());
        Throws<InvalidOperationException>(() => restored.RestorePlayerBinding(a.Identity));
        Equal(false, restored.AnswerAccess(restored.PendingAccess!, true, "secret"));
        Throws<InvalidOperationException>(() => restored.RestorePlayerBinding(a.Identity));
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true, "Secret"));
        Throws<InvalidOperationException>(() => restored.RestorePlayerBinding(a.Identity with { Observer = new(1) }));
        var resumedA = restored.RestorePlayerBinding(a.Identity); var resumedB = restored.RestorePlayerBinding(b.Identity);
        Throws<InvalidOperationException>(() => restored.RestorePlayerBinding(a.Identity));
        Equal(a.SubmissionCursor, resumedA.SubmissionCursor); Equal(b.SubmissionCursor, resumedB.SubmissionCursor);
        Equal(game.Player!.SubmissionCursor, restored.Player!.SubmissionCursor);
        Sequence(NativeHotseatOwnerStateCodec.Encode(saved), NativeHotseatOwnerStateCodec.Encode(restored.CaptureNativeOwner(players)));
        Equal(a.Updates(), resumedA.Updates()); Equal(b.Updates(), resumedB.Updates());
        Equal(null, resumedA.Result(earlier.Correlation.Command));
        Equal(a.Result(accepted.Correlation.Command), resumedA.Result(accepted.Correlation.Command));
        SameHotseatOwners(f.Runtime, target.Runtime);
        foreach (var owner in new[] { game, restored })
        {
            _ = owner.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value == 1);
            var returned = owner.Bind(ControllerKind.Automation);
            Equal(CommandStatus.Completed, returned.Result(earlier.Correlation.Command)!.Status);
            Equal(null, returned.Result(accepted.Correlation.Command));
            owner.Revoke(returned.Identity);
        }
        CheckRevoked(resumedA, AccessFailure.Revoked); CheckRevoked(resumedB, AccessFailure.Revoked);
        SameHotseatOwners(f.Runtime, target.Runtime);
    }

    private static void NativeHotseatPlayerDialogs()
    {
        foreach (string stage in new[] { "new", "new-cancel", "waiting", "accepted", "text", "cancel", "own-cancel", "timeout" })
        {
            using var f = new HotseatOwnerFixture(); var game = f.Start()!;
            PumpHotseatOwner(game, () => game.CanSave);
            var player = game.Bind(ControllerKind.Automation); var other = game.Bind(ControllerKind.Automation);
            var players = new OwnedList<ClientIdentity>([player.Identity, other.Identity]);
            var pending = player.Submit(PlayerDialog.Request(stage == "text" ? NativePlayerText : NativePlayerMessage));
            Equal(CommandStatus.Pending, pending.Status);
            if (stage is not ("new" or "new-cancel")) { Equal(true, game.AdvanceOne()); }
            var interaction = player.Result(pending.Correlation.Command)!.Interaction;
            if (stage is "accepted" or "text")
            {
                Equal(false, other.Reply(interaction!.Id, 0).Accepted);
                Equal(true, (stage == "text" ? game.Player!.Reply(interaction.Id, 0, "Saved 世界") : game.Player!.Reply(interaction.Id, 0)).Accepted);
            }
            if (stage is "new-cancel" or "own-cancel") { Equal(true, player.Cancel(pending.Correlation.Command).Accepted); }
            if (stage == "cancel") { Equal(true, game.Player!.Cancel(pending.Correlation.Command).Accepted); }
            if (stage == "timeout") { Equal(1, f.Runtime.ExpireInteractions(interaction!.Spec.Deadline!.Value)); }
            Equal(false, game.CanCaptureNativeOwner); Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
            var saved = RoundTripHotseatOwner(game.CaptureNativeOwner(players));
            Equal(pending.Correlation.Command, saved.PendingPlayerCommand);
            var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch); clock.Advance(1000);
            using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(saved, players, clock);
            Equal(null, restored.Decision); Equal(false, restored.AdvanceOne());
            clock.Advance(900000); // Password wait cannot consume the restored decision timeout.
            Equal(0, restored.ExpireInteractions(clock.Milliseconds));
            Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
            var resumed = restored.RestorePlayerBinding(player.Identity);
            _ = restored.RestorePlayerBinding(other.Identity);
            Equal(player.SubmissionCursor, resumed.SubmissionCursor);
            Equal(game.Player!.SubmissionCursor, restored.Player!.SubmissionCursor);
            Sequence(OpenCiv2.Formats.NativeWorldCodec.Encode(f.Runtime.World, f.Runtime.Process),
                OpenCiv2.Formats.NativeWorldCodec.Encode(target.Runtime.World, target.Runtime.Process));
            Equal(f.Runtime.GameplayRandom.Capture(), target.Runtime.GameplayRandom.Capture());
            Equal(f.Runtime.PresentationRandom.Capture(), target.Runtime.PresentationRandom.Capture());
            var before = player.Updates(); var after = resumed.Updates(); Equal(before.Count, after.Count);
            for (int i = 0; i < before.Count; ++i)
            { Equal(before[i] with { Interaction = after[i].Interaction }, after[i]); }
            if (stage == "new") { Equal(true, restored.AdvanceOne()); }
            if (stage is "new" or "waiting")
            {
                var prompt = resumed.Result(pending.Correlation.Command)!.Interaction!;
                if (stage == "new") { Equal(1501000UL, prompt.Spec.Deadline); }
                else { Equal(interaction!.Id, prompt.Id); }
                Equal(true, prompt.Spec.Deadline >= 901000 && prompt.Spec.Deadline <= 1501000);
                clock.Advance(checked((uint)(prompt.Spec.Deadline!.Value - clock.Milliseconds - 1)));
                Equal(0, target.Runtime.ExpireInteractions(clock.Milliseconds));
                clock.Advance(1); Equal(1, target.Runtime.ExpireInteractions(clock.Milliseconds));
            }
            Equal(true, restored.AdvanceOne());
            var result = resumed.Result(pending.Correlation.Command)!; Equal(CommandStatus.Completed, result.Status);
            Equal(stage is "new" or "waiting" or "timeout" ? "TimedOut" : stage is "cancel" or "new-cancel" or "own-cancel" ? "Cancelled" : "Accepted",
                ((CommandValue.Text)CommandDescriptor.Value(result.Result, "outcome")).Value);
            if (stage == "text") { Equal("Saved 世界", ((CommandValue.Text)CommandDescriptor.Value(result.Result, "text")).Value); }
            Equal(false, restored.AdvanceOne()); Equal(result, resumed.Result(pending.Correlation.Command));
            Equal(null, restored.CaptureNativeOwner(players).PendingPlayerCommand);
        }
    }

    private static void NativeHotseatPlayerAdmission()
    {
        using var f = new HotseatOwnerFixture(); var game = f.Start()!;
        PumpHotseatOwner(game, () => game.CanSave);
        var player = game.Bind(ControllerKind.Automation); var players = new OwnedList<ClientIdentity>([player.Identity]);
        Equal(false, game.CanCaptureNativeOwner);
        Equal(false, game.CanCaptureNativeOwnerWithPlayers(new([game.Player!.Identity])));
        Equal(false, game.CanCaptureNativeOwnerWithPlayers(new([player.Identity, player.Identity])));
        Equal(false, game.CanCaptureNativeOwnerWithPlayers(new([player.Identity with { Observer = new(2) }])));
        using (f.Runtime.PinWorld()) { Equal(false, game.CanCaptureNativeOwnerWithPlayers(players)); }
        var extra = game.Bind(ControllerKind.Scripted); Equal(false, game.CanCaptureNativeOwnerWithPlayers(players));
        game.Revoke(extra.Identity);
        var command = player.Submit(new(LocalGameplaySession.Rates,
            new([new("tax", new CommandValue.Integer(4)), new("science", new CommandValue.Integer(4))])));
        Equal(false, game.CanCaptureNativeOwnerWithPlayers(players));
        PumpHotseatOwner(game, () => player.Result(command.Correlation.Command)!.Status.Terminal());
        Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
        var saved = game.CaptureNativeOwner(players); byte[] bytes = NativeHotseatOwnerStateCodec.Encode(saved);
        var signature = new OpenCiv2.IO.ByteWriter();
        signature.U64(game.Player!.SubmissionCursor); signature.I32(1); signature.U8(1);
        signature.U64(player.Identity.Runtime.Value); signature.U64(player.Identity.Session.Value);
        signature.U64(player.Identity.Participant.Value); signature.U64(player.Identity.Controller.Value);
        signature.U8(player.Identity.Observer.Value); signature.I32((int)ControllerKind.Automation); signature.I32((int)AccessClass.Player);
        signature.U64(player.SubmissionCursor);
        int offset = bytes.AsSpan(0, bytes.Length - 32).IndexOf(signature.ToArray()); Equal(true, offset > 0);
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(offset + 8), 0));
        Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(offset + 29), 2)); // Foreign participant.
        Reject(b => b[offset + 45] = 2); // Foreign observer.
        Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(offset + 37), game.Player.Identity.Controller.Value));
        Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(offset + signature.Count - 8), 0));
        var actor = new OpenCiv2.IO.ByteWriter();
        actor.U8(1); actor.U64(player.Identity.Participant.Value); actor.U8(player.Identity.Observer.Value);
        actor.U8(1); actor.U64(player.Identity.Controller.Value); actor.I32((int)AccessClass.Player); actor.U8(0);
        int actorOffset = bytes.AsSpan(0, bytes.Length - 32).IndexOf(actor.ToArray()); Equal(true, actorOffset > 0);
        Reject(b => { BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(actorOffset + 1), 2); b[actorOffset + 9] = 2; });
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(actorOffset + 19), (int)AccessClass.Developer));
        using (var rejected = new HotseatNativeRestoreFixture())
        { Throws<InvalidDataException>(() => rejected.Restore(saved, new([player.Identity with { Observer = new(2) }]))); }
        game.Revoke(player.Identity); Equal(false, game.CanCaptureNativeOwnerWithPlayers(players));
        Equal(true, game.CanCaptureNativeOwner);
        void Reject(Action<byte[]> edit)
        {
            byte[] invalid = (byte[])bytes.Clone(); edit(invalid);
            SHA256.HashData(invalid.AsSpan(0, invalid.Length - 32)).CopyTo(invalid, invalid.Length - 32);
            Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(invalid));
        }
    }
}
