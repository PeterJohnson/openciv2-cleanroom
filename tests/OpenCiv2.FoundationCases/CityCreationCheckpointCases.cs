using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // C01 allocation/first-city/finish: core restore compared against a fresh graph over native-cloned world data.
    private static void CityCreationCheckpointEntryAndCompletion()
    {
        foreach (bool human in new[] { false, true }) foreach (bool reused in new[] { false, true })
        {
            var f = CommodityFixture(); var creator = CityCreator(f); int owner = human ? 1 : 2;
            f.World.Civilizations[owner].Tribe = 0; f.World.Globals.Turn = 100;
            f.Rules.Units[3] = f.Rules.Units[0] with { Role = RuleRole.Defend, Prerequisite = AdvanceReference.None, Defense = 2, CostRows = 2 };
            if (reused)
            {
                f.World.Entities.Cities.SetEnd(2); f.World.Entities.Cities.Storage[1].Token = new(100);
                f.World.Entities.Cities.Storage[0].RoutePartners[1] = new(0x1234);
                f.Process.Tokens.NextCity = 0;
            }
            using var op = creator.Begin(new((byte)owner), new(8, 6), "checkpoint"); var saved = op.Capture();
            var image = NativeWorldCodec.Decode(NativeWorldCodec.Encode(f.World, f.Process)); var other = new RevelationFixture(image.Process, image.World, initialize: false);
            var copy = CityCreator(other); var before = NativeWorldCodec.Encode(other.World, other.Process);
            using var restored = copy.Restore(saved); Equal(saved, restored.Capture()); Sequence(before, NativeWorldCodec.Encode(other.World, other.Process));
            Equal(null, op.Resume()); Equal(null, restored.Resume()); Equal(true, restored.Completed); Equal(op.Result, restored.Result);
            Equal(op.Capture(), restored.Capture()); Sequence(NativeWorldCodec.Encode(f.World, f.Process), NativeWorldCodec.Encode(other.World, other.Process));
            Sequence(f.Notices, other.Notices); Equal(reused ? 0u : 1u, other.World.Entities.Cities.At(restored.Result!.Value).Token.Value);
            using var done = copy.Restore(restored.Capture()); Equal(null, done.Resume(new(1)));
            Sequence(NativeWorldCodec.Encode(f.World, f.Process), NativeWorldCodec.Encode(other.World, other.Process));
        }
    }
    private static CityCreation.Operation ReplaceCityCreation(RetainedCityCreationFixture f, CityCreation.Operation operation)
    {
        var saved = operation.Capture(); var pending = operation.Pending; operation.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Diplomacy.Events.Contact.F.T.T.Random.Capture();
        int notices = f.Data.Notices.Count;
        var restored = f.Creator.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Diplomacy.Events.Contact.F.T.T.Random.Capture());
        Equal(notices, f.Data.Notices.Count); return restored;
    }
    private static void CityCreationCheckpointDefender()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new RetainedCityCreationFixture(); var op = f.Begin();
            if (restore) op = ReplaceCityCreation(f, op);
            var pending = op.Resume(); Equal(true, pending is DiplomaticContactDecision.Scenario { Value: ScenarioText });
            var saved = op.Capture(); Equal(CityCreationPhase.Defender, saved.Phase); Equal(f.Slot, saved.Allocated);
            Equal(null, saved.Result); Equal((byte)3, f.City.RouteCount); Equal((short)9, f.City.Science);
            var cityToken = f.City.Token; var defender = saved.Defender!.Created!.Value;
            uint nextCity = f.Data.Process.Tokens.NextCity, nextUnit = f.Data.Process.Tokens.NextUnit;
            f.World.Map.TileAt(new(29, 9)).Terrain = Terrain.Mountains; f.City.RoutePartners[1] = new(0x1234);
            f.City.Name = "Changed at contact"; f.City.Size = 7; f.City.Production = 5;
            if (restore) { op = ReplaceCityCreation(f, op); Equal(pending, op.Resume()); }
            using (op)
            {
                Equal(null, op.Resume(new(0))); Equal(true, op.Completed); Equal(f.Slot, op.Result);
                Equal(cityToken, f.City.Token); Equal(defender.Token, f.Data.Unit(defender.Slot.Value).Token);
                Equal(nextCity, f.Data.Process.Tokens.NextCity); Equal(nextUnit, f.Data.Process.Tokens.NextUnit);
                Equal("Changed at contact", f.City.Name); Equal((sbyte)7, f.City.Size); Equal((sbyte)5, f.City.Production);
                Equal((short)1, f.World.Civilizations[2].CityCount); Equal((byte)0, f.City.RouteCount); Equal((short)0, f.City.Science);
                Equal(new CitySlot(0x1200), f.City.RoutePartners[1]); Equal(true, f.City.Flags.HydroPossible);
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                using var done = f.Creator.Restore(op.Capture()); done.Resume(new(0)); Sequence(after, NativeWorldCodec.Encode(f.World, f.Data.Process));
                if (expected is null) expected = after; else Sequence(expected, after);
                f.Consumed();
            }
        }
    }
    private static void CityCreationCheckpointAdmission()
    {
        var f = new RetainedCityCreationFixture(); using var op = f.Begin(); var initial = op.Capture(); op.Resume(); var saved = op.Capture();
        foreach (var invalid in new[] { initial with { Owner = new(8) }, initial with { Call = "" }, initial with { Allocated = new(0) },
            initial with { Result = new(0) }, saved with { Retained = false }, saved with { Defender = null }, saved with { Allocated = null },
            saved with { Phase = CityCreationPhase.Completed }, saved with { Position = new(10, 8) }, saved with { Owner = new(1) },
            saved with { Defender = saved.Defender! with { Call = "other" } }, saved with { PresentationFailures = new(["premature"]) } })
        { Throws<ArgumentException>(() => f.Creator.Restore(invalid)); }
        Throws<ArgumentNullException>(() => CityCreation.ValidateState(null!)); op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        // A required naming/production failure leaves its accepted allocation but has no resumable checkpoint.
        var broken = CommodityFixture(); broken.Rules.Units[3] = new() { Role = RuleRole.Defend, Prerequisite = AdvanceReference.None, Defense = 1, CostRows = 0 };
        using var fault = CityCreator(broken).Begin(new(1), new(8, 6), "failure"); Throws<DivideByZeroException>(() => fault.Resume());
        Equal(false, fault.CanCapture); Throws<InvalidOperationException>(() => fault.Capture()); Equal((short)1, broken.World.Civilizations[1].CityCount);
    }
    private static void CityCreationCheckpointLimit()
    {
        var f = CommodityFixture(); f.World.Entities.Cities.SetEnd(EntityLimits.CreatableCities);
        for (int i = 0; i < f.World.Entities.Cities.End; ++i) f.World.Entities.Cities.Storage[i].Token = new((uint)(i + 1));
        CityCreation.Operation? current = null; int notices = 0;
        var creator = CityCreator(f, () => { notices++; Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); });
        using (current = creator.Begin(new(1), new(8, 6), "limit"))
        {
            var saved = current.Capture(); current.Dispose();
            using var restored = creator.Restore(saved); current = restored;
            Equal(null, restored.Resume()); Equal(true, restored.Completed); Equal(null, restored.Result); Equal(1, notices);
            var before = NativeWorldCodec.Encode(f.World, f.Process);
            using var done = creator.Restore(restored.Capture()); done.Resume(); Equal(1, notices);
            Sequence(before, NativeWorldCodec.Encode(f.World, f.Process));
        }
    }
}
