using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class HotseatNativeRestoreFixture : IDisposable
    {
        public LoadedOwnerFixture Input { get; } = new();
        public HotseatGame? Game;
        public SessionRuntime Runtime => Input.Candidate!;
        public MapPoint Cursor;
        public int Starts, Stops, Resumes, Conceals;
        public bool FailPresent, FailResume;
        public Action? Resuming;
        public HotseatGame Restore(NativeHotseatOwnerState saved, OwnedList<ClientIdentity>? players = null, IPlatformClock? clock = null,
            Action<ResolvedResource>? playWave = null, Action<int>? playMusic = null, OwnedList<ScenarioAuthorization>? scenarios = null)
        {
            Cursor = saved.View.Cursor;
            Input.Source.ReadView = () => new(Cursor, null);
            var common = NativeOwnerRestoreServices(Input);
            var present = common.Present;
            common = common with
            {
                Present = (runtime, current, recipient, gameplay) => FailPresent
                ? throw new IOException("Native hotseat presentation unavailable") : present(runtime, current, recipient, gameplay)
            };
            return Game = HotseatGame.RestoreNativeOwner(saved, new(common, new(
                () => { ++Conceals; Equal(null, Game!.Player); },
                result => { if (result.CenterAndCursor is { } point) { Cursor = point; } },
                () => ++Starts, () => ++Stops, () => { }, () =>
                { ++Resumes; Resuming?.Invoke(); if (FailResume) { throw new IOException("Native timer unavailable"); } })),
                clock ?? new ManualPlatformClock(DateTimeOffset.UnixEpoch), authorizedPlayers: players, playWave: playWave, playMusic: playMusic,
                authorizedScenarios: scenarios);
        }
        public void Dispose() { Game?.Dispose(); Input.Dispose(); }
    }

    private static void SameHotseatOwners(SessionRuntime source, SessionRuntime restored)
    {
        Sequence(NativeWorldCodec.Encode(source.World, source.Process), NativeWorldCodec.Encode(restored.World, restored.Process));
        Equal(source.GameplayRandom.Capture(), restored.GameplayRandom.Capture());
        Equal(source.PresentationRandom.Capture(), restored.PresentationRandom.Capture());
        Equal(source.CaptureHotseatInput(), restored.CaptureHotseatInput());
    }

    // N04/X01: full owner restoration preserves actor, retained roster, history, private
    // delivery and accepted input without repeating N01/F06 or exposing a saved capability.
    private static void NativeHotseatOwnerResume()
        => NativeHotseatOwnerResume(false);
    private static void NativeHotseatOwnerResume(bool durable)
    {
        using var source = new HotseatOwnerFixture(); source.Options.Timer = _ => 2;
        var game = source.Start()!; PumpHotseatOwner(game, () => game.CanSave);
        var first = game.Player!;
        var unit = first.OwnUnits().Records[0];
        var found = first.Submit(new(LocalGameplaySession.Found,
            new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        CheckRevoked(first, AccessFailure.Revoked);
        var change = game.BeginPasswordChange(); game.AnswerPasswordChange(change, true, "Secret");
        game.AnswerPasswordChange(game.PendingPasswordChange!, true);
        Equal(false, source.Runtime.World.Multiplayer.Passwords.Pending[2]);
        var prepared = game.Player!.Submit(new(LocalGameplaySession.PrepareAdvisor,
            new([new("kind", new CommandValue.Integer((int)AdvisorKind.Military))])));
        PumpHotseatOwner(game, () => game.Player!.Result(prepared.Correlation.Command)!.Status.Terminal());
        Equal(false, game.CanSave); Equal(true, game.CanCaptureNativeOwner);
        source.Cursor = new(14, 12);
        source.Shared.ReadView = () =>
        {
            Throws<InvalidOperationException>(() => game.CaptureNativeOwner());
            Throws<InvalidOperationException>(() => game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([]))));
            return new(source.Cursor, null);
        };
        var saved = game.CaptureNativeOwner(); var before = game.Player.ObserveSinglePlayer()!;
        if (durable) { saved = RoundTripHotseatOwner(saved); }
        source.Shared.ReadView = () => new(source.Cursor, null);
        var report = game.Player.ObserveAdvisor(AdvisorKind.Military); Equal(true, report is not null);
        var updates = game.Player.Updates(); var notices = game.Player.ObserveNotices();
        using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(saved);
        target.Resuming = () => Throws<InvalidOperationException>(() => restored.AdvanceOne());
        Equal(true, restored.Ready); Equal(null, restored.Player); Equal(false, restored.CanSave);
        Equal(false, restored.CanCaptureNativeOwner); Equal(null, restored.Decision); Equal(false, restored.AdvanceOne());
        Equal(0, target.Input.Reads); Equal(0, target.Input.Parses); Equal(0, target.Input.Music);
        Equal(0, target.Starts); Equal(0, target.Resumes); Equal(0, target.Conceals);
        Throws<InvalidOperationException>(() => restored.Bind(ControllerKind.Frontend));
        var access = restored.PendingAccess!; Equal(2, access.Civilization.Value); Equal(true, access.PasswordRequired);
        Equal(false, restored.AnswerAccess(access, false)); Equal(null, restored.Player);
        Equal(false, restored.AnswerAccess(access, true, "secret")); Equal(null, restored.Player);
        SameHotseatOwners(source.Runtime, target.Runtime);
        Throws<InvalidOperationException>(() => restored.AnswerAccess(access, true, "Secret"));
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true, "Secret"));
        Equal(1, target.Resumes); Equal(game.Player.Identity, restored.Player!.Identity);
        Equal(game.Player.SubmissionCursor, restored.Player.SubmissionCursor);
        Equal(before, restored.Player.ObserveSinglePlayer()); Equal(report, restored.Player.ObserveAdvisor(AdvisorKind.Military));
        Equal(notices, restored.Player.ObserveNotices()); Equal(updates, restored.Player.Updates());
        Equal(null, restored.Player.Result(found.Correlation.Command));
        Equal(game.Player.Result(prepared.Correlation.Command), restored.Player.Result(prepared.Correlation.Command));
        Equal(game.RuleIdentity, restored.RuleIdentity); SameHotseatOwners(source.Runtime, target.Runtime);
        foreach (var owner in new[] { game, restored })
        {
            PumpHotseatOwner(owner, () => owner.CanSave);
            _ = owner.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value == 1);
            Equal(1, owner.Player!.OwnCities().Records.Count);
            Equal(CommandStatus.Completed, owner.Player.Result(found.Correlation.Command)!.Status);
        }
        Equal(game.Player!.Identity, restored.Player!.Identity);
        Equal(game.Player.ObserveSinglePlayer(), restored.Player.ObserveSinglePlayer());
        SameHotseatOwners(source.Runtime, target.Runtime);
        Equal(CoreSaveStatus.Success, game.SaveClassic("exact.HOT", source.Shared.Storage));
        Equal(CoreSaveStatus.Success, restored.SaveClassic("exact.HOT", target.Input.Source.Storage));
        Sequence(source.Shared.Files["exact.HOT"], target.Input.Source.Files["exact.HOT"]);
        int originalGold = source.Runtime.World.Civilizations[1].Gold;
        target.Runtime.World.Civilizations[1].Gold += 17;
        Equal(originalGold, source.Runtime.World.Civilizations[1].Gold);
        using var again = new HotseatNativeRestoreFixture(); var independent = again.Restore(saved);
        Equal(before.Observation.Observer, independent.PendingAccess!.Civilization);
    }

    private static void NativeHotseatOwnerAdmission()
    {
        using var source = new HotseatOwnerFixture(); var game = source.Start()!;
        Equal(false, game.CanCaptureNativeOwner); Throws<InvalidOperationException>(() => game.CaptureNativeOwner());
        PumpHotseatOwner(game, () => game.CanSave);
        var extra = game.Bind(ControllerKind.Automation); Equal(false, game.CanCaptureNativeOwner);
        game.Revoke(extra.Identity); Equal(true, game.CanCaptureNativeOwner);
        using (source.Runtime.PinWorld()) { Equal(false, game.CanCaptureNativeOwner); }
        game.BeginPasswordChange(); Equal(false, game.CanCaptureNativeOwner);
        game.AnswerPasswordChange(game.PendingPasswordChange!, false);
        var pending = game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
        Equal(false, game.CanCaptureNativeOwner);
        PumpHotseatOwner(game, () => game.Player!.Result(pending.Correlation.Command)!.Status.Terminal());
        Equal(true, game.CanCaptureNativeOwner);
        var saved = game.CaptureNativeOwner(); var before = SinglePlayerSnapshot.Capture(game.Player!);
        using (var failure = new HotseatNativeRestoreFixture { FailPresent = true })
        {
            Throws<IOException>(() => failure.Restore(saved)); Equal(false, failure.Runtime.Active);
            Equal(before, SinglePlayerSnapshot.Capture(game.Player!));
        }
        using (var cancelled = new HotseatNativeRestoreFixture())
        {
            var candidate = cancelled.Restore(saved); Equal(null, candidate.Player);
            candidate.RequestStop(); Equal(false, cancelled.Runtime.Active);
            Equal(before, SinglePlayerSnapshot.Capture(game.Player!));
        }
        using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(saved);
        Equal(false, restored.PendingAccess!.PasswordRequired);
        Equal(true, restored.AnswerAccess(restored.PendingAccess, true));
        Equal(0, target.Resumes); // Completed End Turn already ended the human phase.
        foreach (var owner in new[] { game, restored })
        { PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value == 2); }
        SameHotseatOwners(source.Runtime, target.Runtime);
    }

    private static void NativeHotseatOwnerClassicScenario()
        => NativeHotseatOwnerClassicScenario(false);
    private static void NativeHotseatOwnerClassicScenario(bool durable)
    {
        using var source = new HotseatLoadFixture(); source.Scenario(); _ = source.Load();
        source.Runtime.World.Multiplayer.Saved.TurnTimeLimit = 60000;
        var game = source.Game!; PumpHotseatOwner(game, () => game.CanSave);
        Equal(true, source.Runtime.World.Events.Collection.At(0).Values.Actions.Consumed);
        var saved = game.CaptureNativeOwner();
        if (durable) { saved = RoundTripHotseatOwner(saved); }
        using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(saved);
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
        SameHotseatOwners(source.Runtime, target.Runtime);
        Equal(CoreSaveStatus.Success, game.SaveClassic("scenario.HOT", source.Input.Source.Storage));
        Equal(CoreSaveStatus.Success, restored.SaveClassic("scenario.HOT", target.Input.Source.Storage));
        Sequence(source.Input.Source.Files["scenario.HOT"], target.Input.Source.Files["scenario.HOT"]);
        using var failure = new HotseatNativeRestoreFixture { FailResume = true };
        var rejected = failure.Restore(saved);
        Throws<IOException>(() => rejected.AnswerAccess(rejected.PendingAccess!, true));
        Equal(false, failure.Runtime.Active); Equal(null, rejected.Player); Equal(true, game.CanSave);
    }
}
