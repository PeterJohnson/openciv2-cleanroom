using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Authored fixture copy through the existing native world components. The process
    // starts from the same fixture; only its mutable movement table/flag changes here.
    // This is not the enclosing native hotseat owner/file format.
    private static void CopyHotseatInputWorld(SessionRuntime source, SessionRuntime target)
    {
        NativeWorldRecordCodec.Decode(NativeWorldRecordCodec.Encode(source.World)).Apply(target.World);
        NativeEntityCodec.Decode(NativeEntityCodec.Encode(source.World.Entities)).Apply(target.World.Entities);
        target.World.Map.Restore(NativeMapCodec.Decode(NativeMapCodec.Encode(source.World.Map)));
        NativeWorkspaceCodec.Decode(NativeWorkspaceCodec.Encode(source.World)).Apply(target.World);
        NativeEventStateCodec.Decode(NativeEventStateCodec.Encode(source.World.Events)).Apply(target.World.Events);
        source.Process.Rules.Definitions.Units.CopyTo(target.Process.Rules.Definitions.Units, 0);
        target.Process.Rules.DoubleMovementApplied = source.Process.Rules.DoubleMovementApplied;
        Sequence(NativeWorldCodec.Encode(source.World, source.Process), NativeWorldCodec.Encode(target.World, target.Process));
    }

    // N04/F04: restore both unhandled and completed input, End Turn and timer expiry.
    // The real scheduler then crosses to the other human and completes the same round.
    private static void HotseatInputResume()
    {
        foreach (string command in new[] { "none", "idle", LocalGameplaySession.Fortify, LocalGameplaySession.EndTurn, "timer" })
        {
            using var source = new HotseatPlayFixture(prepare: f =>
            {
                f.Data.World.Multiplayer.Saved.DoubleMovement = true; f.Data.World.Multiplayer.Saved.ShowHumanStarts = 1;
                if (command == "idle") { f.Data.Unit(0).Orders = UnitOrder.Fortified; }
            });
            source.Begin(); var a = source.Shared;
            // A native continuation must not reapply N01 startup to these live values.
            a.World.Multiplayer.Saved.DoubleMovement = false;
            DiplomaticRelations.Set(a.World, 1, 2, new() { Contact = false });
            if (command == "timer") { a.World.PlayerPhaseActive = false; }
            else if (command is not ("none" or "idle"))
            { Equal(CommandStatus.Completed, a.Run(command == LocalGameplaySession.Fortify ? a.UnitRequest(command) : new(command, new([]))).Status); }
            var saved = a.Runtime.CaptureHotseatInput();
            Equal(command is not ("none" or "idle" or "timer"), saved.InputHandled);
            Equal(command == "idle", saved.Round.Human.Active is null);
            Equal(command == LocalGameplaySession.EndTurn, saved.AdvanceRequested);
            Equal(1, saved.AdmittedCivilization); Equal(true, saved.Round.TimedHuman);
            var world = NativeWorldCodec.Encode(a.World, a.Runtime.Process);
            var random = a.Runtime.GameplayRandom.Capture(); var presentation = a.Runtime.PresentationRandom.Capture();
            Equal(saved, a.Runtime.CaptureHotseatInput()); Sequence(world, NativeWorldCodec.Encode(a.World, a.Runtime.Process));
            Equal(random, a.Runtime.GameplayRandom.Capture()); Equal(presentation, a.Runtime.PresentationRandom.Capture());

            using var target = new HotseatPlayFixture(beforeSession: runtime => CopyHotseatInputWorld(a.Runtime, runtime), restoredInput: saved);
            var b = target.Shared;
            b.Runtime.GameplayRandom.Restore(random, RandomCheckpointCodec.DefaultReplayLimit);
            b.Runtime.PresentationRandom.Restore(presentation, RandomCheckpointCodec.DefaultReplayLimit);
            Equal(saved, b.Runtime.CaptureHotseatInput()); Sequence(world, NativeWorldCodec.Encode(b.World, b.Runtime.Process));
            Equal(0, target.Starts); Equal(0, target.Conceals); Equal(0, b.Views.Count); Equal(0, b.Saved.Count);
            // The enclosing trusted owner supplies authentication/binding, separately.
            b.Player = b.Runtime.Bind(b.FirstSeat, ControllerKind.Frontend);
            foreach (var f in new[] { source, target })
            {
                if (command is "none" or "idle")
                {
                    Equal(CommandStatus.Completed, f.Round().Status);
                    Equal(saved, f.Shared.Runtime.CaptureHotseatInput());
                    Equal(CommandStatus.Completed, f.Shared.Run(LocalGameplaySession.EndTurn).Status);
                }
                Equal(CommandStatus.Completed, f.Round().Status);
                Equal(2, f.Session.PendingHandoff!.Civilization);
                Throws<InvalidOperationException>(() => f.Shared.Runtime.CaptureHotseatInput());
                f.Handoff(); Equal(CommandStatus.Completed, f.Round().Status);
                Equal(2, f.Shared.Runtime.CaptureHotseatInput().AdmittedCivilization);
                Equal(CommandStatus.Completed, f.Shared.Run(LocalGameplaySession.EndTurn).Status);
                Equal(CommandStatus.Completed, f.Round().Status); Equal(1L, f.Session.CompletedRounds);
                Equal(2, f.Stops); Sequence(new[] { 2 }, f.Shared.Saved); f.Shared.Done();
            }
            Sequence(NativeWorldCodec.Encode(a.World, a.Runtime.Process), NativeWorldCodec.Encode(b.World, b.Runtime.Process));
            Equal(a.Runtime.GameplayRandom.Capture(), b.Runtime.GameplayRandom.Capture());
            Equal(a.Runtime.PresentationRandom.Capture(), b.Runtime.PresentationRandom.Capture());
            Equal(2, source.Starts); Equal(1, target.Starts);
            Equal(0, b.Views.Count);
        }
    }

    private static void HotseatInputAdmission()
    {
        using var f = new HotseatPlayFixture([]); var s = f.Shared;
        Throws<InvalidOperationException>(() => s.Runtime.CaptureHotseatInput());
        var first = f.Session.SubmitRound(s.FirstSeat);
        Throws<InvalidOperationException>(() => s.Runtime.CaptureHotseatInput());
        Equal(CommandStatus.Completed, f.Drive(first.Correlation.Command).Status);
        Throws<InvalidOperationException>(() => s.Runtime.CaptureHotseatInput());
        f.Handoff(); Equal(CommandStatus.Completed, f.Round().Status);
        var saved = s.Runtime.CaptureHotseatInput();
        var issued = s.Player.Submit(new(LocalGameplaySession.Revolution, new([])));
        Throws<InvalidOperationException>(() => s.Runtime.CaptureHotseatInput());
        var pending = s.Drive(issued.Correlation.Command); Equal(CommandStatus.AwaitingInteraction, pending.Status);
        Throws<InvalidOperationException>(() => s.Runtime.CaptureHotseatInput());
        Equal(true, s.Player.Reply(pending.Interaction!.Id, 1).Accepted);
        Throws<InvalidOperationException>(() => s.Runtime.CaptureHotseatInput());
        Equal(CommandStatus.Completed, s.Drive(issued.Correlation.Command).Status);
        Equal(true, s.Runtime.CaptureHotseatInput().InputHandled);
        foreach (var invalid in new[]
        {
            saved with { AdmittedCivilization = 2 },
            saved with { Round = saved.Round with { NextCivilization = 9 } },
            saved with { Round = saved.Round with { CompletedRounds = -1 } },
            saved with { Round = saved.Round with { Fallback = true } },
            saved with { Round = saved.Round with { Human = saved.Round.Human with { Observer = 2 } } }
        })
        {
            SessionRuntime? rejected = null;
            try
            {
                Throws<ArgumentException>(() => new HotseatPlayFixture([], beforeSession: runtime =>
                { rejected = runtime; CopyHotseatInputWorld(s.Runtime, runtime); }, restoredInput: invalid));
                Equal(false, rejected!.Active);
            }
            finally { rejected?.Dispose(); }
        }
        f.Session.Dispose(); Throws<InvalidOperationException>(() => s.Runtime.CaptureHotseatInput()); s.Done();
        using var owner = new HotseatOwnerFixture(); var game = owner.Start()!;
        PumpHotseatOwner(game, () => game.CanSave); var before = owner.Runtime.CaptureHotseatInput();
        game.BeginPasswordChange(); Throws<InvalidOperationException>(() => owner.Runtime.CaptureHotseatInput());
        game.AnswerPasswordChange(game.PendingPasswordChange!, false);
        Equal(before, owner.Runtime.CaptureHotseatInput());
    }
}
