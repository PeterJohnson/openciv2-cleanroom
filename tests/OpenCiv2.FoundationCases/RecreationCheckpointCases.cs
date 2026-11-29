using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // F05 §7 and V01 §§2–5. Continuation regressions derived from the contracts, not original-game captures.
    private static (RevelationFixture Data, GameplayRandom Random) CloneRecreation(RevelationFixture data, GameplayRandom random)
    {
        var image = NativeWorldCodec.Decode(NativeWorldCodec.Encode(data.World, data.Process));
        var copy = new GameplayRandom(1, random.Context); copy.Restore(random.Capture(), 1_000_000);
        return (new(image.Process, image.World, initialize: false), copy);
    }
    private static void StartingSearchCheckpoint()
    {
        var data = CreationFixture(); data.World.Map.TileAt(new(10, 8)).Fertility = 11;
        var random = SiteChoices(32); int[] counts = new int[64]; counts[1] = 7;
        var search = new StartingSiteSearch(data.World, 1, counts, random, "site");
        counts[1] = 0; Equal(7, search.Capture().CityCounts[1]);
        Equal(null, search.Advance(15)); var saved = search.Capture(); Equal(15, saved.Attempts);
        var clone = CloneRecreation(data, random);
        var restored = StartingSiteSearch.Restore(clone.Data.World, clone.Random, saved);
        Equal(saved, restored.Capture()); Equal(random.Capture(), clone.Random.Capture());
        Equal(null, search.Advance(16)); Equal(null, restored.Advance(16));
        Equal(new StartingSite(new(10, 8), 32), search.Advance(1)); Equal(search.Result, restored.Advance(1));
        Equal(search.Capture(), restored.Capture()); Equal(random.Capture(), clone.Random.Capture());
        var terminal = StartingSiteSearch.Restore(clone.Data.World, clone.Random, restored.Capture());
        Equal(search.Result, terminal.Advance(100)); Equal(random.Capture(), clone.Random.Capture());
        random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();

        // Captured regional counts survive live civilization changes and still reject an otherwise valid site.
        data = CreationFixture(); data.World.Globals.Turn = 201; random = SiteChoices(2);
        counts[1] = 1; search = new(data.World, 1, counts, random, "site"); search.Advance(1);
        data.World.Civilizations[2].ContinentCities[1] = 0;
        restored = StartingSiteSearch.Restore(data.World, random, search.Capture());
        Equal(null, restored.Advance(1)); Equal(1, restored.Capture().CityCounts[1]); random.RequireChoicesConsumed();
    }
    private static void StartingSearchCheckpointWrapAndFailure()
    {
        var data = CreationFixture(); data.World.Map.TileAt(new(10, 8)).Terrain = Terrain.Ocean;
        var choices = new List<Choice>();
        foreach (var (call, ordinal) in new[] { ("site", int.MaxValue), ("site/epoch/1", 0) })
        {
            choices.Add(Choice.Create(new("F05.start-site.x", call, ordinal), new SamplingLaw.PrimaryModulo(40), ChoiceCode.Primary(10)));
            choices.Add(Choice.Create(new("F05.start-site.y", call, ordinal), new SamplingLaw.PrimaryModulo(24), ChoiceCode.Primary(8)));
        }
        var random = new GameplayRandom(new ControlledChoices(new(choices)), "starting-sites");
        var initial = new StartingSiteSearch(data.World, 1, new int[64], random, "site").Capture();
        var search = StartingSiteSearch.Restore(data.World, random, initial with { Attempts = int.MaxValue });
        Equal(null, search.Advance(1)); Equal(int.MinValue, search.Capture().Attempts); Equal(1u, search.Capture().ChoiceEpoch);
        var clone = CloneRecreation(data, random);
        var resumed = StartingSiteSearch.Restore(clone.Data.World, clone.Random, search.Capture());
        Equal(null, search.Advance(1)); Equal(null, resumed.Advance(1));
        Equal(search.Capture(), resumed.Capture()); Equal(random.Capture(), clone.Random.Capture());
        random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
        foreach (var invalid in new[] { initial with { Civilization = 8 }, initial with { Call = "" }, initial with { CityCounts = new([0]) },
            initial with { Result = new(new(10, 8), 1) }, initial with { Result = new(new(-1, -1), 0) } })
        { Throws<ArgumentException>(() => StartingSiteSearch.Restore(data.World, random, invalid)); }
        search = new(data.World, 1, new int[64], SiteChoices(0), "site");
        Throws<ArgumentOutOfRangeException>(() => search.Advance(0)); Equal(true, search.CanCapture);
        Throws<ChoiceException>(() => search.Advance(1)); Equal(false, search.CanCapture);
        Throws<InvalidOperationException>(() => search.Capture()); Throws<InvalidOperationException>(() => search.Advance(1));
    }
    private static void RecreationSearchCheckpoint()
    {
        foreach (bool hint in new[] { false, true })
        {
            var f = CreationFixture(); f.World.Globals.CivsAlive = CivilizationSet.Only(1);
            f.World.Map.TileAt(new(10, 8)).Fertility = 11;
            var hints = new StartingPositions(); if (hint) hints.Positions[0] = new(1, 0);
            var choices = CreationAttitudes(); CreationSiteChoices(choices, 32); var random = CreationRandom(choices);
            using var op = Creation(f, 1, random, hints);
            using (var initial = op.Restore(op.Capture())) { Equal(op.Capture(), initial.Capture()); }
            Equal(null, op.Advance(31)); var saved = op.Capture(); Equal(CivilizationCreationPhase.Search, saved.Phase);
            var clone = CloneRecreation(f, random); using var factory = Creation(clone.Data, 1, clone.Random);
            using var restored = factory.Restore(saved); Equal(saved, restored.Capture());
            Equal(1, op.Advance(1)); Equal(1, restored.Advance(1));
            Equal(new StartingSite(hint ? new(1, 0) : new(10, 8), hint ? 0 : 32), restored.Site);
            Sequence(NativeWorldCodec.Encode(f.World, f.Process), NativeWorldCodec.Encode(clone.Data.World, clone.Data.Process));
            Equal(random.Capture(), clone.Random.Capture()); Equal(op.Capture(), restored.Capture());
            using var done = factory.Restore(restored.Capture()); Equal(1, done.Advance(1, 1));
            Equal(random.Capture(), clone.Random.Capture()); Equal(1, clone.Data.World.UnitTotals[1]);
            random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
        }
    }
    private static void RecreationGrantCheckpoint()
    {
        foreach (int reply in new[] { 0, 1 }) foreach (bool alive in new[] { false, true })
        {
            var f = new RestartGrantFixture(later: true, placement: true); using var op = f.Create();
            f.World.Globals.CivsAlive = f.World.Globals.CivsAlive.With(2, alive);
            Equal(null, op.Advance(1)); f.Pending(op.Pending); var saved = op.Capture();
            Equal(CivilizationCreationPhase.Catchup, saved.Phase); Equal(AdvanceIds.Monarchy, saved.Advance); Equal(alive, saved.RestoreAlive);
            // If originally absent, a newly set bit at the admitted decision must survive the catch-up tail.
            if (!alive) f.World.Globals.CivsAlive = f.World.Globals.CivsAlive.With(2);
            var clone = RestoreGrantFixture(f.Research); using var factory = Creation(clone.G.Data, 2, clone.G.Random, grants: clone.Grants);
            using var restored = factory.Restore(saved); Equal(saved, restored.Capture()); Equal(op.Pending, restored.Pending);
            Equal(null, restored.Advance(1)); EqualGrantWorld(f.Research, clone); Equal(0, clone.G.Acquisitions.Count);
            Equal(1, op.Advance(1, reply)); Equal(1, restored.Advance(1, reply));
            EqualGrantWorld(f.Research, clone); Equal(op.Capture(), restored.Capture());
            Equal(1, clone.G.Acquisitions.Count); Equal(true, clone.World.Civilizations[2].Advances.Contains(55));
            Equal(reply == 1 ? Government.Anarchy : Government.Despotism, clone.World.Civilizations[1].Government);
            Equal(true, clone.World.Globals.CivsAlive.Contains(2)); f.Random.RequireChoicesConsumed(); clone.G.Random.RequireChoicesConsumed();
        }
    }
    private static CivilizationCreation ReplaceRecreation(PlacementContactFixture f, CivilizationCreation operation)
    {
        var saved = operation.Capture(); var pending = operation.Pending; operation.Dispose();
        var world = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Random.Capture(); var contactRandom = f.Contact.F.T.T.Random.Capture();
        using var factory = f.Create(); var restored = factory.Restore(saved);
        Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) { Equal(null, restored.AdvanceDecision(1)); }
        Sequence(world, NativeWorldCodec.Encode(f.World, f.Data.Process));
        Equal(random, f.Random.Capture()); Equal(contactRandom, f.Contact.F.T.T.Random.Capture());
        return restored;
    }
    private static void RecreationContactCheckpoint()
    {
        foreach (bool exchange in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new PlacementContactFixture(exchange: exchange); var op = f.Create();
                try
                {
                    Equal(null, op.AdvanceDecision(1)); Equal(true, op.Pending is LifecycleContact);
                    Equal(CivilizationCreationPhase.FirstUnit, op.Capture().Phase);
                    var token = f.Data.Unit(f.Data.Stacks.FirstAt(new(10, 8))).Token;
                    if (restore) op = ReplaceRecreation(f, op);
                    if (exchange)
                    {
                        f.Contact.F.T.Pair(); f.World.Civilizations[2].Treaties[1].Peace = true;
                        f.World.Diplomacy.Fear = 3; f.World.Diplomacy.Aggressive = false;
                        Equal(null, op.AdvanceDecision(1, new(0))); if (restore) op = ReplaceRecreation(f, op);
                        Equal(null, op.AdvanceDecision(1, new(1))); if (restore) op = ReplaceRecreation(f, op);
                        f.Data.Rules.Advances[90] = f.Data.Rules.Advances[90] with { Enabled = true };
                        foreach (int reply in new[] { 100, 90, 0, 90 })
                        {
                            Equal(null, op.AdvanceDecision(1, reply == 100 ? new(0, 1) : new(reply)));
                            Equal((short)77, f.World.Civilizations[2].CapitalX); Equal(1, f.World.UnitTotals[2]);
                            if (restore) op = ReplaceRecreation(f, op);
                        }
                    }
                    Equal(1, op.AdvanceDecision(1, new(exchange ? 0 : 1)));
                    Equal((short)10, f.World.Civilizations[2].CapitalX);
                    Equal(token, f.Data.Unit(1).Token); // The human occupied slot zero before creation.
                    if (restore) op = ReplaceRecreation(f, op);
                    Equal(1, op.AdvanceDecision(1)); f.Consumed();
                    var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                    if (expected is null) expected = after; else Sequence(expected, after);
                }
                finally { op.Dispose(); }
            }
        }
    }
    private static void RecreationCheckpointValidation()
    {
        var f = new RestartGrantFixture(); using var op = f.Create(); op.Advance(1); var saved = op.Capture();
        foreach (var invalid in new[] { saved with { Civilization = 8 }, saved with { Call = "changed" }, saved with { Phase = CivilizationCreationPhase.Completed },
            saved with { RegionalCounts = null }, saved with { Advance = saved.Advance + 1 }, saved with { Grant = null },
            saved with { Grant = saved.Grant! with { Source = 3 } }, saved with { RegionalCounts = new([0]) } })
        { Throws<ArgumentException>(() => op.Restore(invalid)); }
        f.Research.FailRevolution = true; Throws<InvalidOperationException>(() => op.Advance(1, 1));
        Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        var placement = new PlacementContactFixture(); using var child = placement.Create(); child.Advance(1); var placed = child.Capture();
        foreach (var invalid in new[] { placed with { Unit = null }, placed with { Unit = placed.Unit! with { Owner = new(3) } },
            placed with { Search = null }, placed with { Site = new(new(14, 8), 1) }, placed with { Phase = CivilizationCreationPhase.SecondUnit } })
        { Throws<ArgumentException>(() => child.Restore(invalid)); }
        child.Dispose(); Equal(false, child.CanCapture); Throws<InvalidOperationException>(() => child.Capture());
        Throws<ObjectDisposedException>(() => child.Advance(1));

        // The reuse result is a full byte, not a Boolean, and remains captured even on an inactive exit.
        var data = CreationFixture(); data.Process.Rules.Leaders[2].Color = 2; data.Process.Rules.Leaders[2].TimesUsed = 255;
        var choices = CreationAttitudes(); CreationChoice(choices, "reuse", 256, 255); CreationChoice(choices, "gender", 3, 1);
        var random = CreationRandom(choices); using var inactive = Creation(data, 2, random);
        Equal(1, inactive.Advance(1)); Equal(255, inactive.Capture().Blocked);
        using var terminal = inactive.Restore(inactive.Capture()); Equal(1, terminal.Advance(1)); random.RequireChoicesConsumed();
    }
}
