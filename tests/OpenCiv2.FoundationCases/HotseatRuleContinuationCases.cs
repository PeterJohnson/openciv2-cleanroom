using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static HotseatGame LoadHotseatRuleCandidate(LoadedOwnerFixture fixture, byte[] bytes)
    {
        var result = HotseatGame.LoadContinuation(new(989), new(123, 456),
            PreferenceFiles.Capture(fixture.Source.Entry.Runtime.Process), "C:\\saves\\resume.oc2save", bytes,
            new(fixture.Services, new(() => { }, _ => { }, () => { }, () => { }, () => { }, () => { })));
        Equal(CoreLoadStatus.Success, result.Status);
        return result.Game!;
    }

    // F04 §9 / N01 §13 / N04 §2: actual custom-rule HOT autosaves and F06 resume.
    // These are rule-bound classic continuations, distinct from exact native owner saves.
    private static void HotseatRuleAutosaveResume()
    {
        foreach (bool doubled in new[] { false, true })
        {
            using var source = new HotseatOwnerFixture();
            var bundle = CustomFortressBundle(); source.Services = source.Services with { Bundle = bundle };
            source.Options.Options = (_, _) => new(0, new(DoubleMovement: doubled));
            var game = source.Start()!; PumpHotseatOwner(game, () => game.CanSave);
            Equal(true, game.RuleIdentity.CustomMode);
            string path = source.Shared.Files.Keys.Single(); Equal("Hotseat-Le_Auto.oc2save", path);
            byte[] first = source.Shared.Files[path]; var capsule = RuleContinuationCodec.Decode(first);
            Equal(bundle, capsule.Bundle); Equal(game.RuleIdentity, capsule.Identity);
            var saved = ClassicFiles.DecodeStoredSave(capsule.ClassicSave.ToArray());
            Equal((short)GameMode.Hotseat, saved.Globals.Multiplayer);
            Equal(CivilizationSet.Only(1).With(2), StateConversion.DecodeCivilizations(saved.Globals.HumanPlayers));
            _ = game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
            BytesEqual(first, source.Shared.Files["Hotseat-Le_Auto2.oc2save"]);
            foreach (var bytes in source.Shared.Files.Values)
            { Equal(game.RuleIdentity, RuleContinuationCodec.Decode(bytes).Identity); }

            using var input = new LoadedOwnerFixture(); input.Bytes = [1, 2, 3]; // Never read the external save provider.
            var before = SinglePlayerSnapshot.Capture(input.Active.Player);
            using var loaded = LoadHotseatRuleCandidate(input, first);
            Equal(0, input.Reads); Equal(false, loaded.Ready); Equal(null, loaded.Player);
            Equal(false, input.Candidate!.Process.Rules.DoubleMovementApplied); // Preflight has no installation effects.
            PumpHotseatOwner(loaded, () => loaded.CanSave);
            Equal(doubled, input.Candidate.Process.Rules.DoubleMovementApplied);
            Equal(game.RuleIdentity, loaded.RuleIdentity);
            Equal(AdvanceIds.Radio, input.Candidate.Process.Rules.Definitions.Behaviors.Requirements[0].Reference);
            Sequence(source.Runtime.Process.Rules.Definitions.Units, input.Candidate.Process.Rules.Definitions.Units);
            Equal(1, loaded.Player!.Identity.Observer.Value);
            _ = loaded.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(loaded, () => loaded.CanSave && loaded.Player!.Identity.Observer.Value == 2);
            var next = input.Source.Files.Where(pair => pair.Key.EndsWith(".oc2save", StringComparison.Ordinal)).ToArray();
            Equal(true, next.Length > 0);
            foreach (var pair in next) { Equal(bundle, RuleContinuationCodec.Decode(pair.Value).Bundle); }
            Equal(before, SinglePlayerSnapshot.Capture(input.Active.Player));
        }
    }

    private static void HotseatRuleContinuationAdmission()
    {
        using var source = new HotseatOwnerFixture();
        source.Services = source.Services with { Bundle = CustomFortressBundle() };
        var game = source.Start()!; PumpHotseatOwner(game, () => game.CanSave);
        byte[] bytes = source.Shared.Files["Hotseat-Le_Auto.oc2save"];
        using var mismatch = new LoadedOwnerFixture();
        var rules = mismatch.Source.Entry.Input; var improvements = rules.Definitions.Improvements.ToArray();
        improvements[1] = improvements[1] with { CostRows = (byte)(improvements[1].CostRows + 1) };
        mismatch.Source.Entry.Input = rules with { Definitions = rules.Definitions with { Improvements = new(improvements) } };
        var before = SinglePlayerSnapshot.Capture(mismatch.Active.Player); int content = mismatch.Source.ContentLoads;
        Throws<InvalidDataException>(() => LoadHotseatRuleCandidate(mismatch, bytes));
        Equal(content, mismatch.Source.ContentLoads); Equal(0, mismatch.Music); Equal(false, mismatch.Candidate!.Active);
        Equal(before, SinglePlayerSnapshot.Capture(mismatch.Active.Player));
        Throws<InvalidDataException>(() => LoadHotseatRuleCandidate(mismatch, bytes[..^1]));

        using var scenario = new LoadedOwnerFixture();
        var capsule = RuleContinuationCodec.Decode(bytes); var saved = ClassicFiles.DecodeStoredSave(capsule.ClassicSave.ToArray());
        byte[] scenarioBytes = ClassicFiles.EncodeStoredSave(saved with
        { Globals = saved.Globals with { GameFlags = (ushort)(saved.Globals.GameFlags | 0x40) }, Scenario = new() });
        using var loaded = LoadHotseatRuleCandidate(scenario,
            RuleContinuationCodec.Encode(capsule.Identity, capsule.Bundle, scenarioBytes));
        PumpHotseatOwner(loaded, () => loaded.CanSave);
        Equal(true, scenario.Candidate!.World.Globals.Status.Scenario);
        Equal(game.RuleIdentity, loaded.RuleIdentity);
    }
}
