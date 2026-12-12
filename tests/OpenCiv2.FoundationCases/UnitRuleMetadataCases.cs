using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static RuleInput InputWithUnitFlags(RuleInput input)
    {
        var source = new ClassicTextInput();
        source.Files["scenario/RULES.TXT"] = "@UNITS\nTest,nil,0,1,0,1,1,1,1,1,0,0,nil,1000000000000001\n\n";
        using var reader = source.Reader(); Equal(true, reader.Open("rules", ByteText("UNITS")));
        var loader = new RuleLoader(reader, TextCase.Ascii); loader.Units();
        return RuleCompatibility.PreserveUnitFlags(loader.Snapshot(), input with { });
    }
    private static OwnedList<uint> ZeroUnitFlags() => new(new uint[RuleLimits.UnitTypes]);

    // S04 full flag retention stays outside gameplay definitions and follows table lifetimes.
    private static void UnitRuleMetadataLifetime()
    {
        var input = InputWithUnitFlags(new() { Definitions = EditableUnits().Snapshot() });
        var copied = RuleCompatibility.PreserveUnitFlags(input, input with { });
        Equal(0x8000U, RuleCompatibility.RetainedUnitFlags(copied, 0));
        var state = new RuleState(); state.Definitions.Restore(copied.Definitions);
        RuleCompatibility.InstallUnitFlags(state.Definitions, copied);
        var before = state.Definitions.Snapshot(); var metadata = RuleCompatibility.CaptureUnitFlags(state.Definitions)!;
        var editor = new ClassicUnitRuleEditor(state.Definitions, new());
        Equal(0x8001U, editor.Rows[0].Flags); editor.Abilities(0, 0, state.Definitions.Units[0].Abilities);
        editor.Cancel(); Equal(metadata, RuleCompatibility.CaptureUnitFlags(state.Definitions));
        editor = new(state.Definitions, new()); editor.Abilities(0, 0, state.Definitions.Units[0].Abilities); editor.Apply(() => { });
        Equal(before, state.Definitions.Snapshot()); Equal(ZeroUnitFlags(), RuleCompatibility.CaptureUnitFlags(state.Definitions));
        Equal(0x8000U, metadata[0]); Equal(0x8000U, RuleCompatibility.RetainedUnitFlags(input, 0));
        Equal(1U, new ClassicUnitRuleEditor(state.Definitions, new()).Rows[0].Flags);
        var old = state.Definitions; state.SwapContents(new()); Equal(null, RuleCompatibility.CaptureUnitFlags(state.Definitions));
        Equal(ZeroUnitFlags(), RuleCompatibility.CaptureUnitFlags(old));
        using var runtime = new SessionRuntime(new ProcessContext(), new(1700));
        RuleCompatibility.RestoreUnitFlags(runtime.Process.Rules.Definitions, metadata);
        runtime.PrepareNewGame(); Equal(null, RuleCompatibility.CaptureUnitFlags(runtime.Process.Rules.Definitions));
        var invalid = new OwnedList<uint>(Enumerable.Repeat(1U, 62));
        Throws<ArgumentException>(() => RuleCompatibility.RestoreUnitFlags(old, invalid)); Equal(ZeroUnitFlags(), RuleCompatibility.CaptureUnitFlags(old));
        Throws<ArgumentException>(() => RuleCompatibility.ApplyUnitFlags(old, new([0U]))); Equal(ZeroUnitFlags(), RuleCompatibility.CaptureUnitFlags(old));
        RuleCompatibility.ApplyUnitFlags(state.Definitions, ZeroUnitFlags()); Equal(null, RuleCompatibility.CaptureUnitFlags(state.Definitions));
    }

    private static void UnitRuleMetadataNativeCodec()
    {
        foreach (bool scenario in new[] { false, true })
        {
            var process = new ProcessContext(); process.Rules.Definitions.Restore(EditableUnits().Snapshot());
            if (scenario) { process.Rules.Definitions.Behaviors = process.Rules.Definitions.Behaviors with { Scenario = new(1, new([new("campaign.phase", new(Integer: 0))])) }; }
            byte[] legacy = NativeProcessCodec.Encode(process);
            Equal(true, legacy.AsSpan().StartsWith(scenario ? "OC2PRC02"u8 : "OC2PRC01"u8));
            foreach (var flags in new[] { UnitEditorRetainedFlags(), ZeroUnitFlags() })
            {
                RuleCompatibility.RestoreUnitFlags(process.Rules.Definitions, flags);
                byte[] bytes = NativeProcessCodec.Encode(process);
                Equal(true, bytes.AsSpan().StartsWith(scenario ? "OC2PRC04"u8 : "OC2PRC03"u8));
                var restored = NativeProcessCodec.Decode(bytes);
                Equal(process.Rules.Definitions.Snapshot(), restored.Rules.Definitions.Snapshot());
                Equal(flags, RuleCompatibility.CaptureUnitFlags(restored.Rules.Definitions)); BytesEqual(bytes, NativeProcessCodec.Encode(restored));
                byte[] definitions = NativeProcessCodec.EncodeDefinitions(process.Rules.Definitions.Snapshot(), flags);
                var saved = NativeProcessCodec.DecodeDefinitionState(definitions);
                Equal(flags, saved.UnitFlags); Equal(process.Rules.Definitions.Snapshot(), saved.Definitions);
                Throws<InvalidDataException>(() => NativeProcessCodec.DecodeDefinitions(definitions));
                byte[] invalid = bytes.ToArray(); invalid[invalid.Length - 32 - 62 * 4] |= 1;
                SHA256.HashData(invalid.AsSpan(0, invalid.Length - 32)).CopyTo(invalid.AsSpan(invalid.Length - 32));
                Throws<InvalidDataException>(() => NativeProcessCodec.Decode(invalid));
                byte[] truncated = [.. bytes.AsSpan(0, bytes.Length - 33), .. new byte[32]];
                SHA256.HashData(truncated.AsSpan(0, truncated.Length - 32)).CopyTo(truncated.AsSpan(truncated.Length - 32));
                Throws<InvalidDataException>(() => NativeProcessCodec.Decode(truncated));
            }
            RuleCompatibility.RestoreUnitFlags(process.Rules.Definitions, null); BytesEqual(legacy, NativeProcessCodec.Encode(process));
            Equal(null, RuleCompatibility.CaptureUnitFlags(NativeProcessCodec.Decode(legacy).Rules.Definitions));
        }
    }

    private static void UnitRuleMetadataOrdinaryContinuation()
    {
        using var source = new GeneratedOwnerFixture(4);
        source.Entry.Input = InputWithUnitFlags(source.Entry.Input);
        using var game = source.Start()!; OwnedCommand(game, SinglePlayerSession.Advance);
        var rules = source.Loaded!.Process.Rules.Definitions;
        Equal(0x8000U, RuleCompatibility.CaptureUnitFlags(rules)![0]); // Binding clones and installation preserve the input.
        var initialIdentity = GameRuleIdentityContent.Create(GameplayContent.Builtin, rules);
        RuleCompatibility.ApplyUnitFlags(rules, ZeroUnitFlags());
        Equal(initialIdentity, GameRuleIdentityContent.Create(GameplayContent.Builtin, rules)); // Metadata-only drift.
        Equal(CoreSaveStatus.Success, game.SaveContinuation("flags.oc2save", source.Storage));
        var bytes = source.Files["flags.oc2save"]; var saved = RuleContinuationCodec.Decode(bytes);
        Equal(true, saved.Definitions is not null); Equal(ZeroUnitFlags(), saved.UnitFlags); Equal(saved.Identity, saved.LiveIdentity);
        BytesEqual(bytes, RuleContinuationCodec.Encode(saved.Identity, saved.Bundle, saved.ClassicSave.ToArray(), saved.Definitions, saved.LiveIdentity, saved.UnitFlags));
        using var target = new LoadedOwnerFixture(); target.Source.Entry.Input = InputWithUnitFlags(target.Source.Entry.Input);
        using var restored = LoadRuleCandidate(target, bytes);
        Equal(ZeroUnitFlags(), RuleCompatibility.CaptureUnitFlags(target.Candidate!.Process.Rules.Definitions));
        OwnedCommand(restored, SinglePlayerSession.Advance); OwnedCommand(restored, SinglePlayerSession.Advance);
        RestoreControlOwner(restored, true, (_, runtime) => Equal(ZeroUnitFlags(), RuleCompatibility.CaptureUnitFlags(runtime.Process.Rules.Definitions)));
        Equal(CoreSaveStatus.Success, restored.SaveContinuation("again.oc2save", target.Source.Storage));
        Equal(ZeroUnitFlags(), RuleContinuationCodec.Decode(target.Source.Files["again.oc2save"]).UnitFlags);
        source.Files.Clear(); OwnedCommand(game, SinglePlayerSession.EndTurn); OwnedCommand(game, SinglePlayerSession.Advance);
        Equal(true, source.Files.Count > 0);
        foreach (var file in source.Files)
        { Equal(true, file.Key.EndsWith(".oc2save", StringComparison.Ordinal)); Equal(ZeroUnitFlags(), RuleContinuationCodec.Decode(file.Value).UnitFlags); }
        Equal(CoreSaveStatus.Success, game.SaveClassic("explicit.SAV", source.Storage)); _ = ClassicFiles.DecodeStoredSave(source.Files["explicit.SAV"]);
    }

    private static void UnitRuleMetadataScenarioContinuation()
    {
        using var source = new LoadedOwnerFixture(); using var game = StartNativeOwner(source, NativeOwnerSelection(source, []));
        OwnedCommand(game, SinglePlayerSession.Advance);
        var rules = source.Candidate!.Process.Rules.Definitions; var flags = UnitEditorRetainedFlags();
        RuleCompatibility.RestoreUnitFlags(rules, flags);
        Equal(CoreSaveStatus.Success, game.SaveContinuation("flags.oc2save", source.Source.Storage));
        var bytes = source.Source.Files["flags.oc2save"]; var saved = ScenarioContinuationCodec.Decode(bytes);
        Equal(flags, saved.UnitFlags); Equal(saved.Identity, saved.LiveIdentity);
        BytesEqual(bytes, ScenarioContinuationCodec.Encode(saved.Identity, saved.Content, saved.ScenarioId, saved.Events,
            saved.ClassicWorld.ToArray(), saved.Definitions, saved.LiveIdentity, saved.UnitFlags));
        using var target = new LoadedOwnerFixture(); using var restored = ResumeNativeOwner(target, bytes, []);
        Equal(flags, RuleCompatibility.CaptureUnitFlags(target.Candidate!.Process.Rules.Definitions));
        OwnedCommand(restored, SinglePlayerSession.Advance); OwnedCommand(restored, SinglePlayerSession.Advance);
        RestoreControlOwner(restored, false, (_, runtime) => Equal(flags, RuleCompatibility.CaptureUnitFlags(runtime.Process.Rules.Definitions)));
        Equal(CoreSaveStatus.Success, restored.SaveContinuation("again.oc2save", target.Source.Storage));
        Equal(flags, ScenarioContinuationCodec.Decode(target.Source.Files["again.oc2save"]).UnitFlags);
    }

    private static void UnitRuleMetadataHotseatContinuation()
    {
        using var source = new HotseatOwnerFixture(); source.Shared.Entry.Input = InputWithUnitFlags(source.Shared.Entry.Input);
        source.Options.Options = (_, _) => new(0, new(DoubleMovement: true));
        var game = source.Start()!; PumpHotseatOwner(game, () => game.CanSave);
        var rules = source.Runtime.Process.Rules.Definitions; Equal(0x8000U, RuleCompatibility.CaptureUnitFlags(rules)![0]);
        RuleCompatibility.ApplyUnitFlags(rules, ZeroUnitFlags()); var definitions = rules.Snapshot();
        game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        byte[] bytes = source.Shared.Files["Hotseat-Le_Auto.oc2save"]; Equal(ZeroUnitFlags(), RuleContinuationCodec.Decode(bytes).UnitFlags);
        using var target = new LoadedOwnerFixture(); target.Source.Entry.Input = InputWithUnitFlags(target.Source.Entry.Input);
        using var restored = LoadHotseatRuleCandidate(target, bytes);
        Equal(ZeroUnitFlags(), RuleCompatibility.CaptureUnitFlags(target.Candidate!.Process.Rules.Definitions));
        Equal(definitions, target.Candidate.Process.Rules.Definitions.Snapshot());
        PumpHotseatOwner(restored, () => restored.CanSave); Equal(definitions, target.Candidate.Process.Rules.Definitions.Snapshot());
    }

    private static void UnitRuleMetadataReplay()
    {
        using var source = new GeneratedOwnerFixture(); source.Entry.Input = InputWithUnitFlags(source.Entry.Input);
        using var game = source.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance); game.SaveContinuation("flags.oc2save", source.Storage);
        OwnedCommand(game, SinglePlayerSession.EndTurn); OwnedCommand(game, SinglePlayerSession.Advance);
        var tape = RoundTripOwnerTape(recording.Capture());
        using var target = new GeneratedOwnerFixture(); target.Entry.Input = InputWithUnitFlags(target.Entry.Input);
        using var replayed = target.Start(999)!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Storage);
        SameNativeReplayWorld(source.Loaded!, target.Loaded!); BytesEqual(source.Files["flags.oc2save"], target.Files["flags.oc2save"]);
        using var missing = new GeneratedOwnerFixture(); using var wrong = missing.Start(999)!;
        Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape, wrong, ReplayOwnerInitialization, _ => missing.Storage));
    }
}
