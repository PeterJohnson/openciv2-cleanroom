using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static UnitMissionFixture CloneUnitMission(UnitMissionFixture f) => new(CloneElimination(f.Lifecycle))
    { FailPublish = f.FailPublish, FailExplosion = f.FailExplosion, DisableCombatOnExplosion = f.DisableCombatOnExplosion };
    private static void ClearUnitMissionEffects(UnitMissionFixture f)
    { f.Order.Clear(); f.Desertions.Clear(); f.Lifecycle.Order.Clear(); f.Incidents.Notices.Clear(); f.Incidents.WarNotices.Notices.Clear(); }
    private static void EqualUnitMission(UnitMissionFixture f, UnitMissionFixture clone)
    {
        EqualEliminationWorld(f.Lifecycle, clone.Lifecycle); Sequence(f.Order, clone.Order); Sequence(f.Desertions, clone.Desertions);
        Sequence(f.Incidents.Notices, clone.Incidents.Notices); Sequence(f.Incidents.WarNotices.Notices, clone.Incidents.WarNotices.Notices);
    }
    private static void CompleteUnitMissionPair(UnitMissionFixture f, UnitEspionage.Operation op, UnitMissionFixture clone, UnitEspionage.Operation restored)
    {
        for (int i = 0; i < 100 && op.Result is null; ++i)
        { Equal(op.Resume(), restored.Resume()); Equal(op.Capture(), restored.Capture()); EqualUnitMission(f, clone); }
        Equal(true, op.Result is not null && restored.Result is not null); Equal(op.Capture(), restored.Capture()); EqualUnitMission(f, clone);
        f.Lifecycle.Random.RequireChoicesConsumed(); clone.Lifecycle.Random.RequireChoicesConsumed();
    }
    // V06 §9: authored native-cloned continuation checks, not independent original-game captures.
    private static void UnitMissionCheckpointEntry()
    {
        foreach (int variant in Enumerable.Range(0, 5))
        {
            var f = new UnitMissionFixture();
            if (variant == 0) f.Data.AddUnit(2, 2, 4, f.Data.Unit(1).Position);
            if (variant == 1) f.World.Civilizations[2].Government = Government.Democracy;
            if (variant == 2)
            { f.World.Globals.HumanPlayers = default; f.Data.Rules.Units[46] = f.Data.Rules.Units[46] with { Prerequisite = (AdvanceReference)7 }; }
            if (variant == 3) f.World.Multiplayer.Saved.AutoplayActive = true;
            using var op = variant == 0 ? f.Mission() : f.Bribe(); var saved = op.Capture(); var clone = CloneUnitMission(f);
            using var restored = clone.Missions.Restore(saved); Equal(saved, restored.Capture()); EqualUnitMission(f, clone);
            Equal(op.Resume(), restored.Resume()); Equal(op.Capture(), restored.Capture()); EqualUnitMission(f, clone);
            if (variant == 4) { Equal(UnitEspionagePhase.Bribe, op.Capture().Phase); Equal(op.Resume(0), restored.Resume(0)); }
            CompleteUnitMissionPair(f, op, clone, restored); Equal(0, restored.Result);
            Equal(variant == 3 ? new CivilizationSlot(1) : new(2), clone.Data.Unit(1).Owner);
            var done = restored.Capture(); clone.World.Civilizations[1].Gold = 71; clone.Data.Unit(1).Owner = new(3);
            var bytes = NativeWorldCodec.Encode(clone.World, clone.Data.Process); int effects = clone.Order.Count;
            using var terminal = clone.Missions.Restore(done); Equal(null, terminal.Resume(1)); Equal(done, terminal.Capture());
            Sequence(bytes, NativeWorldCodec.Encode(clone.World, clone.Data.Process)); Equal(effects, clone.Order.Count);
        }
    }
    private static void UnitMissionCheckpointMenu()
    {
        foreach (int reply in new[] { -1, 0, 7 })
        {
            var f = new UnitMissionFixture(); using var op = f.Mission(); var menu = (UnitMissionDecision.Menu)op.Resume()!;
            f.Data.Unit(0).Type = new(46); f.Data.Unit(1).Type = new(5); f.Data.Unit(1).Owner = new(3); f.Data.Unit(1).Damage = 4;
            f.Data.Rules.Units[5] = f.Data.Rules.Units[4] with { HitPoints = 20, CostRows = 12, Identity = new("later", "Later target") };
            f.World.Civilizations[3].Gold = 150; f.World.Globals.Rules.NormalCombat = false;
            f.World.Multiplayer.Saved.AutoplayActive = reply != 0;
            if (reply == 7) f.Data.AddUnit(2, 3, 5, f.Data.Unit(1).Position);
            var saved = op.Capture(); var clone = CloneUnitMission(f); using var restored = clone.Missions.Restore(saved);
            Equal(saved, restored.Capture()); Equal(menu, restored.Resume()); Equal("Target unit", menu.Target.Name); Equal(new UnitType(47), menu.Actor.Type);
            EqualUnitMission(f, clone); Equal(op.Resume(reply), restored.Resume(reply));
            if (reply == 0)
            {
                Equal(300, ((UnitMissionDecision.Bribe)restored.Pending!).Offer.Price);
                Equal("Later target", ((UnitMissionDecision.Bribe)restored.Pending).Offer.Target.Name);
                Equal(op.Resume(0), restored.Resume(0));
            }
            CompleteUnitMissionPair(f, op, clone, restored); Equal(reply == 7 ? 1 : 0, restored.Result);
            Equal(reply != 7, clone.Data.Unit(0).Token.Occupied); Equal(reply == 7 ? (byte)10 : (byte)4, clone.Data.Unit(1).Damage);
            // U02's remaining-HP query clears damage when Normal Combat is off, then sabotage adds half of 20.
        }
        foreach (bool survives in new[] { false, true })
        {
            var f = new UnitMissionFixture([EscapeChoice("mission/escape", 4, survives ? 1 : 0)]);
            f.Data.AddCity(0, 1, new(4, 4)); using var op = f.Mission(); op.Resume();
            f.Data.Unit(0).Flags.Veteran = true;
            var saved = op.Capture(); var clone = CloneUnitMission(f); using var restored = clone.Missions.Restore(saved);
            Equal(saved, restored.Capture()); Equal(op.Resume(1), restored.Resume(1)); CompleteUnitMissionPair(f, op, clone, restored);
            Equal(1, restored.Result); Equal(survives, clone.Data.Unit(0).Token.Occupied);
            if (survives) Equal(new MapPoint(4, 4), clone.Data.Unit(0).Position);
        }
    }
    private static void UnitMissionCheckpointBribe()
    {
        foreach (bool direct in new[] { false, true })
            foreach (int reply in new[] { -1, 0, 1, 2 })
            {
                var f = new UnitMissionFixture(); f.World.Civilizations[1].Gold = 149;
                using var op = direct ? f.Bribe() : f.Mission(); op.Resume(); if (!direct) op.Resume(0);
                var quote = (UnitMissionDecision.Bribe)op.Pending!; Equal(false, quote.Offer.Affordable); Equal(150, quote.Offer.Price);
                f.World.Civilizations[1].Gold = 0; f.World.Civilizations[2].Gold = 100000; f.World.Civilizations[2].Government = Government.Democracy;
                f.Data.Unit(1).Type = new(5); f.Data.Unit(1).Owner = new(3); f.World.Civilizations[1].UnitsActive[5] = 255;
                f.World.Civilizations[2].UnitsActive[5] = 0; f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); f.World.Multiplayer.LocalHuman = 2;
                var saved = op.Capture(); var clone = CloneUnitMission(f); using var restored = clone.Missions.Restore(saved);
                Equal(saved, restored.Capture()); Equal(quote, restored.Resume()); EqualUnitMission(f, clone);
                Equal(op.Resume(reply), restored.Resume(reply)); CompleteUnitMissionPair(f, op, clone, restored);
                Equal(reply == 1 ? -150 : 0, clone.World.Civilizations[1].Gold); Equal(reply == 1 ? new CivilizationSlot(1) : new(3), clone.Data.Unit(1).Owner);
                Equal(reply == 1 ? (byte)255 : (byte)0, clone.World.Civilizations[2].UnitsActive[5]); Equal(1, clone.Data.Unit(0).Owner.Value);
                if (reply == 1) { Equal("delay:30", clone.Order[^1]); Equal(new UnitType(5), clone.Desertions.Single().Type); }
            }
    }
    private static void UnitMissionCheckpointEscape()
    {
        foreach (int reply in new[] { 0, 1, 2 })
        {
            var f = new UnitMissionFixture([EscapeChoice("mission/escape", 2, 0)]);
            f.Data.Rules.Units[47] = f.Data.Rules.Units[47] with { Role = RuleRole.Settle };
            f.World.Civilizations[1].UnitsActive[47] = 1; f.World.Civilizations[1].CityCount = 0;
            f.Data.Unit(1).Flags.SpyMission = true; f.Data.Unit(1).Counter = 1; f.Incidents.Treaty();
            using var op = f.Mission(); op.Resume(); var offer = op.Resume(9); Equal(true, offer is UnitMissionDecision.Lifecycle);
            Equal((byte)5, f.Data.Unit(1).Damage); Equal(false, f.Data.Unit(0).Token.Occupied || f.Data.Unit(1).Token.Occupied);
            f.Data.Unit(1).Damage = 8; f.World.Globals.Rules.NormalCombat = false;
            var saved = op.Capture(); ClearUnitMissionEffects(f); var clone = CloneUnitMission(f); using var restored = clone.Missions.Restore(saved);
            Equal(saved, restored.Capture()); Equal(offer, restored.Resume()); EqualUnitMission(f, clone);
            Equal(op.Resume(reply), restored.Resume(reply)); CompleteUnitMissionPair(f, op, clone, restored);
            Equal(1, restored.Result); Equal((byte)8, clone.Data.Unit(1).Damage); Equal(0, clone.Order.Count);
            Equal(reply == 1, clone.World.Civilizations[1].Treaties[2].War); Equal(EndReason.Defeat, clone.World.PendingEndReason);
        }
    }
    private static void UnitMissionCheckpointRecreation()
    {
        var research = new RestartGrantFixture(later: true, placement: true);
        var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
        var f = new UnitMissionFixture(life); f.Data.AddUnit(0, 2, UnitTypeIds.Spy, new(32, 20)); f.Data.AddUnit(1, 3, 4, new(34, 20));
        f.World.Globals.HumanPlayers = f.World.Globals.HumanPlayers.With(2); f.World.Multiplayer.LocalHuman = 2;
        using var op = f.Missions.Mission(0, 1, 2, "recreation"); Equal(true, op.Resume() is UnitMissionDecision.Menu);
        // The accepted menu survives a later change to the actor's type and control class.
        f.Data.Unit(0).Type = new(0); f.World.Civilizations[2].UnitsActive[0] = 1;
        f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(4); f.World.Multiplayer.LocalHuman = 1;
        Equal(true, op.Resume(1) is UnitMissionDecision.Lifecycle { Decision: ResearchGrantDecision.Government });
        var saved = op.Capture(); var grants = RestoreGrantFixture(research.Research);
        var clone = new UnitMissionFixture(new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false));
        Throws<ArgumentException>(() => clone.Missions.Restore(saved));
        using var restored = clone.Missions.Restore(saved, child =>
        { using var factory = Creation(clone.Data, child.Civilization, clone.Lifecycle.Random, grants: grants.Grants); return factory.Restore(child); });
        ClearUnitMissionEffects(f); Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualUnitMission(f, clone);
        Equal(op.Resume(1), restored.Resume(1)); CompleteUnitMissionPair(f, op, clone, restored);
        Equal(1, restored.Result); Equal(0, clone.Lifecycle.Restarts); Equal(0, clone.Order.Count); Equal(1, clone.Lifecycle.MapRefreshes);
    }
    private static void UnitMissionCheckpointAdmission()
    {
        var f = new UnitMissionFixture(); using var op = f.Mission(); var initial = op.Capture();
        foreach (var bad in new[] { initial with { ActorUnit = -1 }, initial with { Target = EntityLimits.Units }, initial with { Actor = 8 },
            initial with { Call = "" }, initial with { Phase = (UnitEspionagePhase)99 }, initial with { Result = 0 }, initial with { Price = -1 },
            initial with { Victim = 1 }, initial with { PresentationFailures = new(["unexpected"]) } })
            Throws<ArgumentException>(() => f.Missions.Restore(bad));
        op.Resume(); var menu = op.Capture();
        foreach (var bad in new[] { menu with { ActorUnit = null }, menu with { Target = 2 }, menu with { Menu = null },
            menu with { Menu = menu.Menu! with { Actor = menu.Menu.Actor with { Owner = 3 } } } })
            Throws<ArgumentException>(() => f.Missions.Restore(bad));
        op.Resume(0); var bribe = op.Capture();
        foreach (var bad in new[] { bribe with { Price = 1 }, bribe with { Victim = 3 }, bribe with { Offer = null }, bribe with { Menu = menu.Menu } })
            Throws<ArgumentException>(() => f.Missions.Restore(bad));
        f.FailPublish = true; Throws<InvalidOperationException>(() => op.Resume(1)); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        Throws<InvalidOperationException>(() => op.Resume()); Equal(850, f.World.Civilizations[1].Gold);
        var disposed = f.Bribe(); disposed.Dispose(); Equal(false, disposed.CanCapture); Throws<ObjectDisposedException>(() => disposed.Resume());
        Throws<InvalidOperationException>(() => disposed.Capture());
        var callback = new UnitMissionFixture(); using var executing = callback.Bribe(); executing.Resume(); int observed = 0;
        callback.Observe = () => { ++observed; Equal(false, executing.CanCapture); Throws<InvalidOperationException>(() => executing.Capture()); Throws<InvalidOperationException>(() => executing.Resume()); };
        executing.Resume(1); Equal(true, observed > 0); Equal(true, executing.CanCapture);
        using var outOfBounds = callback.Missions.Mission(9999, 1, 1, "invalid"); Equal(false, outOfBounds.CanCapture);
        var nested = new UnitMissionFixture([EscapeChoice("mission/escape", 2, 0)]);
        nested.Data.Rules.Units[47] = nested.Data.Rules.Units[47] with { Role = RuleRole.Settle }; nested.World.Civilizations[1].UnitsActive[47] = 1;
        nested.Data.Unit(1).Flags.SpyMission = true; nested.Data.Unit(1).Counter = 1; nested.Incidents.Treaty();
        using var loss = nested.Mission(); loss.Resume(); loss.Resume(1); var held = loss.Capture();
        foreach (var bad in new[] { held with { Escape = null }, held with { ActorUnit = 1 }, held with { Call = "different" }, held with { Price = 1 } })
            Throws<ArgumentException>(() => nested.Missions.Restore(bad));
    }
}
