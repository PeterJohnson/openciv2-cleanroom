using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>M4a selection before installation. C# owns the installed tables and live evaluation;
/// neither binding nor identity creation executes a hook or reads nearby resources.</summary>
public static class SinglePlayerRules
{
    public static void Validate(GameplayBundle bundle, GameplayValues values)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        if (bundle.Values != values)
        {
            throw new ArgumentException("Selected gameplay bundle and session operands differ", nameof(values));
        }
    }

    public static LoadedContent Bind(GameplayBundle bundle, LoadedContent content)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(content);
        var bound = RuleBehaviorContent.Bind(bundle.Behaviors, content.Rules.Definitions);
        return content with { Rules = content.Rules with { Definitions = content.Rules.Definitions with { Behaviors = bound } } };
    }

}
