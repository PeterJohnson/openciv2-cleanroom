using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Query;

public sealed record EncyclopediaRuleTarget(EncyclopediaKind Kind, int Slot);
public sealed record EncyclopediaDependent(EncyclopediaRuleTarget Target, int? OtherPrerequisite);
public sealed record EncyclopediaAdvanceFacts(RuleName Name, OwnedList<int> Prerequisites,
    OwnedList<EncyclopediaDependent> Allows, OwnedList<int> ExpiringWonders);
public sealed record EncyclopediaImprovementFacts(RuleName Name, int? Prerequisite, int Cost, int Upkeep, int? Expiration);
public sealed record EncyclopediaUnitFacts(RuleName Name, int? Prerequisite, int? Cost,
    int Attack, int Defense, int HitPoints, int Firepower, int Movement);
public sealed record EncyclopediaYields(int Food, int Shields, int Trade);
public sealed record EncyclopediaTerrainWork(int? Destination, int? Bonus, int? Turns);
public sealed record EncyclopediaRoadFacts(int MovementNumerator, int MovementDenominator, int TradeBonus);
public abstract record EncyclopediaFactArgument
{
    public sealed record Text(string Value) : EncyclopediaFactArgument;
    public sealed record Number(int Value) : EncyclopediaFactArgument;
}
/// <summary>P08 §10 label identity and exact ordered format arguments, not rendered prose.</summary>
public sealed record EncyclopediaResourceComparison(int Label, OwnedList<EncyclopediaFactArgument> Arguments);
public sealed record EncyclopediaTerrainFacts(RuleName Name, int BaseTerrain, EncyclopediaYields Yields,
    int? Movement, int? DefenseBonusPercent, EncyclopediaTerrainWork? Irrigation, EncyclopediaTerrainWork? Mining,
    int? Transformation, EncyclopediaRoadFacts? Roads, OwnedList<int> Resources,
    OwnedList<EncyclopediaResourceComparison> Comparisons);
public sealed record EncyclopediaTechnologyNode(int Advance, RuleName Name, OwnedList<int> Prerequisites);
/// <summary>A finite reachable graph. Repeated prerequisite edges and cycles remain explicit;
/// this static rule knowledge carries no observer-specific possession information.</summary>
public sealed record EncyclopediaTechnologyTree(int Root, OwnedList<EncyclopediaTechnologyNode> Nodes);
