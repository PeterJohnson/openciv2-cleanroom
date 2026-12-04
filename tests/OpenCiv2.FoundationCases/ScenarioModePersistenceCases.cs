using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03's real editor retains the package and events when disabling the Scenario bit.
    private static void DisableNativeScenarioMode(SinglePlayerGame game, IFileStorage storage)
    {
        var mode = game.ScenarioModeEditor(new(_ => false, _ => true, storage));
        var state = mode.Inspect()!;
        var prepared = mode.Apply(new(ScenarioModeEditKind.Prepare, state.Revision, state.ConfirmationRequired));
        Equal(true, prepared.Receipt.Accepted);
        if (prepared.FolderRequired)
            Equal(true, mode.Apply(new(ScenarioModeEditKind.Folder, mode.Inspect()!.Revision, Folder: "MODEOFF")).Receipt.Accepted);
        if (mode.Inspect()!.Scenario)
            Equal(true, mode.Apply(new(ScenarioModeEditKind.Prepare, mode.Inspect()!.Revision)).Receipt.Accepted);
        Equal(false, mode.Inspect()!.Scenario);
    }

    private static void NativeModeDisabledCapsules()
    {
        foreach (int edits in new[] { 0, 1, 2 })
        {
            using var f = new LoadedOwnerFixture(); List<ResolvedResource> sounds = [];
            var selection = NativeOwnerSelection(f, sounds); using var game = StartNativeOwner(f, selection);
            OwnedCommand(game, SinglePlayerSession.Advance); var runtime = f.Candidate!;
            if (edits > 0)
            {
                var rules = runtime.Process.Rules; rules.Definitions.Improvements[1] = rules.Definitions.Improvements[1] with { CostRows = (byte)(rules.Definitions.Improvements[1].CostRows + 1) };
                RuleCompatibility.RestoreUnitFlags(rules.Definitions, UnitEditorRetainedFlags());
            }
            if (edits > 1) EditContinuationTribes(runtime);
            DisableNativeScenarioMode(game, f.Source.Storage);
            Equal(CoreSaveStatus.Success, game.SaveContinuation("off.oc2save", f.Source.Storage));
            Equal(false, runtime.World.Globals.Status.HasScenario);
            byte[] bytes = f.Source.Files["off.oc2save"]; Equal(true, bytes.AsSpan().StartsWith("OC2SCN05"u8));
            Equal((byte)(edits == 0 ? 0 : edits == 1 ? 1 : 3), bytes[8]);
            var saved = ScenarioContinuationCodec.Decode(bytes); Equal(selection.Content, saved.Content);
            Equal(false, StateConversion.ToLive(ClassicFiles.DecodeStoredSave(saved.ClassicWorld.ToArray()).Globals).Status.HasScenario);
            BytesEqual(bytes, ScenarioContinuationCodec.Encode(saved.Identity, saved.Content, saved.ScenarioId, saved.Events,
                saved.ClassicWorld.ToArray(), saved.Definitions, saved.LiveIdentity, saved.UnitFlags, saved.Tribes));
            foreach (byte options in new byte[] { 2, 4, 255 })
            {
                var bad = bytes.ToArray(); bad[8] = options;
                Throws<InvalidDataException>(() => ScenarioContinuationCodec.Decode(NativeRecordSeal(bad[..^32])));
            }
            var old = new List<byte>(bytes[..^32]); old.RemoveAt(8); old[7] = (byte)(edits == 0 ? '1' : edits == 1 ? '3' : '4');
            Throws<InvalidDataException>(() => ScenarioContinuationCodec.Decode(NativeRecordSeal(old.ToArray())));
            Equal(true, game.CanCaptureNativeScenarioOwner);
            using var exact = new LoadedOwnerFixture();
            var checkpoint = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
            using var restored = SinglePlayerGame.RestoreNativeScenarioOwner(checkpoint, NativeOwnerRestoreServices(exact), _ => { }, _ => { },
                checkpoint.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch)).Game;
            SameNativeReplayWorld(runtime, exact.Candidate!); Equal(true, restored.CanCaptureNativeScenarioOwner);
            using var target = new LoadedOwnerFixture(); List<ResolvedResource> resumedSounds = [];
            using var loaded = ResumeNativeOwner(target, bytes, resumedSounds);
            Equal(false, target.Candidate!.World.Globals.Status.HasScenario);
            Equal(CommandStatus.Completed, OwnedCommand(loaded, SinglePlayerSession.Advance).Status);
            Equal(0, resumedSounds.Count); Equal(game.NativeScenarioId, loaded.NativeScenarioId);
            Equal(CoreSaveStatus.Success, loaded.SaveContinuation("again.oc2save", target.Source.Storage));
            var again = ScenarioContinuationCodec.Decode(target.Source.Files["again.oc2save"]);
            Equal(saved.Events, again.Events); Equal(saved.Definitions, again.Definitions); Equal(saved.UnitFlags, again.UnitFlags); Equal(saved.Tribes, again.Tribes);
            f.Source.Files.Clear();
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            var autos = f.Source.Files.Where(p => p.Key.EndsWith(".oc2save", StringComparison.Ordinal)).ToArray();
            Equal(true, autos.Length > 0);
            foreach (var auto in autos)
            {
                var image = ScenarioContinuationCodec.Decode(auto.Value); Equal(true, auto.Value.AsSpan().StartsWith("OC2SCN05"u8));
                Equal(saved.Events, image.Events); Equal(saved.Content, image.Content);
            }
            Equal(true, game.CanCaptureNativeScenarioOwner);
        }
    }

    private static void NativeModeDisabledAuthority()
    {
        foreach (bool accepted in new[] { false, true })
        {
            using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
            OwnedCommand(game, SinglePlayerSession.Advance); var runtime = f.Candidate!;
            var seat = game.Player.Identity.Participant;
            var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All,
                [SessionRuntime.ScenarioMoney, SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, game.Player.Identity.Observer)));
            DisableNativeScenarioMode(game, f.Source.Storage); runtime.World.Globals.Status.ScenarioExport = false;
            var request = client.Submit(ScenarioChoiceRequest(seat, timeout: false)); Equal(true, game.AdvanceOne());
            var question = client.Result(request.Correlation.Command)!.Interaction!;
            if (accepted) Equal(true, game.Player.Reply(question.Id, 0).Accepted);
            var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
            using var next = new LoadedOwnerFixture();
            var restoration = SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(next), _ => { }, _ => { },
                saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch));
            using var restored = restoration.Game; var resumed = restoration.Scenarios.Single();
            SameNativeReplayWorld(runtime, next.Candidate!); Equal(client.Identity, resumed.Identity);
            Equal(client.Result(request.Correlation.Command), resumed.Result(request.Correlation.Command));
            if (!accepted)
            {
                Equal(true, game.Player.Reply(question.Id, 0).Accepted);
                Equal(true, restored.Player.Reply(question.Id, 0).Accepted);
            }
            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
            Equal(CommandStatus.Completed, resumed.Result(request.Correlation.Command)!.Status);
            Equal(client.Result(request.Correlation.Command), resumed.Result(request.Correlation.Command));
            SameNativeReplayWorld(runtime, next.Candidate!); Equal(true, restored.CanCaptureNativeScenarioOwner);
            Equal(false, restored.CanSaveContinuation);
        }
    }

    private static void NativeModeDisabledHotseat()
    {
        using var f = new HotseatScenarioFixture(protect: false); var game = StartNativeHotseat(f, NativeHotseatSelection(f, [])).Game!;
        PumpHotseatOwner(game, () => game.CanSave);
        f.Runtime.World.Globals.Status.Scenario = f.Runtime.World.Globals.Status.ScenarioExport = false;
        var saved = RoundTripHotseatOwner(game.CaptureNativeOwner());
        using var target = new HotseatNativeRestoreFixture(); var restored = target.Restore(saved, playWave: _ => { }, playMusic: _ => { });
        Equal(null, restored.Player); Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
        SameHotseatOwners(f.Runtime, target.Runtime); Equal(game.NativeScenarioId, restored.NativeScenarioId);
        f.Load.Input.Source.Files.Clear();
        int first = game.Player!.Identity.Observer.Value;
        foreach (var owner in new[] { game, restored })
        {
            owner.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value != first);
            owner.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value == first);
        }
        SameHotseatOwners(f.Runtime, target.Runtime);
        var autos = f.Load.Input.Source.Files.Where(p => p.Key.EndsWith(".oc2save", StringComparison.Ordinal)).ToArray();
        Equal(true, autos.Length > 0);
        foreach (var auto in autos)
        {
            Equal(true, auto.Value.AsSpan().StartsWith("OC2SCN05"u8));
            var capsule = ScenarioContinuationCodec.Decode(auto.Value);
            Equal((short)GameMode.Hotseat, ClassicFiles.DecodeStoredSave(capsule.ClassicWorld.ToArray()).Globals.Multiplayer);
        }
        using var loading = new LoadedOwnerFixture();
        var resumed = HotseatGame.LoadScenarioContinuation(new(996), new(123, 456),
            PreferenceFiles.Capture(loading.Source.Entry.Runtime.Process), "C:\\native\\off.oc2save", autos[0].Value,
            new(loading.Services, new(() => { }, _ => { }, () => { }, () => { }, () => { }, () => { })), _ => { }, _ => { });
        using var loaded = resumed.Game!; PumpHotseatOwner(loaded, () => loaded.CanSave);
        Equal(CoreLoadStatus.Success, resumed.Status); Equal(game.NativeScenarioId, loaded.NativeScenarioId);
        Equal(false, loading.Candidate!.World.Globals.Status.HasScenario); Equal(true, loaded.CanCaptureNativeOwner);
        Throws<InvalidDataException>(() => ResumeNativeOwner(loading, autos[0].Value, []));
    }
}
