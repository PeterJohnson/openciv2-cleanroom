using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V02 §§5,8–10 / S03 §3: retained real setter/rate decisions, not original-game capture evidence.
    private static OperationContext RestoreGovernmentContext(OperationContext original, List<string> effects)
    {
        var saved = NativeWorldCodec.Decode(NativeWorldCodec.Encode(original.World, original.Process));
        var gameplay = new GameplayRandom(1, original.Gameplay.Context); gameplay.Restore(original.Gameplay.Capture(), 1_000_000);
        var presentation = new PresentationRandom(1, original.Presentation.Context); presentation.Restore(original.Presentation.Capture(), 1_000_000);
        return original with
        {
            World = saved.World,
            Process = saved.Process,
            Gameplay = gameplay,
            Presentation = presentation,
            Effect = (name, _) => effects.Add(name),
            Publish = () => { }
        };
    }
    private static void SameGovernmentContext(OperationContext first, OperationContext second)
    {
        BytesEqual(NativeWorldCodec.Encode(first.World, first.Process), NativeWorldCodec.Encode(second.World, second.Process));
        Equal(first.Gameplay.Capture(), second.Gameplay.Capture()); Equal(first.Presentation.Capture(), second.Presentation.Capture());
    }
    private static void RateDraftCheckpoint()
    {
        var f = WorkingFixture(); var rates = RatesFor(f);
        foreach (var government in new[] { Government.Despotism, Government.Monarchy, Government.Republic, Government.Democracy })
        {
            f.World.Civilizations[1].Government = government; int cap = CivilizationRates.Maximum(f.World, 1);
            for (int tax = 0; tax <= cap; ++tax)
                for (int science = 0; science <= cap; ++science)
                    for (int flags = 0; flags < 8; ++flags)
                    {
                        f.World.Civilizations[1].TaxRate = (byte)tax; f.World.Civilizations[1].ScienceRate = (byte)science;
                        var draft = rates.Prepare(1, new((flags & 1) != 0 ? -2 : 0, (flags & 2) != 0 ? 7 : 0, (flags & 4) != 0 ? int.MinValue : 0));
                        var initial = draft.Capture(); Equal(initial, RateDraft.Restore(initial).Capture());
                        foreach (var kind in new[] { RateKind.Tax, RateKind.Science, RateKind.Luxury })
                            foreach (int requested in new[] { -1, 0, cap / 2, cap, cap + 1 })
                            {
                                var original = RateDraft.Restore(initial); original.Adjust(kind, requested);
                                var saved = original.Capture(); var restored = RateDraft.Restore(saved); Equal(saved, restored.Capture());
                                original.Hold(RateKind.Luxury, 3); restored.Hold(RateKind.Luxury, 3);
                                original.Adjust(RateKind.Science, cap); restored.Adjust(RateKind.Science, cap);
                                Equal(original.Capture(), restored.Capture()); RateDraft.ValidateState(restored.Capture());
                            }
                    }
        }
        var valid = rates.Prepare(1).Capture();
        foreach (var bad in new[] { valid with { Cap = 0 }, valid with { Cap = 9 },
            valid with { Preferred = new(int.MaxValue, 0, 0) }, valid with { Selected = new(0, 0, 0) },
            valid with { Selected = new(-1, 6, 5) } }) Throws<ArgumentException>(() => RateDraft.Restore(bad));
    }
    private static OperationInput[] GovernmentRateInputs(int government) => [new(), new(OperationInputKind.Choice, government),
        new(OperationInputKind.Choice, 5), new(OperationInputKind.Choice, 3), new(OperationInputKind.Choice, 2),
        new(OperationInputKind.Choice, 6), new(OperationInputKind.Choice, 3), new(OperationInputKind.Choice, 4), new(OperationInputKind.Choice, 1)];
    private static void GovernmentSelectionCheckpointDecisions()
    {
        foreach (var mode in new[] { GameMode.SinglePlayer, GameMode.Hotseat })
            foreach (int government in new[] { 1, 5 })
                foreach (bool failOutput in new[] { false, true })
                    for (int boundary = 0; boundary < GovernmentRateInputs(government).Length; ++boundary)
                    {
                        var f = WorkingFixture(); var effects = new List<string>(); var context = OutcomeContext(f, effects);
                        context.World.Globals.Multiplayer = mode; context.World.Globals.Turn = 4;
                        context.World.Globals.GameOptions.Tutorial = true;
                        context.World.Civilizations[1].Government = Government.Fundamentalism;
                        context.World.Civilizations[1].TaxRate = 4; context.World.Civilizations[1].ScienceRate = 6;
                        context.World.Entities.Cities.Storage[0].Production = UnitTypeIds.Fanatics;
                        var preferences = new BufferedPreferenceWriter(); var targetPreferences = new BufferedPreferenceWriter();
                        var holds = new RateDecisionPreferences();
                        using var original = new GovernmentSelectionOperation(1, new(7), failOutput ? new FailedRatePreferences() : preferences, holds, true);
                        var inputs = GovernmentRateInputs(government);
                        foreach (var input in inputs.Take(boundary)) Equal(CommandStatus.AwaitingInteraction, original.Resume(context, input).Status);
                        var saved = original.Capture();
                        // Preserve prepared names/reports across live changes without repeating the setter or preview.
                        f.Rules.Governments[government] = f.Rules.Governments[government] with { Identity = new("changed", "Changed after preparation") };
                        if (boundary >= 2) context.World.Entities.Cities.Storage[0].Tax = 123;
                        var targetEffects = new List<string>(); var target = RestoreGovernmentContext(context, targetEffects);
                        var targetHolds = new RateDecisionPreferences { Holds = saved.PreferenceHolds };
                        using var restored = GovernmentSelectionOperation.Restore(failOutput ? new FailedRatePreferences() : targetPreferences, targetHolds, saved);
                        Equal(saved, restored.Capture()); SameGovernmentContext(context, target); Equal(0, targetEffects.Count);
                        effects.Clear();
                        if (boundary != 0)
                        {
                            var offered = original.Resume(context, new()); Equal(offered, restored.Resume(target, new()));
                            Equal(saved, restored.Capture()); SameGovernmentContext(context, target); Equal(0, effects.Count); Equal(0, targetEffects.Count);
                        }
                        OperationStep? result = null;
                        foreach (var input in inputs.Skip(boundary))
                        {
                            result = original.Resume(context, input); Equal(result, restored.Resume(target, input));
                            SameGovernmentContext(context, target); Sequence(effects, targetEffects); Equal(holds.Holds, targetHolds.Holds);
                            if (original.CanCapture) Equal(original.Capture(), restored.Capture());
                        }
                        Equal(failOutput && government == 1 ? CommandStatus.Failed : CommandStatus.Completed, result!.Status);
                        Equal((Government)government, target.World.Civilizations[1].Government);
                        Equal(UnitTypeIds.Riflemen, target.World.Entities.Cities.Storage[0].Production);
                        Equal(government == 5, target.World.Globals.ShownEventFlags.Government);
                        Equal(1, targetEffects.Count(e => e == "civilization.government.established"));
                        BytesEqual(preferences.Capture(), targetPreferences.Capture());
                        Equal(result, restored.Resume(target, new())); Equal(false, restored.CanCapture);
                        Throws<InvalidOperationException>(() => restored.Capture());
                    }
    }
    private static void GovernmentSelectionCheckpointCancellation()
    {
        foreach (var kind in new[] { OperationInputKind.Cancel, OperationInputKind.Timeout })
            for (int boundary = 0; boundary < GovernmentRateInputs(5).Length; ++boundary)
            {
                var f = WorkingFixture(); var context = OutcomeContext(f); f.World.Civilizations[1].TaxRate = 255; f.World.Civilizations[1].ScienceRate = 255;
                using var original = new GovernmentSelectionOperation(1, new(1), new BufferedPreferenceWriter(), new(), true);
                foreach (var input in GovernmentRateInputs(5).Take(boundary)) original.Resume(context, input);
                var saved = original.Capture(); var target = RestoreGovernmentContext(context, []);
                using var restored = GovernmentSelectionOperation.Restore(new BufferedPreferenceWriter(), new() { Holds = saved.PreferenceHolds }, saved);
                var result = original.Resume(context, new(kind)); Equal(result, restored.Resume(target, new(kind))); SameGovernmentContext(context, target);
                Equal(boundary < 2 ? CommandStatus.Cancelled : CommandStatus.Completed, result.Status);
                Equal(boundary < 2 ? Government.Monarchy : Government.Republic, target.World.Civilizations[1].Government);
                Equal(boundary < 2 ? (byte)255 : (byte)8, target.World.Civilizations[1].TaxRate);
            }
        var data = WorkingFixture(); var local = OutcomeContext(data);
        using var restricted = new GovernmentSelectionOperation(1, new(1), new BufferedPreferenceWriter(), new());
        data.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Monarchy);
        var prompt = restricted.Resume(local, new()); var state = restricted.Capture();
        data.World.Civilizations[1].Advances = default;
        var copy = RestoreGovernmentContext(local, []);
        using var resume = GovernmentSelectionOperation.Restore(new BufferedPreferenceWriter(), new(), state);
        Equal(prompt, resume.Resume(copy, new(OperationInputKind.Choice, 6))); Equal(state, resume.Capture());
        Equal(restricted.Resume(local, new(OperationInputKind.Choice, 2)), resume.Resume(copy, new(OperationInputKind.Choice, 2)));
        SameGovernmentContext(local, copy); Equal(Government.Monarchy, copy.World.Civilizations[1].Government);
        data.World.Civilizations[1].ScienceRate = copy.World.Civilizations[1].ScienceRate =
            (byte)(data.World.Civilizations[1].ScienceRate + 1);
        Equal("rates_changed", resume.Resume(copy, new(OperationInputKind.Choice, 1)).Code);
        Equal("rates_changed", restricted.Resume(local, new(OperationInputKind.Choice, 1)).Code); SameGovernmentContext(local, copy);
        using var ai = new GovernmentSelectionOperation(2, new(1), new BufferedPreferenceWriter(), new(), true);
        using var aiCopy = GovernmentSelectionOperation.Restore(new BufferedPreferenceWriter(), new(), ai.Capture());
        var bytes = NativeWorldCodec.Encode(copy.World, copy.Process);
        Equal(CommandStatus.Completed, aiCopy.Resume(copy, new()).Status);
        BytesEqual(bytes, NativeWorldCodec.Encode(copy.World, copy.Process));
    }
    private static void RateDecisionCheckpoint()
    {
        OperationInput[] inputs = [new(), new(OperationInputKind.Choice, 5), new(OperationInputKind.Choice, 2),
            new(OperationInputKind.Choice, 2), new(OperationInputKind.Choice, 2),
            new(OperationInputKind.Choice, 4), new(OperationInputKind.Choice, 2), new(OperationInputKind.Choice, 1)];
        foreach (bool explicitOwner in new[] { false, true })
            foreach (bool duringTurn in new[] { false, true })
                for (int boundary = 0; boundary < inputs.Length; ++boundary)
                {
                    var f = WorkingFixture(); var effects = new List<string>(); var context = OutcomeContext(f, effects);
                    f.World.Globals.TurnCiv = 1; f.World.TurnLoopActive = true; f.World.PlayerPhaseActive = !duringTurn;
                    f.World.Civilizations[1].TaxRate = 4; f.World.Civilizations[1].ScienceRate = 6;
                    using var original = new CivilizationRateDecision(new BufferedPreferenceWriter(), new(), duringTurn,
                        explicitOwner ? 1 : null, explicitOwner ? new ParticipantId(3) : null);
                    foreach (var input in inputs.Take(boundary)) Equal(CommandStatus.AwaitingInteraction, original.Resume(context, input).Status);
                    var saved = original.Capture(); var targetEffects = new List<string>(); var target = RestoreGovernmentContext(context, targetEffects);
                    using var restored = CivilizationRateDecision.Restore(new BufferedPreferenceWriter(), new() { Holds = saved.PreferenceHolds }, saved);
                    Equal(saved, restored.Capture()); effects.Clear();
                    if (boundary != 0)
                    {
                        var invalid = new OperationInput(OperationInputKind.Choice, 99);
                        Equal(original.Resume(context, invalid), restored.Resume(target, invalid));
                        Equal(saved, restored.Capture()); SameGovernmentContext(context, target); Equal(0, targetEffects.Count);
                    }
                    foreach (var input in inputs.Skip(boundary))
                    {
                        Equal(original.Resume(context, input), restored.Resume(target, input));
                        SameGovernmentContext(context, target); Sequence(effects, targetEffects);
                    }
                    Equal((byte)2, target.World.Civilizations[1].TaxRate); Equal((byte)6, target.World.Civilizations[1].ScienceRate);
                    Equal(false, restored.CanCapture); Throws<InvalidOperationException>(() => restored.Capture());
                }
        var data = WorkingFixture(); var local = OutcomeContext(data);
        using var op = new CivilizationRateDecision(new BufferedPreferenceWriter(), new(), civilization: 1, recipient: new(1));
        var unopened = op.Capture(); op.Resume(local, new()); var pending = op.Capture();
        foreach (var bad in new[] { unopened with { Recipient = null }, unopened with { Civilization = -1 },
            unopened with { Report = new(new(1, 2, 3), 4) }, unopened with { Prepared = pending.Prepared },
            pending with { Prepared = pending.Prepared! with { Recipient = null } },
            pending with { Prepared = pending.Prepared! with { Choices = new([0]) } },
            pending with { Prepared = pending.Prepared! with { Options = new([]) } },
            pending with { Draft = pending.Draft! with { Selected = new(0, 0, 0) } },
            pending with { Report = pending.Report with { Preview = pending.Report.Preview with { Science = 0 } } } })
            Throws<ArgumentException>(() => CivilizationRateDecision.Restore(new BufferedPreferenceWriter(), new(), bad));
        Throws<ArgumentException>(() => CivilizationRateDecision.Restore(new BufferedPreferenceWriter(), new() { Holds = new(1, 0, 0) }, pending));
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        using var guarded = new CivilizationRateDecision(new BufferedPreferenceWriter(), new(), civilization: 1, recipient: new(1));
        guarded.Resume(local with
        {
            Effect = (_, _) =>
            {
                Equal(false, guarded.CanCapture);
                Throws<InvalidOperationException>(() => guarded.Capture()); Throws<InvalidOperationException>(() => guarded.Resume(local, new()));
            }
        }, new());
        using var faulted = new CivilizationRateDecision(new BufferedPreferenceWriter(), new(), civilization: 1, recipient: new(1));
        Throws<IOException>(() => faulted.Resume(local with { Effect = (_, _) => throw new IOException("preview") }, new()));
        Equal(false, faulted.CanCapture); Throws<InvalidOperationException>(() => faulted.Capture()); Throws<InvalidOperationException>(() => faulted.Resume(local, new()));
    }
    private static void GovernmentSelectionCheckpointValidation()
    {
        var f = WorkingFixture(); var context = OutcomeContext(f);
        using var original = new GovernmentSelectionOperation(1, new(1), new BufferedPreferenceWriter(), new(), true);
        var initial = original.Capture(); original.Resume(context, new()); var offered = original.Capture();
        original.Resume(context, new(OperationInputKind.Choice, 5)); var rates = original.Capture();
        foreach (var bad in new[] { initial with { Civilization = 8 }, initial with { Recipient = default }, initial with { Selected = 1 },
            initial with { Rates = rates.Rates }, offered with { Selected = 5 }, offered with { Prepared = offered.Prepared! with { Choices = new([1]) } },
            offered with { Prepared = offered.Prepared! with { Recipient = new(2) } }, offered with { Prepared = offered.Prepared! with { Cancellable = false } },
            rates with { Rates = null }, rates with { Selected = 0 }, rates with { Rates = rates.Rates! with { Civilization = 2 } },
            rates with { Rates = rates.Rates! with { Menu = 1 } }, rates with { Rates = rates.Rates! with { Draft = null } },
            rates with { Rates = rates.Rates! with { Prepared = null } }, rates with { Rates = rates.Rates! with { Government = 1 } },
            rates with { Rates = rates.Rates! with { LiveTax = 255 } }, rates with { Rates = rates.Rates! with { PreferenceHolds = new(1, 0, 0) } } })
            Throws<ArgumentException>(() => GovernmentSelectionOperation.Restore(new BufferedPreferenceWriter(), new(), bad));
        Throws<ArgumentException>(() => GovernmentSelectionOperation.Restore(new BufferedPreferenceWriter(), new() { Holds = new(1, 0, 0) }, rates));
        original.Dispose(); Equal(false, original.CanCapture); Throws<InvalidOperationException>(() => original.Capture());
        Throws<ObjectDisposedException>(() => original.Resume(context, new()));
        using var advancing = new GovernmentSelectionOperation(1, new(1), new BufferedPreferenceWriter(), new(), true);
        advancing.Resume(context, new()); int callbacks = 0;
        var guarded = context with
        {
            Effect = (_, _) =>
            {
                ++callbacks; Equal(false, advancing.CanCapture);
                Throws<InvalidOperationException>(() => advancing.Capture()); Throws<InvalidOperationException>(() => advancing.Resume(context, new()));
            }
        };
        Equal(CommandStatus.AwaitingInteraction, advancing.Resume(guarded, new(OperationInputKind.Choice, 1)).Status); Equal(true, callbacks > 0);
        using var faulted = new GovernmentSelectionOperation(1, new(1), new BufferedPreferenceWriter(), new(), true);
        faulted.Resume(context, new());
        Throws<IOException>(() => faulted.Resume(context with { Effect = (_, _) => throw new IOException("publication") }, new(OperationInputKind.Choice, 1)));
        Equal(false, faulted.CanCapture); Throws<InvalidOperationException>(() => faulted.Capture()); Throws<InvalidOperationException>(() => faulted.Resume(context, new()));
    }
}
