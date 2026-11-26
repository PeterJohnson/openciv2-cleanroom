using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void InstalledPartyNames(GameState world, RuleState rules)
    {
        world.Civilizations[1].Tribe = 7; world.Civilizations[2].Tribe = 8;
        rules.Leaders[7].Plural = new("Alders"); rules.Leaders[7].Adjective = new("Alder");
        rules.Leaders[8].Plural = new("Birches"); rules.Leaders[8].Adjective = new("Birch");
        world.Names[1].Tribe = world.Names[2].Tribe = "Unused custom plural";
        world.Names[1].Adjective = world.Names[2].Adjective = "Unused custom adjective";
    }

    // V04 §4: warning text is captured at opening; post-reply notices use current identities.
    private static void AttackInstalledNamesAndLiveNotice()
    {
        var f = new AttackFixture(); var world = f.World; var rules = f.Data.Process.Rules;
        InstalledPartyNames(world, rules); world.Civilizations[1].Government = Government.Republic;
        using var operation = f.Begin(); var warning = operation.Resume()!;
        Equal(("Alders", "Birch"), (warning.Actor.Plural, warning.Victim.Adjective));
        rules.Leaders[8].Plural = new("Renamed Birches");
        Equal(warning, operation.Resume()); Equal("Birches", warning.Victim.Plural);
        Equal(null, operation.Resume(1)); Equal(false, operation.Blocked);
        var notice = f.Notices.Single(); Equal(AttackNoticeKind.Hawks, notice.Kind);
        Equal("Renamed Birches", notice.Victim.Plural);
        Equal(true, world.Civilizations[1].Treaties[2].Peace); // Permission did not declare war.
        Equal("Unused custom plural", world.Names[2].Tribe);
    }

    // V03 §§9–10: source, recipient and completion identities come from installed names.
    private static void ResearchInstalledNamesAndRetainedCompletion()
    {
        var grant = new GrantFixture(); InstalledPartyNames(grant.World, grant.Data.Process.Rules);
        grant.World.Globals.CivsAlive = grant.World.Globals.CivsAlive.With(2);
        grant.World.Civilizations[1].Treaties[2].Embassy = true;
        grant.Grant(c: 2, source: 1);
        var acquired = grant.Acquisitions.Single();
        Equal(("Birches", "Alders"), (acquired.CivilizationName, acquired.SourceName));
        var f = new ResearchFlowFixture(); var world = f.World;
        InstalledPartyNames(world, f.Rules); f.Enable(0, 18); world.Civilizations[1].Researching = 18;
        using var operation = f.Flow.Complete(1, 0, "named-completion");
        var choice = (ResearchChoiceNotice)operation.Resume()!;
        Equal(0, f.Grant.Acquisitions.Count); var completed = f.Completions.Single();
        Equal("Alder", completed.Adjective); Equal(true, world.Civilizations[1].Advances.Contains(18));
        f.Rules.Leaders[7].Adjective = new("Later adjective");
        Equal(choice, operation.Resume()); Equal("Alder", completed.Adjective);
        operation.Resume(new(choice.Options[0].Identity)); Equal(true, operation.Finished);
        Equal("Unused custom adjective", world.Names[1].Adjective);
        // A Library source names the wonder, not civilization zero or a negative slot.
        var library = new GrantFixture(); InstalledPartyNames(library.World, library.Data.Process.Rules);
        library.Grant(source: -1);
        Equal("Building 43", library.Acquisitions.Single().SourceName);
        Equal("Alders", library.Acquisitions.Single().CivilizationName);
    }

    // V06 §11: human pretext retains both parties while the reply changes actual relations.
    private static void IncidentInstalledNamesAndRetainedPretext()
    {
        var f = new IncidentFixture(); var world = f.World; var rules = f.Data.Process.Rules;
        InstalledPartyNames(world, rules); f.Treaty(); world.Globals.HumanPlayers = CivilizationSet.Only(2);
        var operation = f.Incidents.Begin(1, 2, "named-pretext"); var pretext = operation.Resume()!;
        Equal(("Alders", "Birch"), (pretext.Actor.Plural, pretext.Victim.Adjective));
        rules.Leaders[7].Plural = new("Later Alders");
        Equal(pretext, operation.Resume()); Equal("Alders", pretext.Actor.Plural);
        Equal(null, operation.Resume(1)); Equal(true, operation.Completed);
        Equal(true, world.Civilizations[2].Treaties[1].War); Equal((short)100, world.Civilizations[2].LastContactTurn[1]);
        f.Random.RequireChoicesConsumed();
    }

    private sealed class NamedMapEffects : INegotiatedMapEffects
    {
        public DiplomaticParty? Grantor;
        public int Publications;
        public void Accepted(int requester, DiplomaticParty grantor) { Equal(1, requester); Grantor = grantor; }
        public void Publish() => ++Publications;
        public void RedrawMaps(int localHuman) { }
    }

    // V04/W03: actual treaty appraisal and map publication keep resolved names without rewriting storage.
    private static void NegotiatedInstalledNamesAndEffects()
    {
        var f = new StanceFixture(); var world = f.World; var rules = f.Data.Process.Rules;
        InstalledPartyNames(world, rules); List<NegotiatedTreatyNotice> notices = [];
        var treaties = new NegotiatedTreaties(world, rules, f.Stance, notices.Add);
        treaties.SignPeace(1, 2, "named-peace");
        Equal(("Alders", "Birch"), (notices.Single().Actor.Plural, notices.Single().Other.Adjective));
        Equal(true, world.Civilizations[1].Treaties[2].Peace);
        var effects = new NamedMapEffects(); var maps = new NegotiatedMaps(world, rules, effects);
        world.Map.TileAt(new(8, 6)).RevealedTo = CivilizationSet.Only(2);
        rules.Leaders[8].Plural = new("Changed Birches");
        Equal(null, maps.Exchange(1, 2)); Equal("Changed Birches", effects.Grantor!.Plural);
        Equal(true, world.Map.TileAt(new(8, 6)).RevealedTo.Contains(1)); Equal(1, effects.Publications);
        Equal("Birches", notices.Single().Other.Plural); Equal("Unused custom plural", world.Names[2].Tribe);
    }
}
