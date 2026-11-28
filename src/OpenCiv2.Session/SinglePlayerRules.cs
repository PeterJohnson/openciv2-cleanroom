using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>M4a selection before installation. C# owns the installed tables and live evaluation;
/// neither binding nor identity creation executes a hook or reads nearby resources.</summary>
public static class SinglePlayerRules
{
    public static void Validate(GameplayBundle bundle, GameplayValues values, bool nativeScenario = false)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        if (!nativeScenario && bundle.Behaviors.Scenario is not null)
        { throw new NotSupportedException("Declared scenario variables require a native scenario owner"); }
        if (bundle.Values != values)
        {
            throw new ArgumentException("Selected gameplay bundle and session operands differ", nameof(values));
        }
        if (bundle.Archive is null || bundle.Archive.Load() != bundle)
        {
            throw new InvalidDataException("Selected rules require their exact admitted gameplay sources");
        }
    }

    public static LoadedContent Bind(GameplayBundle bundle, LoadedContent content, IRuleHookCompiler? hooks = null)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(content);
        var bound = RuleBehaviorContent.Bind(bundle.Behaviors, content.Rules.Definitions);
        var definitions = content.Rules.Definitions with { Behaviors = bound };
        var executable = RuleHookContent.Bind(bundle.Hooks, definitions, hooks);
        var calculations = RuleCalculationContent.Bind(bundle.Calculations, definitions, hooks as IRuleCalculationCompiler);
        return content with { Rules = content.Rules with { Definitions = definitions, Hooks = executable, Calculations = calculations } };
    }

    internal static LocalAutosaveTarget Autosave(GameplayBundle bundle, GameRuleIdentity identity, LocalAutosaveTarget target)
    {
        if (!bundle.CustomMode)
        {
            return target;
        }

        var services = target.Services;
        return target with
        {
            Services = services with
            {
                Storage = new RuleContinuationStorage(services.Storage, identity, bundle, autosave: true),
                Rename = (from, to) => services.Rename(RuleContinuationStorage.AutosavePath(from), RuleContinuationStorage.AutosavePath(to))
            }
        };
    }

}
