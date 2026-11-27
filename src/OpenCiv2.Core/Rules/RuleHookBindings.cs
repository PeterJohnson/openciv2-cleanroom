using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Rules;

public enum RuleHookInteger { CitySize }
public sealed record RuleHookInput(string Name, RuleCondition? Fact, RuleHookInteger? Integer);
public sealed record RuleHookDefinition(string Id, string Site, string Api, string Profile, string Path, string Sha256,
    string Export, RuleHookValueKind Result, int Minimum, int Maximum, OwnedList<RuleHookInput> Inputs);
public sealed record BoundRuleHookInput(string Name, BoundRuleCondition? Fact, RuleHookInteger? Integer);
public sealed record BoundRuleHookDefinition(RuleHookSignature Signature, string Api, string Profile, string Path, string Sha256,
    RuleRequirementSite? Requirement, RuleModifierSite? Modifier, OwnedList<BoundRuleHookInput> Inputs);

/// <summary>Installed executable bindings, separate from published rule snapshots. No Lua dependency.</summary>
public sealed class RuleHookBindings
{
    private sealed record Binding(BoundRuleHookDefinition Definition, IRuleHookProgram Program);
    private readonly Binding?[] requirements = new Binding?[RuleBehaviorSites.Requirements.Count];
    private readonly Binding?[] modifiers = new Binding?[RuleBehaviorSites.Modifiers.Count];
    public OwnedList<BoundRuleHookDefinition> Definitions { get; }
    public string ProviderIdentity { get; }

    public RuleHookBindings(string providerIdentity, IEnumerable<(BoundRuleHookDefinition Definition, IRuleHookProgram Program)> bindings)
    {
        ProviderIdentity = providerIdentity;
        List<BoundRuleHookDefinition> definitions = [];
        foreach (var (definition, program) in bindings)
        {
            if (program.Signature != definition.Signature || (definition.Requirement is null) == (definition.Modifier is null))
            {
                throw new ArgumentException("Rule hook compiler returned a different signature or ambiguous site");
            }

            var entries = definition.Requirement is null ? modifiers : requirements;
            int index = definition.Requirement is { } requirement ? (int)requirement : (int)definition.Modifier!.Value;
            if (index < 0 || index >= entries.Length || entries[index] is not null)
            {
                throw new ArgumentException("Duplicate or unknown executable rule site");
            }

            entries[index] = new(definition, program);
            definitions.Add(definition);
        }
        Definitions = new(definitions);
    }

    public int? Modifier(RuleModifierSite site, in RuleBehaviorContext context) => modifiers[(int)site] is { } binding
        ? Invoke(binding, context).Value : null;

    public bool? Requirement(RuleRequirementSite site, in RuleBehaviorContext context) => requirements[(int)site] is { } binding
        ? Invoke(binding, context).Value != 0 : null;

    public RuleRejection Rejection(RuleRequirementSite site) => new("rule_hook", requirements[(int)site]!.Definition.Signature.Id);

    private static RuleHookValue Invoke(Binding binding, in RuleBehaviorContext context)
    {
        var definition = binding.Definition;
        var inputs = new RuleHookValue[definition.Inputs.Count];
        for (int i = 0; i < inputs.Length; ++i)
        {
            var input = definition.Inputs[i];
            inputs[i] = input.Fact is { } fact ? RuleHookValue.Boolean(RuleBehaviorEvaluation.Evaluate(fact, context))
                : input.Integer switch
                {
                    RuleHookInteger.CitySize => RuleHookValue.Integer(context.World.Entities.Cities.At(
                        context.City ?? throw new InvalidOperationException("Rule hook site has no city input")).Size),
                    _ => throw new InvalidOperationException("Rule hook has no admitted integer input")
                };
        }
        var result = binding.Program.Invoke(new(inputs));
        var signature = definition.Signature;
        if (result.Kind != signature.Result || (result.Kind == RuleHookValueKind.Boolean && result.Value is not (0 or 1))
            || result.Value < signature.Minimum || result.Value > signature.Maximum)
        {
            throw new RuleHookException(signature.Id, signature.Site, "provider_result");
        }

        return result;
    }
}
