using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Content;

public sealed record GameplayHook(RuleHookDefinition Definition, string Source);

/// <summary>Explicit source admission and typed fact binding. Parsing never executes Lua.</summary>
public static class RuleHookContent
{
    public const int MaximumSourceBytes = 4096, MaximumInputs = 16;
    internal static OwnedList<GameplayHook> Load(ContentReader hooks, Func<string, string, ContentSource> resolve)
    {
        if (hooks.ArraySize() > RuleBehaviorSites.Requirements.Count + RuleBehaviorSites.Modifiers.Count)
        {
            hooks.Error("too many hook bindings");
        }

        HashSet<string> ids = new(StringComparer.Ordinal), sites = new(StringComparer.Ordinal);
        List<GameplayHook> values = [];
        for (int i = 0; i < hooks.ArraySize(); ++i)
        {
            var row = hooks.Element(i);
            row.Fields(["id", "site", "api", "profile", "path", "sha256", "export", "binding", "inputs", "output"]);
            string id = row.At("id").Id(), site = row.At("site").Text();
            if (id.Length > 96)
            {
                row.Error("hook identity exceeds the numeric-profile budget");
            }

            if (!ids.Add(id) || !sites.Add(site))
            {
                row.Error("duplicate hook identity or ambiguous site binding");
            }

            row.At("api").Constant(RuleHookApi.Version);
            row.At("profile").Constant(RuleHookApi.NumericProfile);
            row.At("binding").Constant("replace");
            var available = RuleBehaviorContent.HookInputs(site);
            bool requirement = RuleBehaviorSites.Requirements.Contains(site);
            var output = row.At("output");
            output.Fields(["kind", "minimum", "maximum"]);
            output.At("kind").Constant(requirement ? "boolean" : "integer");
            int minimum = output.At("minimum").Integer(), maximum = output.At("maximum").Integer();
            if (minimum > maximum || requirement && (minimum != 0 || maximum != 1))
            {
                output.Error("invalid site output domain");
            }

            var inputs = row.At("inputs");
            if (inputs.ArraySize() > MaximumInputs)
            {
                inputs.Error("too many declared fields");
            }

            List<RuleHookInput> fields = [];
            HashSet<string> names = new(StringComparer.Ordinal);
            for (int j = 0; j < inputs.ArraySize(); ++j)
            {
                var input = inputs.Element(j);
                bool integer = input.Value is JsonObject obj && obj.ContainsKey("integer");
                input.Fields(integer ? ["name", "integer"] : ["name", "fact"]);
                string name = Name(input.At("name"));
                if (!names.Add(name))
                {
                    input.Error("duplicate input name");
                }

                if (integer)
                {
                    input.At("integer").Constant("city-size");
                    if (!available.City)
                    {
                        input.Error("city size is unavailable at this site");
                    }

                    fields.Add(new(name, null, RuleHookInteger.CitySize));
                }
                else
                {
                    fields.Add(new(name, RuleBehaviorContent.ParseHookFact(input.At("fact")), null));
                }
            }
            string path = row.At("path").Text(), sha = row.At("sha256").Sha256();
            ContentPaths.ValidateRelative(path);
            string export = Name(row.At("export"));
            var source = resolve(path, sha);
            if (source.Bytes.Count > MaximumSourceBytes)
            {
                row.Error("hook source exceeds numeric-profile budget");
            }

            string text;
            try
            { text = new UTF8Encoding(false, true).GetString(source.Bytes.ToArray()); }
            catch (DecoderFallbackException) { row.Error("hook source must be valid UTF-8"); return null!; }
            values.Add(new(new(id, site, RuleHookApi.Version, RuleHookApi.NumericProfile, path, sha, export,
                requirement ? RuleHookValueKind.Boolean : RuleHookValueKind.Integer, minimum, maximum, new(fields)), text));
        }
        return new(values);
    }

    private static string Name(ContentReader value)
    {
        string name = value.Text();
        if (name.Length > 96 || !(char.IsAsciiLetter(name[0]) || name[0] == '_')
            || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
        {
            value.Error("expected a bounded Lua identifier");
        }

        return name;
    }

    public static RuleHookBindings? Bind(OwnedList<GameplayHook> hooks, RuleDefinitions rules, IRuleHookCompiler? compiler)
    {
        if (hooks.Count == 0)
        {
            return null;
        }

        if (compiler is null)
        {
            throw new ContentException("hook-provider-required", "hooks", "selected rules require an explicit pure-hook provider");
        }

        string identity = compiler.Identity;
        if (identity.Length != 64 || identity.Any(c => !(c is >= '0' and <= '9' or >= 'a' and <= 'f')))
        {
            throw new ContentException("hook-provider-identity", "hooks", "provider must expose its canonical SHA-256 identity");
        }

        List<(BoundRuleHookDefinition, IRuleHookProgram)> bound = [];
        foreach (var hook in hooks)
        {
            var definition = hook.Definition;
            if (definition.Profile != compiler.Profile)
            {
                throw new ContentException("hook-provider-profile", definition.Id, "provider does not implement the declared resource profile");
            }

            var fields = new OwnedList<BoundRuleHookInput>(definition.Inputs.Select(input => new BoundRuleHookInput(input.Name,
                input.Fact is { } fact ? RuleBehaviorContent.BindHookFact(fact, definition.Site, rules) : null, input.Integer)));
            var signature = new RuleHookSignature(definition.Id, definition.Site, definition.Export, definition.Result,
                definition.Minimum, definition.Maximum, new(fields.Select(f => new RuleHookField(f.Name,
                    f.Fact is null ? RuleHookValueKind.Integer : RuleHookValueKind.Boolean))));
            int requirement = RuleBehaviorSites.Requirements.ToList().IndexOf(definition.Site),
                modifier = RuleBehaviorSites.Modifiers.ToList().IndexOf(definition.Site);
            var selected = new BoundRuleHookDefinition(signature, definition.Api, definition.Profile, definition.Path, definition.Sha256,
                requirement >= 0 ? (RuleRequirementSite)requirement : null, modifier >= 0 ? (RuleModifierSite)modifier : null, fields);
            bound.Add((selected, compiler.Compile(signature, hook.Source)));
        }
        return new(identity, bound);
    }
}
