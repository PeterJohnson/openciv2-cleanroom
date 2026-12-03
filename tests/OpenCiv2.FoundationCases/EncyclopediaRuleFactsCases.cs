using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using OpenCiv2.Query;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void EncyclopediaUnitStatistics()
    {
        // P08 §11: independent signed-byte/truncation boundaries. These are display
        // facts, not instance damage, movement points or a gameplay calculation result.
        foreach (var (raw, signed, hp, movement, cost) in new (byte, int, int, int, int?)[] {
            (0, 0, 0, 0, 0), (1, 1, 0, 0, 10), (9, 9, 0, 3, 90), (10, 10, 1, 3, 100),
            (11, 11, 1, 3, 110), (127, 127, 12, 42, 1270), (128, -128, -12, -42, null),
            (129, -127, -12, -42, null), (246, -10, -1, -3, null), (255, -1, 0, 0, null) })
        {
            var rules = new RuleDefinitions(); var units = rules.Units.ToArray();
            units[61] = new()
            {
                Identity = new("unit.last", "Custom unit"),
                Attack = raw,
                Defense = raw,
                HitPoints = raw,
                Firepower = raw,
                Movement = raw,
                CostRows = raw,
                Prerequisite = (AdvanceReference)0
            };
            rules = rules with { Units = new(units), Cosmic = rules.Cosmic with { RoadMovementMultiplier = 17 } };
            var facts = EncyclopediaRuleFacts.Unit(rules, 61);
            Equal(new RuleName("unit.last", "Custom unit"), facts.Name); Equal(0, facts.Prerequisite);
            Equal(signed, facts.Attack); Equal(signed, facts.Defense); Equal(signed, facts.Firepower);
            Equal(hp, facts.HitPoints); Equal(movement, facts.Movement); Equal(cost, facts.Cost);
        }
        Equal(null, EncyclopediaRuleFacts.Unit(new(), 0).Prerequisite);
    }

    private static void EncyclopediaBuildingStatistics()
    {
        var rules = new RuleDefinitions(); var buildings = rules.Improvements.ToArray();
        buildings[38] = new()
        {
            Identity = new("building.last", "Custom facility"),
            CostRows = 128,
            Upkeep = 255,
            Prerequisite = (AdvanceReference)99
        };
        buildings[39] = buildings[38] with { CostRows = 255, Prerequisite = AdvanceReference.None };
        var expirations = rules.WonderObsolescence.ToArray(); expirations[0] = (AdvanceReference)0; expirations[27] = (AdvanceReference)99;
        rules = rules with { Improvements = new(buildings), WonderObsolescence = new(expirations) };
        Equal(new EncyclopediaImprovementFacts(buildings[38].Identity, 99, 1280, 255, null), EncyclopediaRuleFacts.Improvement(rules, 38));
        Equal(new EncyclopediaImprovementFacts(buildings[39].Identity, null, 2550, 255, null), EncyclopediaRuleFacts.Improvement(rules, 39));
        Equal(99, EncyclopediaRuleFacts.Improvement(rules, 66).Expiration);
        for (int i = 0; i < 28; ++i) { expirations[i] = (AdvanceReference)(i + 1); }
        rules = rules with { WonderObsolescence = new(expirations) };
        for (int i = 39; i <= 66; ++i) { Equal(i - 38, EncyclopediaRuleFacts.Improvement(rules, i).Expiration); }
        expirations[0] = AdvanceReference.Never;
        Equal(null, EncyclopediaRuleFacts.Improvement(rules with { WonderObsolescence = new(expirations) }, 39).Expiration);
    }

    private static RuleDefinitions EncyclopediaTerrainRules()
    {
        var rules = new RuleDefinitions();
        return rules with
        {
            Terrain = new(rules.Terrain.Select((r, i) => r with
            { Identity = new("terrain." + i, "Name " + i), Work = i < 11 ? new() : null }))
        };
    }
    private static void EncyclopediaTerrainStatistics()
    {
        var rules = EncyclopediaTerrainRules(); var terrain = rules.Terrain.ToArray();
        terrain[2] = terrain[2] with
        {
            MovementCost = 255,
            Food = 128,
            Shields = 127,
            Trade = 255,
            Work = new(new(TerrainResult.ImproveInPlace, 3, 8), new((TerrainResult)0, 7, 128), (TerrainResult)10)
        };
        rules = rules with { Terrain = new(terrain) };
        var grass = EncyclopediaRuleFacts.Terrain(rules, 2);
        Equal(-1, grass.Movement); Equal(new EncyclopediaYields(-128, 0, -1), grass.Yields);
        Equal(new EncyclopediaTerrainWork(null, 3, 8), grass.Irrigation);
        Equal(new EncyclopediaTerrainWork(0, null, null), grass.Mining); Equal(10, grass.Transformation);
        Equal(new EncyclopediaRoadFacts(1, 3, 1), grass.Roads); Sequence(new[] { 13 }, grass.Resources);
        foreach (var (factor, bonus) in new (byte, int)[] { (0, 0), (1, 0), (2, 0), (3, 50), (4, 100), (5, 150), (6, 200), (7, 0), (255, 0) })
        {
            terrain[0] = terrain[0] with { DefenseFactor = factor };
            Equal(bonus, EncyclopediaRuleFacts.Terrain(rules with { Terrain = new(terrain) }, 0).DefenseBonusPercent);
        }
        for (int i = 0; i < 11; ++i)
        {
            var facts = EncyclopediaRuleFacts.Terrain(rules, i);
            Equal(i, facts.BaseTerrain); Equal(0, facts.Comparisons.Count);
            if (i == 10) { Equal(null, facts.Roads); }
            else { Equal(new EncyclopediaRoadFacts(1, 3, i is 0 or 1 or 2 ? 1 : 0), facts.Roads); }
            if (i != 2) { Sequence(new[] { i + 11, i + 22 }, facts.Resources); }
        }
        terrain[0] = terrain[0] with { Work = new(new(TerrainResult.NoResult, 255, 0), new(TerrainResult.Invalid, 0, 127)) };
        var unavailable = EncyclopediaRuleFacts.Terrain(rules with { Terrain = new(terrain) }, 0);
        Equal(new EncyclopediaTerrainWork(null, null, null), unavailable.Irrigation);
        Equal(new EncyclopediaTerrainWork(null, null, 127), unavailable.Mining); Equal(null, unavailable.Transformation);
    }

    private static void EncyclopediaResourceComparisons()
    {
        var rules = EncyclopediaTerrainRules(); var terrain = rules.Terrain.ToArray();
        terrain[2] = terrain[2] with { Identity = new("terrain.grass", "Custom grass"), Food = 2, Shields = 127, Trade = 1 };
        foreach (var (food, shields, trade, labels) in new (byte, byte, byte, int[])[] {
            (2, 0, 1, [709, 713, 714]), (3, 0, 1, [708, 713, 714]), (2, 1, 1, [709, 710, 712]),
            (2, 0, 2, [709, 713, 711]), (3, 1, 1, [708, 710, 712]), (3, 0, 2, [708, 713, 711]),
            (2, 1, 2, [709, 710, 711]), (3, 1, 2, [708, 710, 711]), (255, 255, 255, [709, 713, 714]) })
        {
            terrain[13] = terrain[13] with { Food = food, Shields = shields, Trade = trade };
            var facts = EncyclopediaRuleFacts.Terrain(rules with { Terrain = new(terrain) }, 13);
            Equal(2, facts.BaseTerrain); Equal(null, facts.Movement); Equal(null, facts.DefenseBonusPercent);
            Equal(null, facts.Irrigation); Equal(null, facts.Mining); Equal(null, facts.Transformation); Equal(null, facts.Roads);
            Equal(0, facts.Resources.Count); Sequence(labels, facts.Comparisons.Select(c => c.Label));
            Sequence(labels[0] == 708 ? new EncyclopediaFactArgument[] { new EncyclopediaFactArgument.Text("Custom grass"),
                new EncyclopediaFactArgument.Number(2), new EncyclopediaFactArgument.Number(3) } : [], facts.Comparisons[0].Arguments);
            Sequence(labels[1] == 710 ? new EncyclopediaFactArgument[] { new EncyclopediaFactArgument.Number(0),
                new EncyclopediaFactArgument.Number(1) } : [], facts.Comparisons[1].Arguments);
            Sequence(labels[2] == 711 ? new EncyclopediaFactArgument[] { new EncyclopediaFactArgument.Number(1),
                new EncyclopediaFactArgument.Number(2) } : [], facts.Comparisons[2].Arguments);
        }
        // Both resource banks use their own yields and base identity; resource 13 keeps its shields.
        terrain[13] = terrain[13] with { Shields = 7 };
        rules = rules with { Terrain = new(terrain) };
        Equal(7, EncyclopediaRuleFacts.Terrain(rules, 13).Yields.Shields);
        for (int i = 11; i < 33; ++i)
        { if (i != 24) { Equal(i % 11, EncyclopediaRuleFacts.Terrain(rules, i).BaseTerrain); } }
    }

    private static void EncyclopediaAdvanceRelationships()
    {
        var rules = new RuleDefinitions(); var advances = rules.Advances.ToArray();
        advances[0] = new() { Identity = new("advance.zero", "Custom advance"), Prerequisites = new([(AdvanceReference)4, (AdvanceReference)4]) };
        advances[1] = new() { Enabled = false, Prerequisites = new([(AdvanceReference)0, (AdvanceReference)0]) };
        advances[99] = new() { Prerequisites = new([(AdvanceReference)4, (AdvanceReference)0]) };
        var buildings = rules.Improvements.ToArray();
        foreach (int i in new[] { 0, 1, 38, 39, 66 }) { buildings[i] = buildings[i] with { Prerequisite = (AdvanceReference)0 }; }
        var units = rules.Units.ToArray(); units[0] = units[61] = new() { Prerequisite = (AdvanceReference)0 };
        var expirations = Enumerable.Repeat(AdvanceReference.Never, 28).ToArray();
        expirations[0] = expirations[27] = (AdvanceReference)0;
        rules = rules with { Advances = new(advances), Improvements = new(buildings), Units = new(units), WonderObsolescence = new(expirations) };
        var facts = EncyclopediaRuleFacts.Advance(rules, 0);
        Equal(advances[0].Identity, facts.Name); Sequence(new[] { 4, 4 }, facts.Prerequisites);
        Sequence(new[] { new EncyclopediaDependent(new(EncyclopediaKind.Advance, 1), 0),
            new EncyclopediaDependent(new(EncyclopediaKind.Advance, 99), 4),
            new EncyclopediaDependent(new(EncyclopediaKind.Improvement, 1), null),
            new EncyclopediaDependent(new(EncyclopediaKind.Improvement, 38), null),
            new EncyclopediaDependent(new(EncyclopediaKind.Wonder, 39), null),
            new EncyclopediaDependent(new(EncyclopediaKind.Wonder, 66), null),
            new EncyclopediaDependent(new(EncyclopediaKind.Unit, 0), null),
            new EncyclopediaDependent(new(EncyclopediaKind.Unit, 61), null) }, facts.Allows);
        Sequence(new[] { 39, 66 }, facts.ExpiringWonders); // Advance zero expires wonders in this direction.
        Equal(null, EncyclopediaRuleFacts.Improvement(rules, 39).Expiration);
        var tables = new RuleTables(); tables.Restore(rules);
        tables.Advances[0] = tables.Advances[0] with
        {
            Identity = new("advance.zero", "Renamed"),
            Prerequisites = new([AdvanceReference.None, AdvanceReference.Never])
        };
        var refreshed = EncyclopediaRuleFacts.Advance(tables.Snapshot(), 0);
        Equal("Renamed", refreshed.Name.Name); Equal(0, refreshed.Prerequisites.Count);
        Equal("Custom advance", facts.Name.Name); Sequence(new[] { 4, 4 }, facts.Prerequisites);
    }

    private static void EncyclopediaTechnologyGraph()
    {
        var rules = new RuleDefinitions(); var advances = rules.Advances.ToArray();
        advances[42] = new() { Prerequisites = new([(AdvanceReference)99, (AdvanceReference)99]) };
        advances[99] = new() { Prerequisites = new([(AdvanceReference)42, (AdvanceReference)0]) };
        rules = rules with { Advances = new(advances) };
        var graph = EncyclopediaRuleFacts.TechnologyTree(rules, 42);
        Equal(42, graph.Root); Sequence(new[] { 42, 99, 0 }, graph.Nodes.Select(n => n.Advance));
        Sequence(new[] { 99, 99 }, graph.Nodes[0].Prerequisites); Sequence(new[] { 42, 0 }, graph.Nodes[1].Prerequisites);
        Equal(0, graph.Nodes[2].Prerequisites.Count);
        // Reach all 100 disabled nodes through a cycle and preserve a self-edge on each.
        for (int i = 0; i < 100; ++i)
        { advances[i] = new() { Prerequisites = new([(AdvanceReference)((i + 1) % 100), (AdvanceReference)i]) }; }
        var complete = EncyclopediaRuleFacts.TechnologyTree(rules with { Advances = new(advances) }, 0);
        Equal(100, complete.Nodes.Count); Equal(200, complete.Nodes.Sum(n => n.Prerequisites.Count));
        Sequence(new[] { 0, 99 }, complete.Nodes[99].Prerequisites);
        Equal(3, graph.Nodes.Count); // A later rule snapshot does not rewrite the prior graph.
    }

    private static void EncyclopediaFactsAdmission()
    {
        var rules = EncyclopediaTerrainRules();
        foreach (int item in new[] { -1, 100 })
        {
            Throws<ArgumentOutOfRangeException>(() => EncyclopediaRuleFacts.Advance(rules, item));
            Throws<ArgumentOutOfRangeException>(() => EncyclopediaRuleFacts.TechnologyTree(rules, item));
        }
        foreach (int item in new[] { -1, 62 }) { Throws<ArgumentOutOfRangeException>(() => EncyclopediaRuleFacts.Unit(rules, item)); }
        foreach (int item in new[] { 0, 67 }) { Throws<ArgumentOutOfRangeException>(() => EncyclopediaRuleFacts.Improvement(rules, item)); }
        foreach (int item in new[] { -1, 24, 33 }) { Throws<ArgumentOutOfRangeException>(() => EncyclopediaRuleFacts.Terrain(rules, item)); }
        Throws<InvalidDataException>(() => EncyclopediaRuleFacts.Terrain(new(), 0));
        var advances = rules.Advances.ToArray(); advances[0] = new() { Prerequisites = new([(AdvanceReference)100, AdvanceReference.None]) };
        Throws<InvalidDataException>(() => EncyclopediaRuleFacts.TechnologyTree(rules with { Advances = new(advances) }, 0));
        advances[0] = new() { Prerequisites = new([AdvanceReference.None]) };
        Throws<InvalidDataException>(() => EncyclopediaRuleFacts.Advance(rules with { Advances = new(advances) }, 0));
        var terrain = rules.Terrain.ToArray(); terrain[0] = terrain[0] with { Work = new(new((TerrainResult)11), new()) };
        Throws<InvalidDataException>(() => EncyclopediaRuleFacts.Terrain(rules with { Terrain = new(terrain) }, 0));
    }
}
