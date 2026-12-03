using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Content;

public sealed record EncyclopediaTextParameter(string Name, string Type);
public sealed record EncyclopediaTextBinding(string Resource, string Section, int? Index,
    string Kind, string Id, int? Label, OwnedList<EncyclopediaTextParameter> Parameters);

/// <summary>Native P08 semantic text registry and its Appendix A import addresses.
/// Rule slots select gameplay meaning; native subject IDs select authored effect text.</summary>
public static class EncyclopediaTextProfile
{
    private static readonly (int Slot, string Name)[] Labels = [
        (14, "none"), (64, "food"), (69, "trade"), (121, "prerequisites"), (122, "allows"), (123, "also-requires"),
        (127, "attack"), (128, "defense"), (129, "movement"), (130, "hit-points"), (131, "firepower"), (132, "cost"),
        (158, "maintenance"), (159, "expires"), (659, "move-cost"), (660, "defense-bonus"), (661, "terrain-type"),
        (662, "shields"), (663, "irrigation-effect"), (664, "irrigation-time"), (665, "mining-effect"), (666, "mining-time"),
        (667, "not-applicable"), (668, "transformation"), (669, "roads"), (670, "resources"), (706, "normal"), (707, "road-movement")];
    public static OwnedList<int> AdvanceSlots { get; } = new([18, 66, 67, 70, 56, 24, 89, 59, 32, 60, 15]);
    public static string Unit(int bit) => bit == 9 ? "unit.alpine-movement" : "unit." + NativeRules.AbilityNames[bit];
    public static string Improvement(RuleDefinitions rules, int slot) => "improvement.effect." + rules.Improvements[slot].Identity.Id;
    public static string Advance(RuleDefinitions rules, int row) => row == 0 ? "advance.government-access"
        : "advance.effect." + rules.Advances[AdvanceSlots[row - 1]].Identity.Id;
    public const string Expiration = "advance.wonder-expiration";
    public static string Resource(int label) => label switch
    {
        708 => "terrain.resource.food-increase",
        709 => "terrain.resource.food-unchanged",
        710 => "terrain.resource.shields-increase",
        711 => "terrain.resource.trade-increase",
        712 => "terrain.resource.trade-unchanged-after-shields",
        713 => "terrain.resource.shields-unchanged",
        714 => "terrain.resource.trade-unchanged",
        _ => throw new ArgumentOutOfRangeException(nameof(label))
    };
    public static OwnedList<EncyclopediaTextBinding> Bindings(RuleDefinitions rules)
    {
        List<EncyclopediaTextBinding> bindings = [];
        foreach (var (slot, name) in Labels)
        { bindings.Add(new("LABELS", "LABELS", slot, "label", "encyclopedia." + name, slot, new([]))); }
        for (int i = 1; i < RuleLimits.Improvements; ++i)
        { bindings.Add(new("PEDIA", "PEDIAIMPROVE" + i.ToString(CultureInfo.InvariantCulture), null, "fact", Improvement(rules, i), null, new([]))); }
        for (int i = 0; i < 15; ++i)
        { bindings.Add(new("PEDIA", "PEDIAUNITFACTS", i, "fact", Unit(i), null, new([]))); }
        for (int i = 0; i < 12; ++i)
        { bindings.Add(new("PEDIA", "PEDIACIVFACTS", i, "fact", Advance(rules, i), null, new([]))); }
        bindings.Add(new("PEDIA", "PEDIACIVFACTS", 12, "fact", Expiration, null, new([])));
        for (int i = 708; i <= 714; ++i)
        {
            EncyclopediaTextParameter[] parameters = i switch
            {
                708 => [new("terrain", "text"), new("from", "integer"), new("to", "integer")],
                710 or 711 => [new("from", "integer"), new("to", "integer")],
                _ => []
            };
            // These classic label templates become native typed facts, not printf strings.
            bindings.Add(new("LABELS", "LABELS", i, "fact", Resource(i), null, new(parameters)));
        }
        return new(bindings);
    }
}
