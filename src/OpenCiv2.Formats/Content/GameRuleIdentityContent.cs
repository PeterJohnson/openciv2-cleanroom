using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Content;

/// <summary>Versioned canonical identity of the selected and normalized ordinary-game rules.
/// This does not serialize a world checkpoint or discover any external resource.</summary>
public static class GameRuleIdentityContent
{
    private static string Digest(string format, object value) => ContentIdentity.Sha256(ContentJson.CanonicalBytes(new JsonObject
    { ["format"] = format, ["values"] = JsonSerializer.SerializeToNode(value) }));

    public static GameRuleIdentity Create(GameplayBundle bundle, RuleTables installed)
    {
        var bound = installed.Behaviors ?? throw new InvalidOperationException("Rule behaviors were not installed");
        return new("openciv2-game-rules/1", GameplayContent.Target, bundle.Id, bundle.Revision, bundle.CustomMode,
            bundle.SemanticSha256, bundle.BehaviorSha256, Digest("openciv2-rule-bindings/1", bound),
            Digest("openciv2-installed-rules/1", installed.Snapshot()));
    }

    public static string Fingerprint(GameRuleIdentity identity) => Digest("openciv2-game-rule-identity/1", identity);

    public static byte[] Encode(GameRuleIdentity identity)
    {
        var bytes = ContentJson.CanonicalBytes(JsonSerializer.SerializeToNode(identity)!);
        _ = Decode(bytes);
        return bytes;
    }

    public static GameRuleIdentity Decode(ReadOnlySpan<byte> bytes)
    {
        var root = new ContentReader(ContentJson.Parse(bytes, "game rule identity"), "game rule identity");
        root.Fields(["Format", "Target", "BundleId", "Revision", "CustomMode", "GameplaySha256", "BehaviorSha256", "BindingSha256", "RulesSha256"]);
        root.At("Format").Constant("openciv2-game-rules/1");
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

        return new("openciv2-game-rules/1", GameplayContent.Target, root.At("BundleId").Id(), revision,
            mode.Value!.GetValue<bool>(), root.At("GameplaySha256").Sha256(), root.At("BehaviorSha256").Sha256(),
            root.At("BindingSha256").Sha256(), root.At("RulesSha256").Sha256());
    }
}
