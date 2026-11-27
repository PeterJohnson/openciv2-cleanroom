using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Rules;

public sealed record RuleCalculationDefinition(string Id, RuleCalculationSite Site, string Api, string Profile,
    string Path, string Sha256, string Export, OwnedList<RuleHookInput> Facts);
public sealed record BoundRuleCalculationDefinition(RuleCalculationSignature Signature, string Api, string Profile,
    string Path, string Sha256, OwnedList<BoundRuleHookInput> Facts);

/// <summary>Optional coarse calculations. Unselected games allocate no invocation context.</summary>
public sealed class RuleCalculationBindings
{
    private sealed record Binding(BoundRuleCalculationDefinition Definition, IRuleCalculationProgram Program);
    private readonly Binding?[] entries = new Binding?[3];
    public OwnedList<BoundRuleCalculationDefinition> Definitions { get; }
    public string ProviderIdentity { get; }
    public bool Has(RuleCalculationSite site) => entries[(int)site] is not null;

    public RuleCalculationBindings(string identity,
        IEnumerable<(BoundRuleCalculationDefinition Definition, IRuleCalculationProgram Program)> bindings)
    {
        ProviderIdentity = identity;
        List<BoundRuleCalculationDefinition> definitions = [];
        foreach (var (definition, program) in bindings)
        {
            int site = (int)definition.Signature.Site;
            if (site < 0 || site >= entries.Length || entries[site] is not null || program.Signature != definition.Signature)
            {
                throw new ArgumentException("Duplicate calculation or mismatched provider signature");
            }

            entries[site] = new(definition, program);
            definitions.Add(definition);
        }
        Definitions = new(definitions);
    }

    public OwnedList<int> Invoke(RuleCalculationSite site, RuleBehaviorContext context,
        Func<OwnedList<int>> builtin, int? building = null, Func<int>? garrison = null)
    {
        var binding = entries[(int)site] ?? throw new InvalidOperationException("Unselected calculation");
        var fields = Fields(site);
        bool called = false;
        var result = binding.Program.Invoke(index =>
        {
            if (index < 0 || index >= binding.Definition.Signature.Fields.Count)
            {
                throw Fault("input_shape");
            }

            if (index >= fields.Count)
            {
                return RuleHookValue.Boolean(RuleBehaviorEvaluation.Evaluate(binding.Definition.Facts[index - fields.Count].Fact!, context));
            }

            var world = context.World;
            var slot = context.City ?? throw new InvalidOperationException("Calculation requires a city");
            int owner = context.Owner;
            return fields[index].Name switch
            {
                "human" => RuleHookValue.Boolean(world.Globals.HumanPlayers.Contains(owner)),
                "large_map" => RuleHookValue.Boolean(world.Globals.Status.LargeMap),
                var name => RuleHookValue.Integer(name switch
                {
                    "city_size" => world.Entities.Cities.At(slot).Size,
                    "city_id" => slot.Value,
                    "owner" => owner,
                    "government" => (byte)world.Civilizations[owner].Government,
                    "difficulty" => (byte)world.Globals.Difficulty,
                    "turn" => world.Globals.Turn,
                    "city_count" => world.Civilizations[owner].CityCount,
                    "building_id" => building!.Value,
                    "base_upkeep" => context.Rules.Improvements[building!.Value].Upkeep,
                    "luxury" => world.Calculation.Luxury,
                    "unassigned" => world.Calculation.Unassigned,
                    "aggressive_units" => world.Calculation.AggressiveUnits,
                    "home_attack_units" => world.Calculation.HomeAttackUnits,
                    "martial_law" => world.Calculation.MartialLaw,
                    "military_garrison" => garrison!(),
                    "unhappiness_city_size" => context.Rules.Cosmic.UnhappinessCitySize,
                    "unhappiness_empire_size" => context.Rules.Cosmic.UnhappinessEmpireSize,
                    _ => throw Fault("undeclared_input")
                })
            };
        }, () =>
        {
            if (called)
            {
                throw Fault("builtin_call_limit");
            }

            called = true;
            return builtin();
        });
        Validate(site, result, () => Fault("provider_result"));
        return result;

        RuleHookException Fault(string code) => new(binding.Definition.Signature.Id, RuleCalculationApi.Name(site), code);
    }

    public static void Validate(RuleCalculationSite site, OwnedList<int> result, Func<Exception> error)
    {
        if (result.Count != RuleCalculationApi.ResultCount(site))
        {
            throw error();
        }
        // Whole counters retain signed-32 semantics. Histories are the explicit byte-valued interface.
        if (site == RuleCalculationSite.CityHappiness && result.Skip(4).Any(v => v is < 0 or > 255))
        {
            throw error();
        }
    }

    private static readonly OwnedList<RuleHookField> Common = new(new[]
        { "city_size", "city_id", "owner", "government", "difficulty", "turn", "city_count" }
        .Select(n => new RuleHookField(n, RuleHookValueKind.Integer))
        .Concat([new("human", RuleHookValueKind.Boolean), new("large_map", RuleHookValueKind.Boolean)]));
    private static readonly OwnedList<RuleHookField> Upkeep = new(Common.Concat(new[] { "building_id", "base_upkeep" }
        .Select(n => new RuleHookField(n, RuleHookValueKind.Integer))));
    private static readonly OwnedList<RuleHookField> Happiness = new(Common.Concat(new[]
        { "luxury", "unassigned", "aggressive_units", "home_attack_units", "martial_law", "military_garrison",
            "unhappiness_city_size", "unhappiness_empire_size" }.Select(n => new RuleHookField(n, RuleHookValueKind.Integer))));
    public static OwnedList<RuleHookField> Fields(RuleCalculationSite site) => site switch
    {
        RuleCalculationSite.BuildingUpkeep => Upkeep,
        RuleCalculationSite.CityBuildingContent => Common,
        RuleCalculationSite.CityHappiness => Happiness,
        _ => throw new ArgumentOutOfRangeException(nameof(site))
    };
}
