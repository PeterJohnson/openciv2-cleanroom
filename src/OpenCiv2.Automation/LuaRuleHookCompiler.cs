using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Automation;

/// <summary>Explicit host-selected provider; identity binds API, profile, pinned runtime and compiled sources.</summary>
public sealed class LuaRuleHookCompiler : IRuleHookCompiler, IRuleCalculationCompiler
{
    public string Profile => LuaRuleHook.Profile;
    public string CalculationProfile => RuleCalculationApi.Profile;
    public string Identity { get; } = Fingerprint();
    public IRuleHookProgram Compile(RuleHookSignature signature, string source) => new LuaRuleHook(signature, source);
    public IRuleCalculationProgram CompileCalculation(RuleCalculationSignature signature, string source) => new LuaRuleCalculation(signature, source);

    private static string Fingerprint()
    {
        var builds = new[] { typeof(OwnedList<>).Assembly, typeof(RuleHookSignature).Assembly, typeof(LuaRuleHook).Assembly }
            .Select(BuildIdentity.Read).OrderBy(b => b.Assembly, StringComparer.Ordinal);
        string value = string.Join('\n', RuleHookApi.Version, LuaRuleHook.Profile, RuleCalculationApi.Version, RuleCalculationApi.Profile, "LuaCSharp/0.5.8",
            string.Join('\n', builds.Select(build => string.Join('\n', build.Assembly, build.Sdk, build.Runtime, build.Target, build.Configuration,
                string.Join('\n', build.Sources.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value))))));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }
}
