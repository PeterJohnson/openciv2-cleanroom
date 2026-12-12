using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Content;

public static partial class ClassicContent
{
    /// <summary>Admit the complete bundled playable profile before publishing it.
    /// Representative semantic values exercise every registered fragment's parameter
    /// contract; no game, random source, filesystem or execution capability is involved.
    /// This stronger profile is not imposed on unrelated partial scenario packages.</summary>
    public static void Validate(ResolvedPack pack)
    {
        var rules = NativeRules.Load(pack).Input.Definitions;
        _ = EventEditorHelp.Read(pack, complete: true);
        if (DesktopForm.Leader(pack, "Leader") is null || DesktopForm.Graphics(pack, new(false, true, false, true, false, true)) is null)
        { throw new ContentException("missing-form", "messages", "The bundled profile requires leader and graphics forms"); }
        var globals = ScenarioGlobalRules.Read(pack);
        if (globals.Count != CosmicConversion.Count || globals.Any(row => string.IsNullOrWhiteSpace(row.Help)))
        { throw new ContentException("missing-help", "helpTopics", "The bundled profile requires help for each global rule"); }
        _ = NativeCityContent.LoadNames(pack, rules, OpenCiv2.Base.TextComparison.AsciiNameEqual);
        _ = NativeCityContent.LoadPreferences(pack, rules, OpenCiv2.Base.TextComparison.AsciiNameEqual);
        if (NativeEventContent.Load(pack, rules, new(Enumerable.Range(0, 8).Select(i => "civilization " + i))).Events.Count != 0)
        { throw new ContentException("invalid-content", "events", "The bundled generated profile declares no scenario events"); }
        _ = NativeEncyclopediaContent.Load(pack, rules);
        _ = new NativeEncyclopediaTextSource(pack).Load(rules);
        _ = NativeCouncilContent.Load(pack);
        _ = new NativeMenuContent(pack);
        _ = new ScenarioBriefingContent(pack, ScenarioId).Render("world", 10, "4000 BC", "2000 AD");
        var credits = new NativeCreditsContent(pack);
        foreach (string id in NativeCreditsContent.StandardIds)
        {
            if (credits.Find(id) is not { Blocks.Count: > 0 })
            { throw new ContentException("missing-credits", id, "Bundled profile requires all four credit documents"); }
        }
        foreach (var kind in Enum.GetValues<ForeignTextKind>())
        { _ = new NativeForeignText(pack).Read(kind, new(Name: "value", Number: "value", Title: "value", Leader: "value", Attitude: "value", Treaty: "value", Government: "value", Capital: "value", Items: "value", Wonder: "value", Category: "value", Epoch: "value")); }
        foreach (var kind in Enum.GetValues<UnitActionTextKind>())
        { _ = new NativeUnitActionText(pack).Read(kind, new(Action: "value", Adjective: "value", Advance: "value", Attitude: "value", City: "value", Destination: "value", Name: "value", Number: "value", Other: "value", Reason: "value", Text: "value", Unit: "value", X: "value", Y: "value", Year: "value")); }
        foreach (var kind in Enum.GetValues<SpaceshipTextKind>())
        { _ = new NativeSpaceshipText(pack).Read(kind, new(Adjective: "value", Leader: "value", Plural: "value", Number: "value", ArrivalYear: 2000)); }
        foreach (var kind in Enum.GetValues<ResearchTextKind>())
        { _ = new NativeResearchText(pack).Read(kind, new(Name: "value", Prerequisite: "value", Number: "value", Civilization: "value", Path: "value")); }
        foreach (var kind in Enum.GetValues<DiplomacyTextKind>())
        { _ = new NativeDiplomacyText(pack).Read(kind, new(Advance: "value", Alliance: "value", City: "value", Consequence: "value", Government: "value", Name: "value", Number: "value", Other: "value", Payment: "value", Price: "value", Second: "value", Target: "value", Treaty: "value", Wonder: "value")); }
        foreach (var kind in Enum.GetValues<ResearchInformationKind>())
        { _ = new NativeResearchInformationText(pack).Read(kind, new(Name: "value", Range: "value", Items: "value", Civilization: "value", Source: "value", Count: "value", Value: "value", City: "value", Advance: "value", Prerequisite: "value", Cost: "value", Attack: "value", Defense: "value", Hitpoints: "value", Firepower: "value", Movement: "value", Upkeep: "value")); }
        foreach (var kind in Enum.GetValues<AudienceTextKind>())
        { _ = new NativeAudienceText(pack).Read(kind, new(Advance: "value", Attitude: "value", City: "value", Leader: "value", Name: "value", Number: "value", Target: "value", Title: "value", Unit: "value", Wonder: "value")); }
        foreach (var kind in Enum.GetValues<ProductionTextKind>())
        { _ = new NativeProductionText(pack).Read(kind, new(Adjective: "value", City: "value", Name: "value", Number: "value", Percent: "value", Previous: "value", Price: "value", Size: "value", Stock: "value", Text: "value", Treasury: "value", Turns: "value", Unit: "value")); }
        foreach (var kind in Enum.GetValues<MovementTextKind>())
        { _ = new NativeMovementText(pack).Read(kind, new(Adjective: "value", Advance: "value", Argument0: "value", Argument1: "value", Argument2: "value", Argument3: "value", Cargo: "value", City: "value", Demand: "value", Home: "value", Loser: "value", Name: "value", Number: "value", Remaining: "value", Return: "value", Text: "value", Unit: "value", Winner: "value", Wonder: "value", X: "value", Y: "value")); }
        foreach (var kind in Enum.GetValues<CityNoticeTextKind>())
        { _ = NativeCityNoticeText.Read(pack, kind, new(City: "value", Item: "value", Previous: "value", Detail: "value", Government: "value", Gold: "value", Adjective: "value", Plural: "value", ArrivalYear: 2000)); }
        foreach (var kind in Enum.GetValues<TurnNoticeTextKind>())
        { _ = NativeTurnNoticeText.Read(pack, kind, new(First: "value", Second: "value", City: "value", Adjective: "value", Plural: "value", Count: "value", X: "value", Y: "value")); }
        foreach (var kind in Enum.GetValues<GovernmentTextKind>())
        { _ = NativeGovernmentText.Read(pack, kind, new(Current: "value", Proposed: "value")); }
        foreach (var kind in Enum.GetValues<TutorialTextKind>())
        { _ = NativeTutorialText.Read(pack, kind, new("advance", "details")); }
        foreach (var kind in Enum.GetValues<EndingKind>())
        { _ = NativeEndingText.Read(pack, kind, new("ruler", "advance", "launch", "arrival", "population", "civilization")); }
        foreach (var kind in Enum.GetValues<RateTextKind>())
        {
            for (int hold = 0; hold <= 3; ++hold)
            { _ = NativeRateText.Read(pack, kind, new("government", 3, 4, 3, 1, 1, 1, 1, 10, hold)); }
        }
        _ = NativeThroneContent.Load(pack);
        _ = NativeEspionageText.Missions(pack);
        _ = NativeEspionageText.Revolt(pack);
        _ = NativeCalendarText.Format(pack, -4000, false);
        _ = NativeCalendarText.Format(pack, 2000, false);
        for (int month = 0; month < 12; ++month)
        { _ = NativeCalendarText.Format(pack, 24000 + month, true); }
        _ = new NativeRansomText(pack).Read(new(0, 0));
        var advice = new NativeProductionAdviceText(pack);
        foreach (var unit in rules.Units)
        { _ = advice.Read(true, RuleText.Display(unit.Identity.Name), false); }
        for (int i = 1; i < rules.Improvements.Count; ++i)
        { _ = advice.Read(false, RuleText.Display(rules.Improvements[i].Identity.Name), i >= 39); }
        _ = advice.Read(false, "renamed item", false);
    }
}
