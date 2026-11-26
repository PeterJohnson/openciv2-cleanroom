using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static DiplomaticReports Reports(StanceFixture f) => new(f.World, f.Data.Process.Rules, f.Stance);
    private static void DiplomaticReportAppraisalAndSnapshot()
    {
        var f = new StanceFixture(); var w = f.World; w.Multiplayer.LocalHuman = 1;
        w.Civilizations[1].Attitude[2] = 99; w.Civilizations[2].Treaties[1].Alliance = true;
        w.Civilizations[1].Treaties[2] = new() { Peace = true, Ceasefire = true };
        CustomCivilizationNames(w, f.Data.Process.Rules, 2);
        w.Names[2].Leader = "Ada"; w.Names[2].Tribe = "Highlanders";
        f.Data.Rules.DiplomaticAttitudes[2] = new("friendly", "Measured friendship");
        f.Data.AddCity(0, 2, new(8, 6)); w.Entities.Cities.Storage[0].Name = "Stone Haven";
        BuildingQueries.SetBuilding(w, new(0), BuildingIds.Palace, true);
        w.Entities.Cities.Storage[0].Production = -39;
        f.Data.Rules.Improvements[39] = f.Data.Rules.Improvements[39] with { Identity = new("wonder", "Ancient Beacon") };
        w.Civilizations[2].Gold = 123; w.Civilizations[2].Researching = 2;
        w.Civilizations[2].Advances = default(AdvanceSet).With(1).With(2);
        w.Civilizations[1].Advances = default(AdvanceSet).With(1);
        f.Data.Rules.Advances[2] = f.Data.Rules.Advances[2] with { Identity = new("custom", "River Studies"), Category = AdvanceCategory.Academic, Epoch = AdvanceEpoch.Renaissance };
        w.Globals.CivsAlive = CivilizationSet.Only(1).With(2).With(3);
        w.Civilizations[2].Treaties[3] = new() { Contact = true, War = true, Alliance = true, Peace = true };
        w.Civilizations[2].Treaties[4].Contact = true; // Dead counterpart is excluded.
        var reports = Reports(f); var prepared = reports.PrepareEmbassy(1, 2, "report");
        Equal(2, prepared.Contact.AttitudeCategory); Equal(25, w.Diplomacy.Attitude);
        Equal((byte)50, w.Civilizations[2].Attitude[1]); Equal((byte)99, w.Civilizations[1].Attitude[2]);
        Equal(ReportTreaty.Peace, prepared.Contact.Treaty); Equal("Stone Haven", prepared.Capital);
        Equal(123, prepared.Gold); Equal((int?)null, prepared.MilitaryCount);
        Equal("Ancient Beacon", prepared.Cities.Single().WonderProduction);
        Equal(3, prepared.Relations.Single().Civilization); Equal(ReportTreaty.War, prepared.Relations.Single().Treaty);
        Sequence(new[] { 1, 2 }, prepared.Advances.Select(a => a.Advance));
        Equal(false, prepared.Advances[0].UnknownToLocal); Equal(true, prepared.Advances[1].UnknownToLocal);
        string text = SinglePlayerIntelligence.Text(prepared);
        Equal(true, text.Contains("Measured friendship", StringComparison.Ordinal));
        Equal(true, text.Contains("River Studies", StringComparison.Ordinal));
        w.Civilizations[2].Attitude[1] = 90; w.Civilizations[2].Gold = 456; w.Names[2].Leader = "Changed";
        w.Civilizations[2].AggressionCounter[1] = 10;
        for (int i = 0; i < 4; ++i) Equal(text, SinglePlayerIntelligence.Text(prepared));
        Equal((byte)10, w.Civilizations[2].AggressionCounter[1]); Equal(25, w.Diplomacy.Attitude);
        w.Globals.Difficulty = Difficulty.Warlord; w.Civilizations[2].MilitaryCount = 17;
        w.Multiplayer.LocalHuman = 3; w.Civilizations[3].Advances = default(AdvanceSet).With(2);
        var refreshed = reports.PrepareEmbassy(1, 2, "refresh");
        Equal(true, refreshed.Advances[0].UnknownToLocal); Equal(false, refreshed.Advances[1].UnknownToLocal);
        Equal(456, refreshed.Gold); Equal((int?)17, refreshed.MilitaryCount); Equal("Changed", refreshed.Contact.Leader);
        Equal((byte)0, w.Civilizations[2].AggressionCounter[1]); Equal(5, refreshed.Contact.AttitudeCategory);
        Equal(text, SinglePlayerIntelligence.Text(prepared));
    }

    private static void DiplomaticReportRetainedEffects()
    {
        foreach (int wonder in new[] { WonderIds.GreatWall, WonderIds.UnitedNations })
            foreach (bool human in new[] { false, true })
            {
                var f = new StanceFixture(); var w = f.World; var e = w.Diplomacy;
                f.Data.AddCity(0, 1, new(8, 6)); w.Globals.WonderCity[wonder] = 0;
                w.Globals.HumanPlayers = human ? CivilizationSet.Only(1).With(2) : CivilizationSet.Only(1);
                w.Civilizations[2].UnitsActive[UnitTypeIds.NuclearMissile] = 1;
                w.Civilizations[1].Treaties[2].Incident = w.Civilizations[2].Treaties[1].Incident = true;
                w.Civilizations[1].Treaties[2].Mercenary = w.Civilizations[2].Treaties[1].Mercenary = true;
                w.Civilizations[2].AggressionCounter[1] = 10;
                e.InitialEvaluationDone = true; e.DeclareWar = true; e.LastContact = -123;
                var report = Reports(f).PrepareEmbassy(1, 2, "report");
                Equal(true, w.Civilizations[2].Treaties[1].NuclearThreat);
                Equal(false, w.Civilizations[1].Treaties[2].Incident || w.Civilizations[2].Treaties[1].Incident);
                Equal(false, w.Civilizations[1].Treaties[2].Mercenary || w.Civilizations[2].Treaties[1].Mercenary);
                Equal((byte)0, w.Civilizations[2].AggressionCounter[1]);
                Equal(true, e.InitialEvaluationDone && e.DeclareWar); Equal(false, e.OpeningEvaluationActive);
                Equal(-123, e.LastContact); Equal(false, w.Civilizations[1].Treaties[2].War || w.Civilizations[2].Treaties[1].War);
                w.Civilizations[2].AggressionCounter[1] = 9;
                Reports(f).PrepareEmbassy(1, 2, "refresh"); Equal((byte)9, w.Civilizations[2].AggressionCounter[1]);
                Equal(report.Contact.AttitudeCategory, DiplomaticAttitudes.Category(e.Attitude));
            }
        var retained = new StanceFixture(); retained.World.Diplomacy.InitialEvaluationDone = true;
        retained.World.Diplomacy.DeclareWar = true;
        var contact = Reports(retained).PrepareContact(1, 2, "retained");
        Equal(3, contact.AttitudeCategory); Equal(30, retained.World.Diplomacy.Attitude);
        retained.World.Globals.Multiplayer = GameMode.Tcp;
        Throws<InvalidOperationException>(() => Reports(retained).PrepareEmbassy(1, 2, "remote"));
        Equal(30, retained.World.Diplomacy.Attitude);
    }

    private static void DiplomaticReportGovernmentChoice()
    {
        var random = WarRandom(Choice.Create(new("A08.government-limit", "report/government"), new SamplingLaw.PrimaryModulo(3), ChoiceCode.Primary(1)));
        var f = new StanceFixture(random); var w = f.World;
        w.Diplomacy.OpeningEvaluationActive = true; w.Civilizations[2].Government = Government.Democracy;
        var titles = w.Names[2].Titles.ToArray(); titles[(int)Government.Democracy] = "President";
        w.Names[2].Titles = new(titles);
        CustomCivilizationNames(w, f.Data.Process.Rules, 2);
        w.Civilizations[2].MilitaryStrength = 40; w.Civilizations[1].Treaties[2].Embassy = true;
        w.Civilizations[2].GovernmentScore[(int)Government.Despotism] = 20;
        var report = Reports(f).PrepareEmbassy(1, 2, "report"); random.RequireChoicesConsumed();
        Equal("President", report.Contact.Title); Equal(Government.Despotism, report.Government);
        Equal(true, w.Civilizations[2].Flags.GovernmentChanged); Equal(1, f.GovernmentNotices.Count);
        Equal(true, w.Diplomacy.OpeningEvaluationActive);
        SinglePlayerIntelligence.Text(report); Equal(1, f.GovernmentNotices.Count);
    }

    private static void DiplomaticReportRetainedSession()
    {
        foreach (bool cancel in new[] { false, true })
        {
            using var runtime = new SessionRuntime(new(), new(733));
            var f = new GameplayFixture(data: new(runtime.Process, runtime.World));
            var w = f.World; w.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
            w.Multiplayer.LocalHuman = 1; w.Globals.GameOptions.Diplomacy = false;
            w.Civilizations[1].Treaties[2].Embassy = true;
            w.Diplomacy.AskedEmissary = w.Diplomacy.OpeningEvaluationActive = w.Diplomacy.InitialEvaluationDone = false;
            w.Diplomacy.EmissaryResponse = 0; w.Multiplayer.Saved.AutoplayActive = false;
            w.Civilizations[2].UnitsActive[UnitTypeIds.NuclearMissile] = 0;
            w.Civilizations[2].AggressionCounter[1] = 9;
            w.Names[2].Tribe = "Report target";
            CustomCivilizationNames(w, runtime.Process.Rules, 2);
            int preparations = 0;
            var presentation = new SinglePlayerIntelligence(f.Services.Research.Reports, c => new((ulong)c), () => "session-report",
                () => { Equal(true, w.Civilizations[2].Treaties[1].NuclearThreat); ++preparations; runtime.Publish(); });
            runtime.RegisterCommand(new(new(1, "test.intelligence", "Retained intelligence", AccessClass.Player,
                new([]), new([new("accepted", ValueKind.Boolean)])), (_, _, _) => new(),
                _ => new EmissaryOperation(f.Services.Research.Emissaries.Begin(1, 2, null, "report-reception"),
                    c => new((ulong)c), presentation.Emissary)));
            runtime.BeginClientSession(new()); var actor = SessionClient(runtime); var other = SessionClient(runtime, 2);
            var initiator = SessionClient(runtime, 3);
            var command = initiator.Submit(new("test.intelligence", new([]))).Correlation.Command;
            Equal(true, runtime.AdvanceOne());
            var receive = RequiredInteraction(actor, command);
            w.Civilizations[2].UnitsActive[UnitTypeIds.NuclearMissile] = 1;
            Equal(true, actor.Reply(receive, 2).Accepted); Equal(true, runtime.AdvanceOne());
            var report = RequiredInteraction(actor, command);
            Equal(true, RequiredResult(actor, command).Interaction!.Spec.Prompt.Contains("Report target", StringComparison.Ordinal));
            Equal(null, RequiredResult(initiator, command).Interaction);
            Equal(null, other.Result(command));
            Equal(true, w.Civilizations[2].Treaties[1].NuclearThreat);
            w.Civilizations[2].AggressionCounter[1] = 10;
            for (int i = 0; i < 4; ++i)
            { Equal(false, runtime.AdvanceOne()); Equal(report, RequiredInteraction(actor, command)); }
            Equal((byte)10, w.Civilizations[2].AggressionCounter[1]); Equal(1, preparations);
            Equal(false, other.Reply(report, 0).Accepted);
            if (cancel) Equal(true, actor.Cancel(command).Accepted);
            else Equal(true, actor.Reply(report, 0).Accepted);
            Equal(true, runtime.AdvanceOne());
            // Closing or cancelling intelligence returns to the still-pending reception.
            receive = RequiredInteraction(actor, command);
            Equal(true, actor.Reply(receive, 1).Accepted); Equal(true, runtime.AdvanceOne());
            Equal(CommandStatus.Completed, RequiredResult(initiator, command).Status);
            Equal(true, w.Civilizations[2].Treaties[1].NuclearThreat);
            // Returning to reception is a new A08 operation, independently of repainting.
            Equal((byte)0, w.Civilizations[2].AggressionCounter[1]);
            Equal(false, runtime.AdvanceOne()); f.F.Consumed();
        }
    }

    private static void DiplomaticReportEmbassyMission()
    {
        using var runtime = new SessionRuntime(new(), new(734));
        var f = new GameplayFixture(data: new(runtime.Process, runtime.World)); var w = f.World;
        w.Globals.HumanPlayers = CivilizationSet.Only(1); w.Multiplayer.LocalHuman = 1;
        w.Multiplayer.Saved.AutoplayActive = false;
        w.Civilizations[1].Treaties[2].Embassy = false; w.Diplomacy.OpeningEvaluationActive = false;
        w.Civilizations[2].UnitsActive[UnitTypeIds.NuclearMissile] = 1;
        f.Data.Unit(0).Type = new(47); f.Data.Unit(0).MovesUsed = 0;
        var presentation = new SinglePlayerIntelligence(f.Services.Research.Reports, c => new((ulong)c), () => "embassy-report", runtime.Publish);
        runtime.RegisterCommand(new(new(1, "test.embassy-report", "Embassy visit", AccessClass.Player, new([]), new([])),
            (_, _, _) => new(), _ => new CityMissionOperation(f.Services.Missions.Cities.Begin(0, new(0), 77, "embassy"),
                c => new((ulong)c), presentation.Embassy, _ => throw new InvalidOperationException("No capture"))));
        runtime.BeginClientSession(new()); var actor = SessionClient(runtime); var victim = SessionClient(runtime, 2);
        var initiator = SessionClient(runtime, 3);
        var command = initiator.Submit(new("test.embassy-report", new([]))).Correlation.Command;
        Equal(true, runtime.AdvanceOne());
        Equal(true, actor.Reply(RequiredInteraction(actor, command), (int)CityMission.Embassy).Accepted);
        Equal(true, runtime.AdvanceOne()); var report = RequiredInteraction(actor, command);
        Equal(true, w.Civilizations[1].Treaties[2].Embassy); Equal(true, w.Civilizations[2].Treaties[1].NuclearThreat);
        Equal((byte)0, f.Data.Unit(0).MovesUsed); w.Civilizations[2].AggressionCounter[1] = 10;
        Equal(false, runtime.AdvanceOne()); Equal(report, RequiredInteraction(actor, command));
        Equal(false, victim.Reply(report, 0).Accepted); Equal(true, actor.Cancel(command).Accepted);
        Equal(true, runtime.AdvanceOne()); Equal(CommandStatus.Completed, RequiredResult(initiator, command).Status);
        Equal((byte)1, f.Data.Unit(0).MovesUsed); Equal(true, f.Data.Unit(0).Token.Occupied);
        Equal((byte)10, w.Civilizations[2].AggressionCounter[1]);
        Equal(true, w.Civilizations[2].Treaties[1].NuclearThreat); f.F.Consumed();
    }
}
