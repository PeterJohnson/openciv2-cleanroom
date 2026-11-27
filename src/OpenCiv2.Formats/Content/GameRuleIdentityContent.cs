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
}
