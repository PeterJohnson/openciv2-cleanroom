using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Content;

public sealed record GameplayCalculation(RuleCalculationDefinition Definition, string Source);

public static class RuleCalculationContent
{
    internal static OwnedList<GameplayCalculation> Load(ContentReader rows, Func<string, string, ContentSource> resolve)
    {
        if (rows.ArraySize() > 3)
        {
            rows.Error("too many calculation bindings");
        }

        HashSet<string> ids = new(StringComparer.Ordinal);
        HashSet<RuleCalculationSite> sites = [];
        List<GameplayCalculation> values = [];
        for (int i = 0; i < rows.ArraySize(); ++i)
        {
            var row = rows.Element(i);
            row.Fields(["id", "site", "api", "profile", "path", "sha256", "export", "binding", "facts"]);
            string id = row.At("id").Id(), name = row.At("site").Text();
            var selectedSite = Enum.GetValues<RuleCalculationSite>().Where(s => RuleCalculationApi.Name(s) == name).Cast<RuleCalculationSite?>().SingleOrDefault();
            if (selectedSite is null)
            { row.Error("unknown calculation site"); return null!; }
            var site = selectedSite.Value;
            if (id.Length > 96 || !ids.Add(id) || !sites.Add(site))
            {
                row.Error("duplicate or invalid calculation binding");
            }

            row.At("api").Constant(RuleCalculationApi.Version);
            row.At("profile").Constant(RuleCalculationApi.Profile);
            row.At("binding").Constant("replace");
            string export = Name(row.At("export"));
            var facts = row.At("facts");
            if (facts.ArraySize() > 32)
            {
                facts.Error("too many calculation facts");
            }

            HashSet<string> names = new(RuleCalculationBindings.Fields(site).Select(f => f.Name), StringComparer.Ordinal);
            List<RuleHookInput> inputs = [];
            for (int j = 0; j < facts.ArraySize(); ++j)
            {
                var fact = facts.Element(j);
                fact.Fields(["name", "fact"]);
                string field = Name(fact.At("name"));
                if (!names.Add(field))
                {
                    fact.Error("duplicate or reserved input name");
                }

                inputs.Add(new(field, RuleBehaviorContent.ParseHookFact(fact.At("fact")), null));
            }
            string path = row.At("path").Text(), sha = row.At("sha256").Sha256();
            ContentPaths.ValidateRelative(path);
            var source = resolve(path, sha);
            if (source.Bytes.Count > 16384)
            {
                row.Error("calculation source exceeds profile budget");
            }

            string text;
            try
            { text = new UTF8Encoding(false, true).GetString(source.Bytes.ToArray()); }
            catch (DecoderFallbackException) { row.Error("calculation source must be UTF-8"); return null!; }
            values.Add(new(new(id, site, RuleCalculationApi.Version, RuleCalculationApi.Profile,
                path, sha, export, new(inputs)), text));
        }
        return new(values);
    }
    private static string Name(ContentReader reader)
    {
        string value = reader.Text();
        if (value.Length > 96 || !(char.IsAsciiLetter(value[0]) || value[0] == '_') || value.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
        {
            reader.Error("expected a bounded Lua identifier");
        }

        return value;
    }

    public static RuleCalculationBindings? Bind(OwnedList<GameplayCalculation> calculations, RuleDefinitions rules, IRuleCalculationCompiler? compiler)
    {
        if (calculations.Count == 0)
        {
            return null;
        }

        if (compiler is null)
        {
            throw new ContentException("calculation-provider-required", "calculations", "selected calculations require a provider");
        }

        string identity = compiler.Identity;
        if (identity.Length != 64 || identity.Any(c => !(c is >= '0' and <= '9' or >= 'a' and <= 'f')))
        {
            throw new ContentException("calculation-provider-identity", "calculations", "provider must expose a canonical SHA-256 identity");
        }

        List<(BoundRuleCalculationDefinition, IRuleCalculationProgram)> bound = [];
        foreach (var calculation in calculations)
        {
            var definition = calculation.Definition;
            if (definition.Profile != compiler.CalculationProfile)
            {
                throw new ContentException("calculation-provider-profile", definition.Id, "provider does not implement the selected profile");
            }

            var facts = new OwnedList<BoundRuleHookInput>(definition.Facts.Select(f => new BoundRuleHookInput(f.Name,
                RuleBehaviorContent.BindCalculationFact(f.Fact!, rules), null)));
            var signature = new RuleCalculationSignature(definition.Id, definition.Site, definition.Export,
                new(RuleCalculationBindings.Fields(definition.Site).Concat(facts.Select(f => new RuleHookField(f.Name, RuleHookValueKind.Boolean)))));
            var selected = new BoundRuleCalculationDefinition(signature, definition.Api, definition.Profile, definition.Path, definition.Sha256, facts);
            bound.Add((selected, compiler.CompileCalculation(signature, calculation.Source)));
        }
        return new(identity, bound);
    }
}
