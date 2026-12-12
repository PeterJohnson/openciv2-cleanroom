using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void EditContinuationRules(SinglePlayerGame game)
    {
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var port = game.AdvanceRuleEditor(new(new RuleExportStorage { FailWrite = true }));
        Equal(true, RuleHostApply(port, AdvanceRuleEditKind.Begin).Receipt.Accepted);
        Equal(true, RuleHostApply(port, AdvanceRuleEditKind.Rename, 0, name: "Saved 世界").Receipt.Accepted);
        Equal(true, RuleHostApply(port, AdvanceRuleEditKind.Fields, 0,
            port.Inspect()!.Rows[0].Fields with { First = -2, Second = -1, AiValue = -17 }).Receipt.Accepted);
        var result = RuleHostApply(port, AdvanceRuleEditKind.Finish);
        Equal(true, result.Receipt.Accepted); Equal(false, result.Exported);
    }

    // Native capsules must preserve S04's live Enabled flag even when F03 would recompute it.
    private static void LiveRuleContinuationOrdinary()
    {
        foreach (bool custom in new[] { false, true })
        {
            using var source = new GeneratedOwnerFixture(4);
            var bundle = custom ? CustomFortressBundle() : GameplayContent.Builtin;
            source.Services = source.Services with { Bundle = bundle };
            using var game = source.Start()!; OwnedCommand(game, SinglePlayerSession.Advance);
            EditContinuationRules(game);
            var definitions = source.Loaded!.Process.Rules.Definitions.Snapshot();
            Equal(true, definitions.Advances[0].Enabled);
            Equal(CoreSaveStatus.Success, game.SaveContinuation("edited.oc2save", source.Storage));
            var bytes = source.Files["edited.oc2save"]; Equal(true, bytes.AsSpan().StartsWith("OC2RULE2"u8));
            var capsule = RuleContinuationCodec.Decode(bytes);
            Equal(game.RuleIdentity, capsule.Identity); Equal(definitions, capsule.Definitions);
            Equal(GameRuleIdentityContent.Create(bundle, source.Loaded.Process.Rules.Definitions), capsule.LiveIdentity);
            BytesEqual(bytes, RuleContinuationCodec.Encode(capsule.Identity, capsule.Bundle, capsule.ClassicSave.ToArray(), capsule.Definitions, capsule.LiveIdentity));
            using var target = new LoadedOwnerFixture();
            // Valid but different external rules cannot override the captured table.
            var input = target.Source.Entry.Input; var rows = input.Definitions.Advances.ToArray();
            rows[0] = rows[0] with { AiValue = 77 };
            target.Source.Entry.Input = input with { Definitions = input.Definitions with { Advances = new(rows) } };
            using var restored = LoadRuleCandidate(target, bytes);
            Equal(game.RuleIdentity, restored.RuleIdentity); Equal(definitions, target.Candidate!.Process.Rules.Definitions.Snapshot());
            OwnedCommand(restored, SinglePlayerSession.Advance);
            Equal(definitions, target.Candidate.Process.Rules.Definitions.Snapshot());
            Equal(CoreSaveStatus.Success, restored.SaveContinuation("again.oc2save", target.Source.Storage));
            Equal(definitions, RuleContinuationCodec.Decode(target.Source.Files["again.oc2save"]).Definitions);
            // Native owner capture requires the first actual human-input boundary after F06 completion.
            Equal(CommandStatus.Completed, OwnedCommand(restored, SinglePlayerSession.Advance).Status);
            RestoreControlOwner(restored, true, (native, _) =>
            {
                Equal(CoreSaveStatus.Success, native.SaveContinuation("native-again.oc2save", target.Source.Storage));
                Equal(definitions, RuleContinuationCodec.Decode(target.Source.Files["native-again.oc2save"]).Definitions);
            });
            // Autosaves after resumption must still carry edited rules even in builtin mode.
            Equal(CommandStatus.Completed, OwnedCommand(restored, SinglePlayerSession.EndTurn).Status);
            Equal(CommandStatus.Completed, OwnedCommand(restored, SinglePlayerSession.Advance).Status);
            var autos = target.Source.Files.Where(p => p.Key.EndsWith(".oc2save", StringComparison.Ordinal) && p.Key != "again.oc2save" && p.Key != "native-again.oc2save").ToArray();
            Equal(true, autos.Length > 0);
            foreach (var auto in autos) { Equal(definitions, RuleContinuationCodec.Decode(auto.Value).Definitions); }
            // Explicit classic export remains an ordinary F06 image.
            Equal(CoreSaveStatus.Success, restored.SaveClassic("recovery.SAV", target.Source.Storage));
            _ = ClassicFiles.DecodeStoredSave(target.Source.Files["recovery.SAV"]);
            source.Files.Clear(); OwnedCommand(game, SinglePlayerSession.EndTurn); OwnedCommand(game, SinglePlayerSession.Advance);
            Equal(true, source.Files.Count > 0);
            foreach (var auto in source.Files.Values) { Equal(definitions, RuleContinuationCodec.Decode(auto).Definitions); }
        }
    }

    private static void LiveRuleContinuationScenario()
    {
        using var source = new LoadedOwnerFixture();
        using var game = StartNativeOwner(source, NativeOwnerSelection(source, []));
        OwnedCommand(game, SinglePlayerSession.Advance); EditContinuationRules(game);
        var definitions = source.Candidate!.Process.Rules.Definitions.Snapshot();
        Equal(CoreSaveStatus.Success, game.SaveContinuation("edited.oc2save", source.Source.Storage));
        var bytes = source.Source.Files["edited.oc2save"]; Equal(true, bytes.AsSpan().StartsWith("OC2SCN03"u8));
        Equal(true, ScenarioContinuationCodec.Recognizes(bytes));
        var capsule = ScenarioContinuationCodec.Decode(bytes);
        Equal(definitions, capsule.Definitions); Equal(game.RuleIdentity, capsule.Identity);
        BytesEqual(bytes, ScenarioContinuationCodec.Encode(capsule.Identity, capsule.Content, capsule.ScenarioId, capsule.Events,
            capsule.ClassicWorld.ToArray(), capsule.Definitions, capsule.LiveIdentity));
        using var target = new LoadedOwnerFixture(); using var restored = ResumeNativeOwner(target, bytes, []);
        Equal(definitions, target.Candidate!.Process.Rules.Definitions.Snapshot());
        OwnedCommand(restored, SinglePlayerSession.Advance);
        Equal(definitions, target.Candidate.Process.Rules.Definitions.Snapshot());
        Equal(CoreSaveStatus.Success, restored.SaveContinuation("again.oc2save", target.Source.Storage));
        Equal(definitions, ScenarioContinuationCodec.Decode(target.Source.Files["again.oc2save"]).Definitions);
        Equal(capsule.Events, ScenarioContinuationCodec.Decode(target.Source.Files["again.oc2save"]).Events);
    }

    private static void LiveRuleContinuationHotseat()
    {
        foreach (bool doubled in new[] { false, true })
        {
            using var source = new HotseatOwnerFixture();
            source.Services = source.Services with { Bundle = CustomFortressBundle() };
            source.Options.Options = (_, _) => new(0, new(DoubleMovement: doubled));
            var game = source.Start()!; PumpHotseatOwner(game, () => game.CanSave);
            var rules = source.Runtime.Process.Rules.Definitions;
            // The rule mutation owner is tested separately; this exercises the saved hotseat table profile.
            rules.Advances[0] = rules.Advances[0] with { AiValue = -19 };
            var definitions = rules.Snapshot();
            game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
            var capsule = RuleContinuationCodec.Decode(source.Shared.Files["Hotseat-Le_Auto.oc2save"]);
            Equal(definitions, capsule.Definitions);
            using var target = new LoadedOwnerFixture(); using var restored = LoadHotseatRuleCandidate(target, source.Shared.Files["Hotseat-Le_Auto.oc2save"]);
            Equal(definitions, target.Candidate!.Process.Rules.Definitions.Snapshot());
            PumpHotseatOwner(restored, () => restored.CanSave);
            Equal(definitions, target.Candidate.Process.Rules.Definitions.Snapshot());
            Equal(doubled, target.Candidate.Process.Rules.DoubleMovementApplied);
            foreach (var auto in target.Source.Files.Where(p => p.Key.EndsWith(".oc2save", StringComparison.Ordinal)))
            { Equal(definitions, RuleContinuationCodec.Decode(auto.Value).Definitions); }
        }
    }

    private static void LiveRuleContinuationAdmission()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        OwnedCommand(game, SinglePlayerSession.Advance); EditContinuationRules(game);
        game.SaveContinuation("edited.oc2save", source.Storage);
        var capsule = RuleContinuationCodec.Decode(source.Files["edited.oc2save"]);
        Throws<InvalidDataException>(() => RuleContinuationCodec.Encode(capsule.Identity, capsule.Bundle,
            capsule.ClassicSave.ToArray(), capsule.Definitions));
        Throws<InvalidDataException>(() => RuleContinuationCodec.Encode(capsule.Identity, capsule.Bundle,
            capsule.ClassicSave.ToArray(), capsule.Definitions, capsule.Identity));
        var rows = capsule.Definitions!.Advances.ToArray(); rows[0] = rows[0] with { AiValue = 1 };
        Throws<InvalidDataException>(() => RuleContinuationCodec.Encode(capsule.Identity, capsule.Bundle,
            capsule.ClassicSave.ToArray(), capsule.Definitions with { Advances = new(rows) }, capsule.LiveIdentity));
        var changed = (byte[])source.Files["edited.oc2save"].Clone(); changed[7] = (byte)'1';
        Throws<InvalidDataException>(() => RuleContinuationCodec.Decode(NativeRecordSeal(changed[..^32])));
        // Definition carriers reject incomplete publication without altering the target.
        var before = source.Loaded!.Process.Rules.Definitions.Snapshot();
        Throws<ArgumentException>(() => source.Loaded.Process.Rules.Definitions.Restore(before with { Orders = new([]) }));
        Equal(before, source.Loaded.Process.Rules.Definitions.Snapshot());
    }

    private static void LiveRuleContinuationReplay()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance); EditContinuationRules(game);
        game.SaveContinuation("edited.oc2save", source.Storage);
        OwnedCommand(game, SinglePlayerSession.EndTurn); OwnedCommand(game, SinglePlayerSession.Advance);
        var tape = RoundTripOwnerTape(recording.Capture());
        using var target = new GeneratedOwnerFixture(); using var replayed = target.Start(999)!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Storage);
        SameNativeReplayWorld(source.Loaded!, target.Loaded!);
        BytesEqual(source.Files["edited.oc2save"], target.Files["edited.oc2save"]);
    }

    private sealed class CapsuleCalculationCompiler : IRuleHookCompiler, IRuleCalculationCompiler
    {
        private readonly CalculationTestCompiler calculations = new();
        public string Identity => calculations.Identity;
        public string Profile => RuleHookApi.NumericProfile;
        public string CalculationProfile => calculations.CalculationProfile;
        public IRuleHookProgram Compile(RuleHookSignature signature, string source) => throw new InvalidOperationException("No numeric hooks selected");
        public IRuleCalculationProgram CompileCalculation(RuleCalculationSignature signature, string source) => calculations.CompileCalculation(signature, source);
    }

    private static void LiveRuleContinuationProviders()
    {
        foreach (bool calculation in new[] { false, true })
        {
            IRuleHookCompiler compiler = calculation ? new CapsuleCalculationCompiler() : new HookTestCompiler();
            using var source = new GeneratedOwnerFixture();
            var bundle = calculation ? CalculationBundle(RuleCalculationSite.BuildingUpkeep, UpkeepFormula).Load() : HookBundle().Load();
            source.Services = source.Services with { Bundle = bundle, RuleHooks = compiler };
            using var game = source.Start()!; OwnedCommand(game, SinglePlayerSession.Advance); EditContinuationRules(game);
            game.SaveContinuation("hooks.oc2save", source.Storage);
            var bytes = source.Files["hooks.oc2save"]; var saved = RuleContinuationCodec.Decode(bytes);
            using var target = new LoadedOwnerFixture(); target.Services = target.Services with { RuleHooks = compiler };
            using var restored = LoadRuleCandidate(target, bytes);
            Equal(saved.LiveIdentity, GameRuleIdentityContent.Create(bundle, target.Candidate!.Process.Rules.Definitions));
            OwnedCommand(restored, SinglePlayerSession.Advance);
            using var missing = new LoadedOwnerFixture();
            Throws<ContentException>(() => LoadRuleCandidate(missing, bytes));
            if (calculation) { continue; }
            using var changed = new LoadedOwnerFixture(); changed.Services = changed.Services with { RuleHooks = new ChangedHookProvider(compiler) };
            var before = SinglePlayerSnapshot.Capture(changed.Active.Player); int loads = changed.Source.ContentLoads;
            Throws<InvalidDataException>(() => LoadRuleCandidate(changed, bytes));
            Equal(loads, changed.Source.ContentLoads); Equal(before, SinglePlayerSnapshot.Capture(changed.Active.Player));
        }
    }
}
