using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static OwnedList<TribeRuleParameters> EditContinuationTribes(SessionRuntime runtime)
    {
        var rules = runtime.Process.Rules;
        // Imported signed values remain untouched in the editor while a nominal row changes.
        rules.Leaders[20].CityStyle = short.MinValue; rules.Leaders[20].Attack = sbyte.MinValue;
        rules.Leaders[19].CityStyle = short.MaxValue; rules.Leaders[19].Expand = sbyte.MaxValue;
        var editor = new TribeRuleEditor(runtime.World, rules);
        editor.SetFields(0, new(3, 2, 0, 1)); editor.RenameGovernment(0, "New anarchy"); editor.RenameCommodity(0, "Goods");
        for (int i = 0; i < 14; ++i) { editor.RenameTitle(i, "New title " + i); }
        editor.Apply();
        return TribeRuleState.Capture(rules);
    }
    private static void TribeRuleContinuationParameters()
    {
        var (process, _) = TribeEditorFixture(); var rules = process.Rules;
        var before = rules.Leaders.Select(l => l.Snapshot()).ToArray(); var definitions = rules.Definitions.Snapshot();
        Throws<ArgumentException>(() => TribeRuleState.Restore(rules, new([])));
        Sequence(before, rules.Leaders.Select(l => l.Snapshot()));
        var defaults = new OwnedList<TribeRuleParameters>(definitions.Tribes.Select(t => new TribeRuleParameters(t.CityStyle, t.Personality[0], t.Personality[1], t.Personality[2])));
        TribeRuleState.Restore(rules, defaults); Equal(null, TribeRuleState.CaptureChanges(rules));
        for (int raw = 0; raw < 256; ++raw)
        {
            var values = defaults.ToArray(); values[0] = new((short)(raw % 2 == 0 ? short.MinValue : short.MaxValue), unchecked((sbyte)raw), unchecked((sbyte)(255 - raw)), unchecked((sbyte)(raw + 128)));
            TribeRuleState.Restore(rules, new(values)); Equal(new(values), TribeRuleState.CaptureChanges(rules));
            Equal(before[0] with { CityStyle = values[0].CityStyle, Attack = values[0].Attack, Expand = values[0].Expansion, Civilize = values[0].Civilization }, rules.Leaders[0].Snapshot());
        }
        Equal(definitions, rules.Definitions.Snapshot());
    }
    private static void TribeRuleContinuationOrdinary()
    {
        foreach (bool custom in new[] { false, true })
        {
            using var source = new GeneratedOwnerFixture(4); source.Services = source.Services with { Bundle = custom ? CustomFortressBundle() : GameplayContent.Builtin };
            using var game = source.Start()!; OwnedCommand(game, SinglePlayerSession.Advance);
            var expected = EditContinuationTribes(source.Loaded!); var definitions = source.Loaded!.Process.Rules.Definitions.Snapshot();
            Equal(CoreSaveStatus.Success, game.SaveContinuation("tribes.oc2save", source.Storage));
            byte[] bytes = source.Files["tribes.oc2save"]; var saved = RuleContinuationCodec.Decode(bytes);
            Equal(true, bytes.AsSpan().StartsWith("OC2RULE3"u8)); Equal(expected, saved.Tribes); Equal(definitions, saved.Definitions);
            BytesEqual(bytes, RuleContinuationCodec.Encode(saved.Identity, saved.Bundle, saved.ClassicSave.ToArray(), saved.Definitions, saved.LiveIdentity, saved.UnitFlags, saved.Tribes));
            using var target = new LoadedOwnerFixture(); using var restored = LoadRuleCandidate(target, bytes);
            Equal(expected, TribeRuleState.Capture(target.Candidate!.Process.Rules));
            Equal(source.Loaded.Process.Rules.Leaders[20].Snapshot().Titles, target.Candidate.Process.Rules.Leaders[20].Snapshot().Titles);
            OwnedCommand(restored, SinglePlayerSession.Advance); OwnedCommand(restored, SinglePlayerSession.Advance);
            Equal(expected, TribeRuleState.Capture(target.Candidate.Process.Rules));
            Equal(CoreSaveStatus.Success, restored.SaveContinuation("again.oc2save", target.Source.Storage));
            Equal(expected, RuleContinuationCodec.Decode(target.Source.Files["again.oc2save"]).Tribes);
            RestoreControlOwner(restored, true, (native, runtime) =>
            {
                Equal(expected, TribeRuleState.Capture(runtime.Process.Rules));
                Equal(CoreSaveStatus.Success, native.SaveContinuation("native-again.oc2save", target.Source.Storage));
                Equal(expected, RuleContinuationCodec.Decode(target.Source.Files["native-again.oc2save"]).Tribes);
            });
            source.Files.Clear(); OwnedCommand(game, SinglePlayerSession.EndTurn); OwnedCommand(game, SinglePlayerSession.Advance);
            Equal(true, source.Files.Count > 0);
            foreach (var auto in source.Files) { Equal(true, auto.Key.EndsWith(".oc2save", StringComparison.Ordinal)); Equal(expected, RuleContinuationCodec.Decode(auto.Value).Tribes); }
            Equal(CoreSaveStatus.Success, restored.SaveClassic("plain.SAV", target.Source.Storage)); _ = ClassicFiles.DecodeStoredSave(target.Source.Files["plain.SAV"]);
        }
    }
    private static void TribeRuleContinuationScalarOnly()
    {
        using var source = new GeneratedOwnerFixture(4); using var game = source.Start()!; OwnedCommand(game, SinglePlayerSession.Advance);
        var rules = source.Loaded!.Process.Rules; var identity = GameRuleIdentityContent.Create(GameplayContent.Builtin, rules.Definitions);
        rules.Leaders[20].CityStyle = -123; rules.Leaders[20].Attack = -17;
        Equal(identity, GameRuleIdentityContent.Create(GameplayContent.Builtin, rules.Definitions));
        var expected = TribeRuleState.Capture(rules);
        source.Files.Clear(); OwnedCommand(game, SinglePlayerSession.EndTurn); OwnedCommand(game, SinglePlayerSession.Advance);
        Equal(true, source.Files.Count > 0);
        foreach (var auto in source.Files)
        {
            Equal(true, auto.Key.EndsWith(".oc2save", StringComparison.Ordinal)); var saved = RuleContinuationCodec.Decode(auto.Value);
            Equal(identity, saved.Identity); Equal(identity, saved.LiveIdentity); Equal(expected, saved.Tribes); Equal(rules.Definitions.Snapshot(), saved.Definitions);
        }
    }
    private static void TribeRuleContinuationScenario()
    {
        using var source = new LoadedOwnerFixture(); using var game = StartNativeOwner(source, NativeOwnerSelection(source, []));
        OwnedCommand(game, SinglePlayerSession.Advance); var expected = EditContinuationTribes(source.Candidate!);
        var flags = UnitEditorRetainedFlags(); RuleCompatibility.RestoreUnitFlags(source.Candidate!.Process.Rules.Definitions, flags);
        Equal(CoreSaveStatus.Success, game.SaveContinuation("tribes.oc2save", source.Source.Storage));
        var bytes = source.Source.Files["tribes.oc2save"]; var saved = ScenarioContinuationCodec.Decode(bytes);
        Equal(true, bytes.AsSpan().StartsWith("OC2SCN04"u8)); Equal(true, ScenarioContinuationCodec.Recognizes(bytes)); Equal(expected, saved.Tribes); Equal(flags, saved.UnitFlags);
        BytesEqual(bytes, ScenarioContinuationCodec.Encode(saved.Identity, saved.Content, saved.ScenarioId, saved.Events, saved.ClassicWorld.ToArray(), saved.Definitions, saved.LiveIdentity, saved.UnitFlags, saved.Tribes));
        var invalid = bytes.ToArray(); invalid[7] = (byte)'3';
        Throws<InvalidDataException>(() => ScenarioContinuationCodec.Decode(NativeRecordSeal(invalid[..^32])));
        int lengthOffset = bytes.Length - 32 - saved.ClassicWorld.Count - 4 - 105 - 4;
        invalid = bytes.ToArray(); BinaryPrimitives.WriteInt32LittleEndian(invalid.AsSpan(lengthOffset, 4), 104);
        Throws<InvalidDataException>(() => ScenarioContinuationCodec.Decode(NativeRecordSeal(invalid[..^32])));
        Throws<InvalidDataException>(() => ScenarioContinuationCodec.Encode(saved.Identity, saved.Content, saved.ScenarioId, saved.Events, saved.ClassicWorld.ToArray(), tribes: saved.Tribes));
        using var target = new LoadedOwnerFixture(); using var restored = ResumeNativeOwner(target, bytes, []);
        Equal(expected, TribeRuleState.Capture(target.Candidate!.Process.Rules)); Equal(flags, RuleCompatibility.CaptureUnitFlags(target.Candidate.Process.Rules.Definitions));
        OwnedCommand(restored, SinglePlayerSession.Advance); OwnedCommand(restored, SinglePlayerSession.Advance);
        RestoreControlOwner(restored, false, (_, runtime) => Equal(expected, TribeRuleState.Capture(runtime.Process.Rules)));
        Equal(CoreSaveStatus.Success, restored.SaveContinuation("again.oc2save", target.Source.Storage));
        Equal(expected, ScenarioContinuationCodec.Decode(target.Source.Files["again.oc2save"]).Tribes);
    }
    private static void TribeRuleContinuationHotseat()
    {
        using var source = new HotseatOwnerFixture(); source.Options.Options = (_, _) => new(0, new(DoubleMovement: true));
        var game = source.Start()!; PumpHotseatOwner(game, () => game.CanSave);
        var expected = EditContinuationTribes(source.Runtime);
        game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        byte[] bytes = source.Shared.Files["Hotseat-Le_Auto.oc2save"]; Equal(expected, RuleContinuationCodec.Decode(bytes).Tribes);
        using var target = new LoadedOwnerFixture(); using var restored = LoadHotseatRuleCandidate(target, bytes);
        Equal(expected, TribeRuleState.Capture(target.Candidate!.Process.Rules));
        PumpHotseatOwner(restored, () => restored.CanSave); Equal(expected, TribeRuleState.Capture(target.Candidate.Process.Rules));
        Equal(true, target.Candidate.Process.Rules.DoubleMovementApplied);
    }
    private static void TribeRuleContinuationNativeHotseat()
    {
        using var source = new HotseatScenarioFixture(protect: false); var game = StartNativeHotseat(source, NativeHotseatSelection(source, [])).Game!;
        PumpHotseatOwner(game, () => game.CanSave); var expected = EditContinuationTribes(source.Runtime);
        int first = game.Player!.Identity.Observer.Value;
        game.Player.Submit(new(LocalGameplaySession.EndTurn, new([]))); PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value != first);
        var bytes = source.Load.Input.Source.Files.First(p => p.Key.EndsWith("_Auto.oc2save", StringComparison.Ordinal)).Value;
        var saved = ScenarioContinuationCodec.Decode(bytes); Equal(expected, saved.Tribes);
        using var target = new LoadedOwnerFixture(); var result = HotseatGame.LoadScenarioContinuation(new(996), new(123, 456),
            PreferenceFiles.Capture(target.Source.Entry.Runtime.Process), "C:\\native\\resume.oc2save", bytes,
            new(target.Services, new(() => { }, _ => { }, () => { }, () => { }, () => { }, () => { })), _ => { }, _ => { });
        Equal(CoreLoadStatus.Success, result.Status); using var restored = result.Game!;
        Equal(expected, TribeRuleState.Capture(target.Candidate!.Process.Rules)); PumpHotseatOwner(restored, () => restored.CanSave);
        Equal(expected, TribeRuleState.Capture(target.Candidate.Process.Rules));
    }
    private static void TribeRuleContinuationAdmission()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!; OwnedCommand(game, SinglePlayerSession.Advance);
        EditContinuationTribes(source.Loaded!); game.SaveContinuation("tribes.oc2save", source.Storage);
        var bytes = source.Files["tribes.oc2save"]; var saved = RuleContinuationCodec.Decode(bytes);
        Throws<InvalidDataException>(() => RuleContinuationCodec.Encode(saved.Identity, saved.Bundle, saved.ClassicSave.ToArray(), tribes: saved.Tribes));
        Throws<InvalidDataException>(() => RuleContinuationCodec.Encode(saved.Identity, saved.Bundle, saved.ClassicSave.ToArray(), saved.Definitions, saved.LiveIdentity, tribes: new([])));
        // The added block is exactly 21 signed16/signed8 parameter rows, before the save block.
        int lengthOffset = bytes.Length - 32 - saved.ClassicSave.Count - 4 - 105 - 4;
        Equal(105, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(lengthOffset, 4)));
        foreach (int length in new[] { 0, 104, 106, int.MaxValue })
        {
            var invalid = bytes.ToArray(); BinaryPrimitives.WriteInt32LittleEndian(invalid.AsSpan(lengthOffset, 4), length);
            Throws<InvalidDataException>(() => RuleContinuationCodec.Decode(NativeRecordSeal(invalid[..^32])));
        }
        var wrongVersion = bytes.ToArray(); wrongVersion[7] = (byte)'2';
        Throws<InvalidDataException>(() => RuleContinuationCodec.Decode(NativeRecordSeal(wrongVersion[..^32])));
        var corrupt = bytes.ToArray(); corrupt[lengthOffset + 4] ^= 1;
        Throws<InvalidDataException>(() => RuleContinuationCodec.Decode(corrupt));
        Throws<InvalidDataException>(() => RuleContinuationCodec.Decode(bytes[..^1]));
        var legacy = RuleContinuationCodec.Encode(saved.Identity, saved.Bundle, saved.ClassicSave.ToArray(), saved.Definitions, saved.LiveIdentity);
        Equal(true, legacy.AsSpan().StartsWith("OC2RULE2"u8)); Equal(null, RuleContinuationCodec.Decode(legacy).Tribes);
        using var target = new LoadedOwnerFixture(); var before = SinglePlayerSnapshot.Capture(target.Active.Player); int loads = target.Source.ContentLoads;
        Throws<InvalidDataException>(() => LoadRuleCandidate(target, corrupt)); Equal(loads, target.Source.ContentLoads); Equal(before, SinglePlayerSnapshot.Capture(target.Active.Player));
    }
}
