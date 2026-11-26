using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void CustomCivilizationNames(GameState world, RuleState rules, int owner)
    {
        var leader = rules.Leaders[world.Civilizations[owner].Tribe];
        leader.LeaderName = leader.LeaderName with { Custom = true };
        leader.Plural = leader.Plural with { Custom = true };
        leader.Adjective = leader.Adjective with { Custom = true };
        foreach (var titles in leader.Titles)
        { for (int gender = 0; gender < titles.Length; ++gender) { titles[gender] = titles[gender] with { Custom = true }; } }
    }

    // F02/F03/P04: markers, not empty-string fallbacks, select saved versus installed text.
    private static void CivilizationTextMarkersAndReload()
    {
        var process = new ProcessContext(); var world = new GameState(process); var rules = process.Rules;
        world.Civilizations[4].Tribe = 7; world.Civilizations[4].Government = Government.Monarchy;
        world.Names[4] = new() { Leader = "Saved ruler", Tribe = "Saved plural", Adjective = "Saved adjective" };
        var stored = world.Names[4];
        var leader = rules.Leaders[7];
        leader.LeaderName = new("Installed ruler"); leader.Plural = new("Installed plural"); leader.Adjective = new("Installed adjective");
        leader.Titles[2][0] = new("King"); leader.Titles[2][1] = new("Queen");
        Equal("Installed ruler", CivilizationText.Leader(world, rules, 4));
        Equal("Installed plural", CivilizationText.Plural(world, rules, 4));
        Equal("Installed adjective", CivilizationText.Adjective(world, rules, 4));
        Equal("King", CivilizationText.Title(world, rules, 4));
        world.Civilizations[4].Flags.FemaleLeader = true;
        Equal("Queen", CivilizationText.Title(world, rules, 4));
        CustomCivilizationNames(world, rules, 4);
        Equal("Saved ruler", CivilizationText.Leader(world, rules, 4));
        Equal("Saved plural", CivilizationText.Plural(world, rules, 4));
        Equal("Saved adjective", CivilizationText.Adjective(world, rules, 4));
        Equal("", CivilizationText.Title(world, rules, 4)); // Empty custom text remains meaningful.
        leader.Plural = new("Only plural changed");
        Equal("Only plural changed", CivilizationText.Plural(world, rules, 4));
        Equal("Saved ruler", CivilizationText.Leader(world, rules, 4));
        var replacement = new RuleState(); replacement.Leaders[7].Plural = new("Reloaded plural");
        rules.SwapContents(replacement);
        Equal("Reloaded plural", CivilizationText.Plural(world, rules, 4));
        Equal(RuleText.Nil, CivilizationText.Leader(world, rules, 4));
        Equal(stored, world.Names[4]);
        world.Civilizations[4].Government = (Government)255;
        Equal("Reloaded plural", CivilizationText.Plural(world, rules, 4)); // No unrelated title read.
    }

    // P07: report preparation captures names before appraisal; immutable results survive reload.
    private static void DiplomaticInstalledNames()
    {
        var f = new StanceFixture(); var world = f.World; var rules = f.Data.Process.Rules;
        world.Civilizations[2].Tribe = 7; world.Civilizations[3].Tribe = 8;
        world.Civilizations[2].Government = Government.Monarchy; world.Civilizations[2].Flags.FemaleLeader = true;
        world.Civilizations[3].Government = Government.Republic;
        world.Globals.CivsAlive = CivilizationSet.Only(1).With(2).With(3);
        world.Civilizations[2].Treaties[3].Contact = true;
        rules.Leaders[7].LeaderName = new("Ada"); rules.Leaders[7].Plural = new("Highlanders");
        rules.Leaders[7].Titles[2][1] = new("Queen");
        rules.Leaders[8].LeaderName = new("Bea"); rules.Leaders[8].Plural = new("Islanders");
        rules.Leaders[8].Titles[5][0] = new("Consul");
        var report = Reports(f).PrepareEmbassy(1, 2, "names");
        Equal(("Queen", "Ada", "Highlanders"), (report.Contact.Title, report.Contact.Leader, report.Contact.Name));
        var relation = report.Relations.Single(); Equal(("Consul", "Bea", "Islanders"), (relation.Title, relation.Leader, relation.Name));
        rules.Leaders[7].Plural = new("Changed");
        Equal("Highlanders", report.Contact.Name);
        Equal("Changed", Reports(f).PrepareEmbassy(1, 2, "refresh-names").Contact.Name);
        Equal("", world.Names[2].Tribe);
    }

    // P07: the session publishes resolved headings while preserving observer isolation and pure reads.
    private static void AdvisorInstalledNames()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); ProductionRules(f); NoAdvisorCalculation(f);
        var rules = f.Runtime.Process.Rules; f.World.Civilizations[1].Tribe = 7;
        var leader = rules.Leaders[7]; leader.LeaderName = new("Ada"); leader.Plural = new("Highlanders");
        leader.Titles[(int)Government.Monarchy][0] = new("Monarch");
        var report = PrepareAdvisor<CityStatusReport>(f, AdvisorKind.CityStatus);
        Equal(("Highlanders", "Monarch", "Ada"), (report.Heading.Civilization, report.Heading.RulerTitle, report.Heading.Ruler));
        ulong draws = f.F.Game.F.Life.Random.Draws;
        leader.LeaderName = new("Later ruler");
        Equal(report, f.Player.ObserveAdvisor(AdvisorKind.CityStatus)!.Report);
        Equal(null, f.Other.ObserveAdvisor(AdvisorKind.CityStatus));
        Equal(draws, f.F.Game.F.Life.Random.Draws);
        Equal("Later ruler", PrepareAdvisor<CityStatusReport>(f, AdvisorKind.CityStatus).Heading.Ruler);
        f.Done();
    }

    // V05: the retained offer captures installed names; later greetings resolve their own live text.
    private static void EmissaryInstalledNames()
    {
        var f = new AllyHelpFixture([GreetingChoice()]); var world = f.World;
        world.Civilizations[2].Tribe = 7;
        var leader = f.Data.Process.Rules.Leaders[7];
        leader.LeaderName = new("Installed ruler"); leader.Plural = new("Installed people"); leader.Adjective = new("Installed adjective");
        leader.Titles[(int)world.Civilizations[2].Government][1] = new("Installed title");
        using var operation = f.Receive();
        var question = (EmissaryDecision.Receive)operation.Resume()!;
        var speaker = question.Offer.Counterpart;
        Equal(("Installed ruler", "Installed people", "Installed adjective", "Installed title"),
            (speaker.Leader, speaker.Plural, speaker.Adjective, speaker.Title));
        leader.LeaderName = new("Later ruler");
        Equal(null, operation.Resume(0));
        Equal("Installed ruler", speaker.Leader);
        Equal("Later ruler", f.Notices.Single().Counterpart.Leader);
        f.Random.RequireChoicesConsumed();
    }
}
