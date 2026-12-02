using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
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

    public static LoadedContent Bind(GameplayBundle bundle, LoadedContent content, IRuleHookCompiler? hooks = null, RuleDefinitions? installed = null)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(content);
        if (installed is not null)
        { content = content with { Rules = RuleCompatibility.PreserveUnitFlags(content.Rules, content.Rules with { Definitions = installed }) }; }
        var bound = RuleBehaviorContent.Bind(bundle.Behaviors, content.Rules.Definitions);
        if (installed is not null && installed.Behaviors != bound)
        { throw new InvalidDataException("Saved rule behavior bindings differ from the selected sources"); }
        var definitions = content.Rules.Definitions with { Behaviors = bound };
        var executable = RuleHookContent.Bind(bundle.Hooks, definitions, hooks);
        var calculations = RuleCalculationContent.Bind(bundle.Calculations, definitions, hooks as IRuleCalculationCompiler);
        return content with { Rules = RuleCompatibility.PreserveUnitFlags(content.Rules, content.Rules with { Definitions = definitions, Hooks = executable, Calculations = calculations }) };
    }

    internal static (GameRuleIdentity Identity, RuleDefinitions? Definitions, OwnedList<uint>? UnitFlags, OwnedList<TribeRuleParameters>? Tribes) Capture(GameplayBundle bundle,
        GameRuleIdentity initial, RuleState? live)
    {
        if (live is null)
        { return (initial, null, null, null); }
        var identity = GameRuleIdentityContent.Create(bundle, live.Definitions);
        var unitFlags = RuleCompatibility.CaptureUnitFlags(live.Definitions);
        var tribes = TribeRuleState.CaptureChanges(live);
        return (identity, identity == initial && unitFlags is null && tribes is null ? null : live.Definitions.Snapshot(), unitFlags, tribes);
    }

    internal static LocalAutosaveTarget Autosave(GameplayBundle bundle, GameRuleIdentity identity, LocalAutosaveTarget target,
        SessionRuntime runtime)
    {
        bool Capsule() => bundle.CustomMode || Capture(bundle, identity, runtime.Process.Rules).Definitions is not null;
        string Path(string path) => Capsule() ? RuleContinuationStorage.AutosavePath(path) : path;
        var services = target.Services;
        return target with
        {
            Services = services with
            {
                Storage = new RuleContinuationStorage(services.Storage, identity, bundle, autosave: true,
                    rules: () => runtime.Process.Rules),
                Rename = (from, to) => services.Rename(Path(from), Path(to))
            }
        };
    }

}
