using System.Text.Json;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;

if (args is ["--embed-sounds", string scn, .. var names])
{
    var campaign = ClassicFiles.DecodeStoredSave(File.ReadAllBytes(scn));
    StoredEvent Trigger(string leaf)
    {
        var fields = new OpenCiv2.Base.OwnedList<byte>?[35];
        fields[34] = new(System.Text.Encoding.ASCII.GetBytes(leaf));
        var values = new OpenCiv2.Core.State.EventValues
        {
            Trigger = OpenCiv2.Core.State.EventTrigger.ScenarioLoaded,
            Actions = new() { PlayWaveFile = true, JustOnce = true }
        };
        return new(StateConversion.ToStored(values) with { WaveFile = 1 }, new(fields));
    }
    using var embedded = new FileStream(scn + ".embedded", FileMode.CreateNew);
    embedded.Write(ClassicFiles.EncodeStoredSave(campaign with { Events = new(names.Select(Trigger)) }));
    return 0;
}

if (args is ["--desktop-artwork", string destination])
{
    var fixture = FoundationSuite.DesktopArtworkFixture();
    Directory.CreateDirectory(destination);
    using var output = new FileStream(Path.Combine(destination, "art.scn"), FileMode.CreateNew);
    output.Write(fixture.Scenario);
    using var rules = new StreamWriter(new FileStream(Path.Combine(destination, "RULES.TXT"), FileMode.CreateNew));
    rules.Write(fixture.Rules);
    using var labels = new StreamWriter(new FileStream(Path.Combine(destination, "LABELS.TXT"), FileMode.CreateNew));
    labels.Write(fixture.Labels);
    Console.WriteLine(fixture.Observer);
    return 0;
}

if (args is ["--desktop-creation-event", string eventInput, string eventOutput, string eventRules, string eventCatalog, .. var eventOptions]
    && (eventOptions.Length == 0 || eventOptions is ["intelligence"]))
{
    var fixture = FoundationSuite.DesktopScenarioCreationEvent(File.ReadAllBytes(eventInput), ClassicText.DecodeWindows1252(File.ReadAllBytes(eventRules), eventRules), eventOptions.Length != 0);
    using var output = new FileStream(eventOutput, FileMode.CreateNew); output.Write(fixture.Save);
    using var catalog = new StreamWriter(new FileStream(eventCatalog, FileMode.CreateNew)); catalog.Write(fixture.Events);
    using var rules = new FileStream(eventCatalog + ".rules.json", FileMode.CreateNew); rules.Write(fixture.Rules.Rules.ToArray());
    using var mapping = new FileStream(eventCatalog + ".mapping.json", FileMode.CreateNew); mapping.Write(fixture.Rules.Compatibility.ToArray());
    return 0;
}
if (args is ["--native-event-summary", string nativeWorld])
{
    var world = NativeWorldCodec.Decode(File.ReadAllBytes(nativeWorld)).World;
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        Turn = world.Globals.Turn,
        Gold = Enumerable.Range(0, 8).Select(c => world.Civilizations[c].Gold).ToArray(),
        Units = Enumerable.Range(0, world.Entities.Units.End).Where(i => world.Entities.Units.Storage[i].Token.Occupied)
            .Select(i => new
            {
                Slot = i,
                Token = world.Entities.Units.Storage[i].Token.Value,
                Type = world.Entities.Units.Storage[i].Type.Value,
                Owner = world.Entities.Units.Storage[i].Owner.Value
            }).ToArray(),
        Consumed = world.Events.Collection.Capture().Events.Select(e => e.Values.Actions.Consumed).ToArray()
    }));
    return 0;
}

if (args is ["--desktop-nuclear", string nuclearSource, string nuclearOutput, string deliveryMode]
    && deliveryMode is "defended" or "undefended" or "defended-sdi" or "undefended-sdi")
{
    using var output = new FileStream(nuclearOutput, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopNuclearGame(File.ReadAllBytes(nuclearSource), deliveryMode.StartsWith("defended", StringComparison.Ordinal),
        deliveryMode.EndsWith("-sdi", StringComparison.Ordinal)));
    return 0;
}

if (args is ["--desktop-defeat", string defeatSource, string defeatOutput, string defenseMode] && defenseMode is "defended" or "undefended")
{
    using var output = new FileStream(defeatOutput, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopDefeatGame(File.ReadAllBytes(defeatSource), defenseMode == "defended"));
    return 0;
}

if (args is ["--desktop-conquest", string conquestSource, string conquestOutput, string defense] && defense is "defended" or "undefended")
{
    using var output = new FileStream(conquestOutput, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopConquestGame(File.ReadAllBytes(conquestSource), defense == "defended"));
    return 0;
}

if (args is ["--desktop-spaceship", string shipSource, string shipOutput, string shipOwner] && shipOwner is "human" or "rival")
{
    using var output = new FileStream(shipOutput, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopSpaceshipGame(File.ReadAllBytes(shipSource), shipOwner == "rival"));
    return 0;
}

if (args is ["--desktop-hook-failures", string hookSource, string hookOutput])
{
    using var output = new FileStream(hookOutput, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopHookFailureGame(File.ReadAllBytes(hookSource)));
    return 0;
}

if (args is ["--desktop-modifiers", string modifierSource, string modifierOutput])
{
    using var output = new FileStream(modifierOutput, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopModifierGame(File.ReadAllBytes(modifierSource)));
    return 0;
}

if (args is ["--desktop-city-management", string citySource, string cityOutput])
{
    using var output = new FileStream(cityOutput, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopCityManagement(File.ReadAllBytes(citySource)));
    return 0;
}

if (args is ["--desktop-premade-map", string savedTerrain, string mapOutput])
{
    using var output = new FileStream(mapOutput, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopPremadeMap(File.ReadAllBytes(savedTerrain)));
    return 0;
}

if (args is ["--desktop-creation-scenario", string creationSave, string creationScenario, string creationRules, .. var creationOptions]
    && (creationOptions.Length == 0 || creationOptions is ["intelligence"]))
{
    using var output = new FileStream(creationScenario, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopScenarioCreationEntry(File.ReadAllBytes(creationSave), File.ReadAllText(creationRules, System.Text.Encoding.Latin1), creationOptions.Length != 0));
    return 0;
}
if (args is ["--desktop-grant-scenario", string grantSave, string grantScenario, string grantRules])
{
    using var output = new FileStream(grantScenario, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopScenarioGrantEntry(File.ReadAllBytes(grantSave), File.ReadAllText(grantRules, System.Text.Encoding.Latin1)));
    return 0;
}
if (args is ["--desktop-embassy-scenario", string embassySave, string embassyScenario])
{
    using var output = new FileStream(embassyScenario, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopEmbassyScenario(File.ReadAllBytes(embassySave)));
    return 0;
}
if (args is ["--desktop-new-scenario", string entrySave, string entryScenario])
{
    using var output = new FileStream(entryScenario, FileMode.CreateNew);
    output.Write(FoundationSuite.DesktopScenarioEntry(File.ReadAllBytes(entrySave)));
    return 0;
}
if (args is ["--desktop-load-scenario", string sourceSave, string scenarioSave])
{
    using var output = new FileStream(scenarioSave, FileMode.CreateNew);
    output.Write(FoundationSuite.LoadDesktopScenario(File.ReadAllBytes(sourceSave)));
    return 0;
}

if (args is ["--local-spaceship-reference", string shipInitial, string shipLaunched])
{
    var reference = FoundationSuite.LocalSpaceshipReference();
    foreach (var (path, bytes) in new[] { (shipInitial, reference.Initial), (shipLaunched, reference.Launched) })
    {
        using var output = new FileStream(path, FileMode.CreateNew); output.Write(bytes);
    }
    return 0;
}

if (args is ["--local-scheduled-reference", string warningInitial, string warned, string endInitial, string scheduledContinued, string scheduledHall])
{
    var reference = FoundationSuite.LocalScheduledReference();
    foreach (var (path, bytes) in new[] { (warningInitial, reference.Warning), (warned, reference.Warned),
        (endInitial, reference.End), (scheduledContinued, reference.Continued), (scheduledHall, reference.Hall) })
    {
        using var output = new FileStream(path, FileMode.CreateNew); output.Write(bytes);
    }
    return 0;
}

if (args is ["--local-retirement-reference", string retirementInitial, string retirementHall])
{
    var reference = FoundationSuite.LocalRetirementReference();
    foreach (var (path, bytes) in new[] { (retirementInitial, reference.Initial), (retirementHall, reference.Hall) })
    {
        using var output = new FileStream(path, FileMode.CreateNew);
        output.Write(bytes);
    }
    return 0;
}

if (args is ["--hall-reference", string hallFile])
{
    using var output = new FileStream(hallFile, FileMode.CreateNew);
    output.Write(FoundationSuite.HallReference());
    return 0;
}

if (args is ["--local-score-reference", string scoreSaved, string scoreContinued])
{
    var reference = FoundationSuite.LocalScoreReference();
    foreach (var (path, bytes) in new[] { (scoreSaved, reference.Saved), (scoreContinued, reference.Continued) })
    {
        using var output = new FileStream(path, FileMode.CreateNew);
        output.Write(bytes);
    }
    return 0;
}

if (args is ["--local-population-reference", string populationInitial, string populationSaved, string populationContinued])
{
    var reference = FoundationSuite.LocalPopulationReference();
    foreach (var (path, bytes) in new[] { (populationInitial, reference.Initial), (populationSaved, reference.Saved),
        (populationContinued, reference.Continued) })
    {
        using var output = new FileStream(path, FileMode.CreateNew);
        output.Write(bytes);
    }
    return 0;
}

if (args is ["--local-government-reference", string anarchy, string government, string governmentContinued])
{
    var reference = FoundationSuite.LocalGovernmentReference();
    foreach (var (path, bytes) in new[] { (anarchy, reference.Initial), (government, reference.Selected),
        (governmentContinued, reference.Continued) })
    {
        using var output = new FileStream(path, FileMode.CreateNew);
        output.Write(bytes);
    }
    return 0;
}

if (args is ["--local-rates-reference", string initialRates, string savedRates, string continuedRates, string preferences])
{
    var reference = FoundationSuite.LocalRateReference();
    foreach (var (path, bytes) in new[] { (initialRates, reference.Initial), (savedRates, reference.Saved),
        (continuedRates, reference.Continued), (preferences, reference.Preferences) })
    {
        using var output = new FileStream(path, FileMode.CreateNew);
        output.Write(bytes);
    }
    return 0;
}

if (args is ["--local-play-reference" or "--desktop-production-policy-reference", string saved, string continued])
{
    var reference = args[0] == "--local-play-reference" ? FoundationSuite.LocalPlayReference()
        : FoundationSuite.DesktopProductionPolicyReference();
    using (var output = new FileStream(saved, FileMode.CreateNew))
    {
        output.Write(reference.Item1);
    }

    using (var output = new FileStream(continued, FileMode.CreateNew))
    {
        output.Write(reference.Continued);
    }

    return 0;
}

if (args is ["--local-work-reference" or "--local-city-jobs-reference", string initial, string working, string completed])
{
    var reference = args[0] == "--local-work-reference" ? FoundationSuite.LocalTerrainWorkReference()
        : FoundationSuite.LocalCityTerrainGoalReference();
    foreach (var (path, bytes) in new[] { (initial, reference.Item1), (working, reference.Item2), (completed, reference.Item3) })
    {
        using var output = new FileStream(path, FileMode.CreateNew);
        output.Write(bytes);
    }
    return 0;
}

if (args is ["--local-commodity-reference", string commodityInitial, string commodityQueried, string commodityReloaded])
{
    var reference = FoundationSuite.LocalCommodityReference();
    foreach (var (path, bytes) in new[] { (commodityInitial, reference.Initial), (commodityQueried, reference.Queried), (commodityReloaded, reference.Reloaded) })
    {
        using var output = new FileStream(path, FileMode.CreateNew); output.Write(bytes);
    }
    return 0;
}

if (args is ["--local-human-notices-reference", string noticeInitial, string noticeCompleted, string noticeContinued])
{
    var reference = FoundationSuite.LocalHumanNoticesReference();
    foreach (var (path, bytes) in new[] { (noticeInitial, reference.Initial), (noticeCompleted, reference.Completed), (noticeContinued, reference.Continued) })
    {
        using var output = new FileStream(path, FileMode.CreateNew); output.Write(bytes);
    }
    return 0;
}

if (args is ["--local-unit-orders-reference", string ordersSleeping, string ordersHomed, string ordersContinued])
{
    var reference = FoundationSuite.LocalUnitOrdersReference();
    foreach (var (path, bytes) in new[] { (ordersSleeping, reference.Sleeping), (ordersHomed, reference.Homed), (ordersContinued, reference.Continued) })
    {
        using var output = new FileStream(path, FileMode.CreateNew); output.Write(bytes);
    }
    return 0;
}

if (args is ["--local-disband-reference", string disbanded, string disbandContinued])
{
    var reference = FoundationSuite.LocalDisbandReference();
    foreach (var (path, bytes) in new[] { (disbanded, reference.Disbanded), (disbandContinued, reference.Continued) })
    {
        using var output = new FileStream(path, FileMode.CreateNew); output.Write(bytes);
    }
    return 0;
}

string report = FoundationSuite.RunJson(typeof(Program).Assembly);
Console.WriteLine(report);
using var parsed = JsonDocument.Parse(report);
return parsed.RootElement.GetProperty("Passed").GetBoolean() ? 0 : 1;
