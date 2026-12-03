using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Query;

/// <summary>P08 §§9–13 static facts from an installed immutable rule snapshot. This query
/// never loads content, evaluates gameplay calculations, reads a world or consumes RNG.
/// Catalog eligibility governs navigation separately; it must not erase rule relationships.</summary>
public static class EncyclopediaRuleFacts
{
    private static int Signed(byte value) => unchecked((sbyte)value);
    private static void Slot(int item, int count, int first = 0)
    {
        if (item < first || item >= count)
        { throw new ArgumentOutOfRangeException(nameof(item)); }
    }
    private static int? Reference(int value, int count)
    {
        if (value < 0)
        { return null; }
        if (value >= count)
        { throw new InvalidDataException("Encyclopedia rule reference is outside its domain"); }
        return value;
    }
    private static int? AdvanceReference(Core.Rules.AdvanceReference value) => Reference((int)value, RuleLimits.Advances);
    private static OwnedList<int> Prerequisites(AdvanceRule rule)
    {
        if (rule.Prerequisites.Count != RuleLimits.AdvancePrerequisites)
        { throw new InvalidDataException("Incomplete encyclopedia prerequisite pair"); }
        return new(rule.Prerequisites.Select(AdvanceReference).OfType<int>());
    }

    public static EncyclopediaImprovementFacts Improvement(RuleDefinitions rules, int item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        Slot(item, RuleLimits.Improvements, 1);
        var rule = rules.Improvements[item];
        int? expiration = null;
        if (item >= 39 && (int)rules.WonderObsolescence[item - 39] > 0)
        { expiration = AdvanceReference(rules.WonderObsolescence[item - 39]); }
        return new(rule.Identity, AdvanceReference(rule.Prerequisite), rule.CostRows * 10, rule.Upkeep, expiration);
    }

    public static EncyclopediaUnitFacts Unit(RuleDefinitions rules, int item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        Slot(item, RuleLimits.UnitTypes);
        var rule = rules.Units[item];
        int cost = Signed(rule.CostRows);
        return new(rule.Identity, AdvanceReference(rule.Prerequisite), cost < 0 ? null : cost * 10,
            Signed(rule.Attack), Signed(rule.Defense), Signed(rule.HitPoints) / 10,
            Signed(rule.Firepower), Signed(rule.Movement) / 3);
    }

    public static EncyclopediaAdvanceFacts Advance(RuleDefinitions rules, int item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        Slot(item, RuleLimits.Advances);
        var prerequisites = Prerequisites(rules.Advances[item]);
        List<EncyclopediaDependent> allows = [];
        for (int i = 0; i < RuleLimits.Advances; ++i)
        {
            var pair = rules.Advances[i].Prerequisites;
            if (pair.Count != RuleLimits.AdvancePrerequisites)
            { throw new InvalidDataException("Incomplete encyclopedia prerequisite pair"); }
            int match = (int)pair[0] == item ? 0 : (int)pair[1] == item ? 1 : -1;
            if (match >= 0)
            { allows.Add(new(new(EncyclopediaKind.Advance, i), AdvanceReference(pair[1 - match]))); }
        }
        for (int i = 1; i < RuleLimits.Improvements; ++i)
        {
            if ((int)rules.Improvements[i].Prerequisite == item)
            { allows.Add(new(new(i < 39 ? EncyclopediaKind.Improvement : EncyclopediaKind.Wonder, i), null)); }
        }
        for (int i = 0; i < RuleLimits.UnitTypes; ++i)
        {
            if ((int)rules.Units[i].Prerequisite == item)
            { allows.Add(new(new(EncyclopediaKind.Unit, i), null)); }
        }
        return new(rules.Advances[item].Identity, prerequisites, new(allows),
            new(Enumerable.Range(0, RuleLimits.Wonders).Where(w => (int)rules.WonderObsolescence[w] == item).Select(w => w + 39)));
    }

    public static EncyclopediaTerrainFacts Terrain(RuleDefinitions rules, int item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        Slot(item, RuleLimits.Terrains);
        if (item == 24)
        { throw new ArgumentOutOfRangeException(nameof(item), "Terrain 24 has no encyclopedia topic"); }
        int baseTerrain = item % 11;
        var rule = rules.Terrain[item];
        var yields = Yields(rule, item);
        if (item >= 11)
        {
            var basis = rules.Terrain[baseTerrain];
            var baseYields = Yields(basis, baseTerrain);
            bool food = yields.Food > baseYields.Food, shields = yields.Shields > baseYields.Shields,
                trade = yields.Trade > baseYields.Trade;
            EncyclopediaFactArgument.Number Number(int value) => new(value);
            EncyclopediaResourceComparison[] comparisons = [
                new(food ? 708 : 709, new(food ? [new EncyclopediaFactArgument.Text(RuleText.Display(basis.Identity.Name)),
                    Number(baseYields.Food), Number(yields.Food)] : [])),
                new(shields ? 710 : 713, new(shields ? [Number(baseYields.Shields), Number(yields.Shields)] : [])),
                new(trade ? 711 : shields ? 712 : 714, new(trade ? [Number(baseYields.Trade), Number(yields.Trade)] : []))];
            return new(rule.Identity, baseTerrain, yields, null, null, null, null, null, null, new([]), new(comparisons));
        }
        var work = rule.Work ?? throw new InvalidDataException("Base terrain has no encyclopedia work definitions");
        return new(rule.Identity, baseTerrain, yields, Signed(rule.MovementCost), Signed(rule.DefenseFactor) switch
        { 6 => 200, 3 => 50, 4 => 100, 5 => 150, _ => 0 },
            Work(work.Irrigation), Work(work.Mining), Reference((int)work.Transformation, 11),
            item == 10 ? null : new(1, 3, item is 0 or 1 or 2 ? 1 : 0),
            new(item == 2 ? [item + 11] : new[] { item + 11, item + 22 }), new([]));
    }
    private static EncyclopediaYields Yields(TerrainRule rule, int item) =>
        new(Signed(rule.Food), item == 2 ? 0 : Signed(rule.Shields), Signed(rule.Trade));
    private static EncyclopediaTerrainWork Work(TerrainWork work)
    {
        int? destination = Reference((int)work.Result, 11);
        int bonus = Signed(work.YieldBonus), turns = Signed(work.WorkTurns);
        return new(destination, destination is null && bonus > 0 ? bonus : null, turns > 0 ? turns : null);
    }

    public static EncyclopediaTechnologyTree TechnologyTree(RuleDefinitions rules, int root)
    {
        ArgumentNullException.ThrowIfNull(rules);
        Slot(root, RuleLimits.Advances);
        var pending = new Queue<int>();
        var visited = new bool[RuleLimits.Advances];
        List<EncyclopediaTechnologyNode> nodes = [];
        pending.Enqueue(root);
        visited[root] = true;
        while (pending.TryDequeue(out int item))
        {
            var rule = rules.Advances[item];
            var prerequisites = Prerequisites(rule);
            nodes.Add(new(item, rule.Identity, prerequisites));
            foreach (int prerequisite in prerequisites)
            {
                if (!visited[prerequisite])
                { visited[prerequisite] = true; pending.Enqueue(prerequisite); }
            }
        }
        return new(root, new(nodes));
    }
}
