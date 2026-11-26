using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V01 §6.1: history records the defeated plural independently of popup suppression.
    private static void EliminationInstalledHistoryNames()
    {
        foreach (bool autoplay in new[] { false, true })
        {
            var f = new EliminationFixture(); var world = f.World; var rules = f.Data.Process.Rules;
            InstalledPartyNames(world, rules); world.Multiplayer.Saved.AutoplayActive = autoplay;
            world.Civilizations[1].SpaceshipFlags.Launched = true;
            world.Civilizations[1].SpaceshipParts[0] = 4;
            Equal(0, f.Elimination.Check(1, 2, "named-destruction"));
            Equal(autoplay ? 0 : 1, f.Destructions.Count);
            if (!autoplay)
            { Equal(("Alder", "Birches"), (f.Destructions[0].Adjective, f.Destructions[0].KillerName)); }
            Equal((short)1, world.Eliminations.Count); Equal("Alders", world.Eliminations.Names[0]);
            Equal(new SpaceshipLossNotice(1, "Alder", true), f.ShipNotices.Single());
            Equal(false, world.Civilizations[1].SpaceshipFlags.Launched);
            Equal((short)0, world.Civilizations[1].SpaceshipParts[0]);
            rules.Leaders[7].Plural = new("Later Alders");
            Equal("Alders", world.Eliminations.Names[0]); Equal("Unused custom plural", world.Names[1].Tribe);
            f.Random.RequireChoicesConsumed();
        }
        // The absent killer takes the separate reset-only path without resolving a negative owner.
        var absent = new EliminationFixture(); InstalledPartyNames(absent.World, absent.Data.Process.Rules);
        absent.World.Civilizations[1].SpaceshipFlags.Exists = true;
        Equal(0, absent.Elimination.Check(1, -1, "reset-only"));
        Equal(0, absent.Destructions.Count); Equal(0, absent.ShipNotices.Count);
        Equal((short)0, absent.World.Eliminations.Count); Equal(false, absent.World.Civilizations[1].SpaceshipFlags.Exists);
    }

    // V01 §9: the actual creation child selects the rebel tribe before schism text is captured.
    private static void CivilWarInstalledNames()
    {
        var f = new CivilWarFixture(); InstalledPartyNames(f.World, f.Data.Process.Rules);
        f.World.Names[7].Adjective = "Unused rebel custom adjective";
        f.City(0, new(2, 2), 9, palace: true); f.City(1, new(18, 2), 9);
        using var operation = f.War.Begin(2); f.Complete(operation);
        Equal((short)7, f.World.Civilizations[7].Tribe);
        var notice = f.Notices.Single(); Equal(new CivilWarNotice(2, 7, "Birch", "Alder"), notice);
        Equal(true, f.World.Globals.CivsAlive.Contains(7));
        Equal(true, f.World.Civilizations[7].Treaties[2].War);
        f.Data.Process.Rules.Leaders[7].Adjective = new("Later rebel");
        Equal("Alder", notice.RebelAdjective); Equal("Unused rebel custom adjective", f.World.Names[7].Adjective);
    }

    // V07 §§6/8: launch and later loss use their own live identities; reset preserves first launch.
    private static void SpaceshipInstalledLaunchAndLossNames()
    {
        var f = new ShipFixture(false); var world = f.World; var rules = f.Data.Process.Rules;
        InstalledPartyNames(world, rules); f.Parts(39, 8, 8, 4, 4, 4); f.Performance.Calculate(1, true);
        f.Construction.Launch(1); var launch = f.Launches.Single();
        Equal(new SpaceshipLaunchNotice(1, "Alders", 1915), launch);
        Equal(true, world.Civilizations[1].SpaceshipFlags.Launched); Sequence(new[] { -1 }, f.Windows);
        rules.Leaders[7].Adjective = new("Later Alder"); rules.Leaders[7].Plural = new("Later Alders");
        List<SpaceshipLossNotice> losses = [];
        SpaceshipLifecycle.Lost(world, rules, 1, losses.Add);
        Equal(new SpaceshipLossNotice(1, "Later Alder", true), losses.Single());
        Equal("Alders", launch.Plural); Equal((short)401, world.Globals.FirstLaunchTurn);
        Equal(false, world.Civilizations[1].SpaceshipFlags.Launched);
        Equal((short)0, world.Civilizations[1].SpaceshipParts[0]); Equal("Unused custom plural", world.Names[1].Tribe);
    }

    // C09 §§6/9: a retained Palace choice precedes real ship loss and captured-city notices.
    private static void CityCaptureInstalledNamesAfterPalaceReply()
    {
        var f = new CityCaptureFixture(); var world = f.World; var rules = f.Data.Process.Rules;
        InstalledPartyNames(world, rules); world.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
        world.Multiplayer.LocalHuman = 2; f.City.Size = 10; f.Theft.Damage.Install(BuildingIds.Palace);
        world.Entities.Cities.Storage[1].Size = 9; world.Civilizations[2].Gold = 1500;
        world.Civilizations[2].TotalCitySize = 19; world.Civilizations[2].SpaceshipFlags.Exists = true;
        using var operation = f.Begin(); var pending = (CityCaptureDecision.Palace)operation.Resume()!;
        Equal("Birch", pending.Choice.Adjective); Equal(pending, operation.Resume());
        rules.Leaders[8].Adjective = new("Later Birch");
        Equal(true, operation.Resume(new(0)) is CityCaptureDecision.Window);
        Equal("Birch", pending.Choice.Adjective);
        Equal(new SpaceshipLossNotice(2, "Later Birch", false), f.Ships.Single());
        var notice = f.Notices.Single(n => n.Kind == CaptureNoticeKind.Capture);
        Equal(("Alders", "Later Birch"), (notice.WinnerName, notice.LoserName));
        Equal(new CivilizationSlot(1), f.City.Owner); Equal(false, world.Civilizations[2].SpaceshipFlags.Exists);
        f.Complete(operation); Equal("Unused custom adjective", world.Names[2].Adjective);
    }
}
