using System.Collections.Immutable;
using OpenCiv2.Base;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Classic;

namespace OpenCiv2.Formats.Content;

/// <summary>The stock native rule components, admitted through the same readers as content packs.
/// This is a ruleset, not a complete presentation/content pack.</summary>
public sealed record ClassicRuleBundle(RuleInput Rules, NameCatalog CityNames, CityPreferenceUpdate CityPreferences, OwnedList<ResolvedFile> Sources);

public static class ClassicRulesContent
{
    private static readonly Lazy<ClassicRuleBundle> BuiltinValue = new(Load);
    public static ClassicRuleBundle Builtin => BuiltinValue.Value;

    private static ClassicRuleBundle Load()
    {
        var rules = Document("rules.json", "163cae26da033a8418342bac81e33c9d586edcafedc4549d0935ed02d4e209be");
        var compatibility = Document("classic-compatibility.json", "eef0748ffebc575f3b2f566287205b9db6b5e224510a617b9b8add089e48e6c4");
        var names = Document("city-names.json", "f7020b5a2b10ce42144127630975cb752298f7758d7b5a23cd06f1ca410b7555");
        var preferences = Document("city-preferences.json", "ea03a598801441f365157549ce81748640af52e0f5f422dcf099f3d84816f4a5");
        var components = ImmutableSortedDictionary<string, ResolvedDocument>.Empty
            .Add("rules", rules).Add("cityNames", names).Add("cityPreferences", preferences);
        var selected = new ResolvedPack(new([]), GameplayContent.Target, "en", "en", components,
            ImmutableSortedDictionary<string, ImmutableSortedDictionary<string, ResolvedDocument>>.Empty,
            compatibility, new([]), new([]), new(rules.File.Owner, null, GameplayContent.Builtin));
        var input = NativeRules.Load(selected).Input;
        return new(input,
            NativeCityContent.LoadNames(selected, input.Definitions, TextComparison.AsciiNameEqual).Catalog,
            NativeCityContent.LoadPreferences(selected, input.Definitions, TextComparison.AsciiNameEqual).Update,
            new([rules.File, compatibility.File, names.File, preferences.File]));
    }

    private static ResolvedDocument Document(string name, string expectedHash)
    {
        using var stream = typeof(ClassicRulesContent).Assembly.GetManifestResourceStream("OpenCiv2.Gameplay." + name)
            ?? throw new InvalidOperationException("Missing builtin classic component: " + name);
        using var output = new MemoryStream();
        stream.CopyTo(output);
        byte[] bytes = output.ToArray();
        string identity = "builtin:" + GameplayContent.Target + "/rules/2/" + name;
        string hash = ContentIdentity.Sha256(bytes);
        if (hash != expectedHash)
        {
            throw new ContentException("hash-mismatch", identity, "Builtin classic component changed without registration");
        }

        var owner = new PackIdentity(GameplayContent.Target + ".rules", "2", hash);
        return new(new(owner, new(name, identity, hash), new(bytes)), ContentJson.Parse(bytes, identity)!);
    }
}
