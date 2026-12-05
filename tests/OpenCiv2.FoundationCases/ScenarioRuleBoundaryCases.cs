using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CommandUpdate CompleteScenarioEditorCommand(SinglePlayerGame game, CommandUpdate result)
    {
        for (int i = 0; i < 100 && !result.Status.Terminal(); ++i)
        {
            Equal(true, game.AdvanceOne());
            result = game.Player.Result(result.Correlation.Command)!;
            if (result.Interaction is { } interaction)
                Equal(true, game.Player.Reply(interaction.Id, interaction.Spec.Choices[0]).Accepted);
        }
        Equal(CommandStatus.Completed, result.Status);
        return result;
    }

    // M5-R02: remembered eligibility is not authority over a deleted/reused unit slot.
    private static void ScenarioRuleReplacedWorker()
    {
        foreach (bool foreign in new[] { false, true }) WithScenarioRuleIntegration((game, runtime, client, _) =>
        {
            using var recording = BeginFixtureNativeReplay(game);
            var unit = game.Player.OwnUnits().Records.Single(u => u.Type.Value == 0);
            var old = new UnitTarget(unit.Slot, unit.Token);
            RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(true)));
            Equal(null, game.Player.ObserveTerrainWorkChoices(old)!.Options.Single(o => o.Id == (int)UnitOrder.Fortress).Rejection);
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            CompleteScenarioEditorCommand(game, game.Editor.SubmitDestruction(DestructionDraft(game, unit.Position)));
            Equal(null, game.Player.ObserveTerrainWorkChoices(old));
            var draft = UnitEditorDraft(game, unit.Position);
            if (foreign) draft = draft with { Owner = new(0) };
            CompleteScenarioEditorCommand(game, game.Editor.SubmitUnitCreation(draft));
            var replacement = game.Editor.Inspect(unit.Position)!.Units.Single();
            Equal(old.Slot, replacement.Target.Slot);
            Equal(false, old.Token == replacement.Target.Token);
            Equal(null, game.Player.ObserveTerrainWorkChoices(old));
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture();
            CommandRequest Work(UnitTarget target) => new(SinglePlayerSession.Work,
                new([new("unit", new CommandValue.Unit(target)), new("job", new CommandValue.Integer((int)UnitOrder.Fortress))]));
            Equal("unit_not_available", DriveOwnedGame(game, game.Player, Work(old)).Code);
            if (foreign)
            {
                Equal(null, game.Player.ObserveTerrainWorkChoices(replacement.Target));
                Equal("unit_not_available", DriveOwnedGame(game, game.Player, Work(replacement.Target)).Code);
            }
            else Equal(null, game.Player.ObserveTerrainWorkChoices(replacement.Target)!.Options.Single(o => o.Id == (int)UnitOrder.Fortress).Rejection);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            Equal(random, runtime.GameplayRandom.Capture());
            WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, state) =>
            {
                SameNativeReplayWorld(runtime, state);
                Equal(null, restored.Game.Player.ObserveTerrainWorkChoices(old));
                Equal(foreign, restored.Game.Player.ObserveTerrainWorkChoices(replacement.Target) is null);
            });
            WithReplayedNativeScenario(recording.Capture(), (_, state) => SameNativeReplayWorld(runtime, state));
        });
    }

    // S03 direct feature editing does not acquire W04 player requirements.
    private static void ScenarioRuleEditorTerrainBypass() => WithScenarioRuleIntegration((game, runtime, client, _) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        var unit = game.Player.OwnUnits().Records.Single(u => u.Type.Value == 0);
        var target = new UnitTarget(unit.Slot, unit.Token);
        Equal("campaign.open", game.Player.ObserveTerrainWorkChoices(target)!.Options.Single(o => o.Id == (int)UnitOrder.Fortress).Rejection!.RuleIdentity);
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var tile = game.Editor.InspectTerrain(unit.Position)!;
        Equal(true, game.Editor.ApplyTerrain(new(TerrainWorldEditKind.Features, tile.Revision, unit.Position,
            Value: (int)EditorTerrainFeatures.Fortress)).Accepted);
        Equal(true, runtime.World.Map.TileAt(unit.Position).Features.HasFlag(MapFeatures.Fortification));
        Equal(false, runtime.World.ScenarioVariables.Read(0).Boolean);
        Equal((byte)0, runtime.World.Entities.Units.At(unit.Slot).MovesUsed);
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (_, state) => SameNativeReplayWorld(runtime, state));
        WithReplayedNativeScenario(recording.Capture(), (_, state) => SameNativeReplayWorld(runtime, state));
    });

    // A03 reads the same declared value after real scenario commands and cold restore.
    private static void ScenarioRuleAiTerrain() => WithScenarioRuleIntegration((game, runtime, client, _) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        var unit = game.Player.OwnUnits().Records.Single(u => u.Type.Value == 0);
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var tile = game.Editor.InspectTerrain(unit.Position)!;
        Equal(true, game.Editor.ApplyTerrain(new(TerrainWorldEditKind.Features, tile.Revision, unit.Position,
            Value: (int)EditorTerrainFeatures.Irrigation)).Accepted);
        void Check(SessionRuntime state, int expected)
        {
            var before = NativeWorldCodec.Encode(state.World, state.Process);
            var random = state.GameplayRandom.Capture();
            for (int i = 0; i < 3; ++i)
                Equal(expected, TerrainImprovementChoice.Choose(state.World, state.Process.Rules.Definitions, game.Player.Identity.Observer.Value, unit.Position));
            BytesEqual(before, NativeWorldCodec.Encode(state.World, state.Process));
            Equal(random, state.GameplayRandom.Capture());
        }
        Check(runtime, 0);
        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(true)));
        Check(runtime, 1);
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (_, state) => Check(state, 1));
        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(false)));
        Check(runtime, 0);
        WithReplayedNativeScenario(recording.Capture(), (_, state) => { SameNativeReplayWorld(runtime, state); Check(state, 0); });
    }, aiTerrain: true);
}
