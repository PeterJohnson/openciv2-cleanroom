using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Content;

/// <summary>Versioned canonical identity of the selected and normalized ordinary-game rules.
/// This does not serialize a world checkpoint or discover any external resource.</summary>
public static class GameRuleIdentityContent
{
    private static string Digest<T>(string format, T value, JsonTypeInfo<T> type) => ContentIdentity.Sha256(ContentJson.CanonicalBytes(new JsonObject
    { ["format"] = format, ["values"] = JsonSerializer.SerializeToNode(value, type) }));

    public static GameRuleIdentity Create(GameplayBundle bundle, RuleTables installed)
    {
        var bound = installed.Behaviors ?? throw new InvalidOperationException("Rule behaviors were not installed");
        var hooks = installed.Hooks;
        if ((bundle.Hooks.Count != 0) != (hooks is not null))
        {
            throw new InvalidOperationException("Selected executable rules were not installed");
        }

        return new(hooks is null ? "openciv2-game-rules/1" : "openciv2-game-rules/2", GameplayContent.Target, bundle.Id, bundle.Revision, bundle.CustomMode,
            bundle.SemanticSha256, bundle.BehaviorSha256, Digest("openciv2-rule-bindings/1", bound, GameRuleIdentityJson.Default.BoundRuleBehaviors),
            Digest("openciv2-installed-rules/1", installed.Snapshot(), GameRuleIdentityJson.Default.RuleDefinitions))
        {
            HookBindingsSha256 = hooks is null ? null : Digest("openciv2-rule-hook-bindings/1", hooks.Definitions.ToArray(), GameRuleIdentityJson.Default.BoundRuleHookDefinitionArray),
            HookProviderSha256 = hooks?.ProviderIdentity
        };
    }

    public static string Fingerprint(GameRuleIdentity identity) => Digest("openciv2-game-rule-identity/1", identity, GameRuleIdentityJson.Default.GameRuleIdentity);

    public static byte[] Encode(GameRuleIdentity identity)
    {
        var bytes = ContentJson.CanonicalBytes(JsonSerializer.SerializeToNode(identity, GameRuleIdentityJson.Default.GameRuleIdentity)!);
        _ = Decode(bytes);
        return bytes;
    }

    public static GameRuleIdentity Decode(ReadOnlySpan<byte> bytes)
    {
        var root = new ContentReader(ContentJson.Parse(bytes, "game rule identity"), "game rule identity");
        string format = root.At("Format").Text();
        bool hooks = format == "openciv2-game-rules/2";
        if (!hooks && format != "openciv2-game-rules/1")
        {
            root.At("Format").Error("unsupported game rule identity format");
        }

        root.Fields(hooks ? ["Format", "Target", "BundleId", "Revision", "CustomMode", "GameplaySha256", "BehaviorSha256", "BindingSha256", "RulesSha256", "HookBindingsSha256", "HookProviderSha256"]
            : ["Format", "Target", "BundleId", "Revision", "CustomMode", "GameplaySha256", "BehaviorSha256", "BindingSha256", "RulesSha256"]);
        root.At("Target").Constant(GameplayContent.Target);
        var mode = root.At("CustomMode");
        if (mode.Value?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
        {
            mode.Error("expected a Boolean custom mode");
        }

        string revision = root.At("Revision").Text();
        if (revision[0] is < '1' or > '9' || revision.Any(c => c is < '0' or > '9'))
        {
            root.At("Revision").Error("expected a canonical positive decimal revision string");
        }

        if (hooks && !mode.Value!.GetValue<bool>())
        {
            mode.Error("executable rules require custom mode");
        }

        return new(format, GameplayContent.Target, root.At("BundleId").Id(), revision,
            mode.Value!.GetValue<bool>(), root.At("GameplaySha256").Sha256(), root.At("BehaviorSha256").Sha256(),
            root.At("BindingSha256").Sha256(), root.At("RulesSha256").Sha256())
        {
            HookBindingsSha256 = hooks ? root.At("HookBindingsSha256").Sha256() : null,
            HookProviderSha256 = hooks ? root.At("HookProviderSha256").Sha256() : null
        };
    }
}

[JsonSerializable(typeof(GameRuleIdentity))]
[JsonSerializable(typeof(BoundRuleBehaviors))]
[JsonSerializable(typeof(RuleDefinitions))]
[JsonSerializable(typeof(BoundRuleHookDefinition[]))]
internal partial class GameRuleIdentityJson : JsonSerializerContext;
