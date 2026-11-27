using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed class RuleIdentityCompatibilityTests
{
    // Native-only migration oracle: the previous format-1 implementation used reflection.
    // Generated metadata must produce identical canonical bytes for existing continuations.
    private static byte[] LegacyCanonicalBytes(JsonNode node)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            Write(writer, node);
        }
        return stream.ToArray();

        static void Write(Utf8JsonWriter writer, JsonNode? value)
        {
            if (value is JsonObject obj)
            {
                writer.WriteStartObject();
                foreach (var (key, child) in obj.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(key);
                    Write(writer, child);
                }
                writer.WriteEndObject();
            }
            else if (value is JsonArray array)
            {
                writer.WriteStartArray();
                foreach (var child in array)
                {
                    Write(writer, child);
                }
                writer.WriteEndArray();
            }
            else if (value is null)
            {
                writer.WriteNullValue();
            }
            else
            {
                value.WriteTo(writer);
            }
        }
    }

    [Fact]
    public void Generated_metadata_preserves_format_one_identity()
    {
        var rules = new RuleTables();
        rules.Advances[0] = rules.Advances[0] with { Identity = new("authored.advance", "Écriture"), Enabled = true };
        rules.Units[0] = rules.Units[0] with { Movement = 7 };
        var identity = GameRuleIdentityContent.Create(GameplayContent.Builtin, rules);
        static string LegacyDigest(string format, object value) => ContentIdentity.Sha256(LegacyCanonicalBytes(new JsonObject
        { ["format"] = format, ["values"] = JsonSerializer.SerializeToNode(value) }));
        Assert.Equal(LegacyDigest("openciv2-rule-bindings/1", rules.Behaviors), identity.BindingSha256);
        Assert.Equal(LegacyDigest("openciv2-installed-rules/1", rules.Snapshot()), identity.RulesSha256);
        var legacy = new JsonObject
        {
            ["Format"] = "openciv2-game-rules/1",
            ["Target"] = identity.Target,
            ["BundleId"] = identity.BundleId,
            ["Revision"] = identity.Revision,
            ["CustomMode"] = identity.CustomMode,
            ["GameplaySha256"] = identity.GameplaySha256,
            ["BehaviorSha256"] = identity.BehaviorSha256,
            ["BindingSha256"] = identity.BindingSha256,
            ["RulesSha256"] = identity.RulesSha256
        };
        Assert.Equal(LegacyCanonicalBytes(legacy), GameRuleIdentityContent.Encode(identity));
        Assert.Equal(LegacyDigest("openciv2-game-rule-identity/1", legacy), GameRuleIdentityContent.Fingerprint(identity));
    }
}
