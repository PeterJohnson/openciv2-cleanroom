using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum RuleHookValueKind { Boolean, Integer }

/// <summary>An owned primitive. No world, entity, table or query-client references cross this boundary.</summary>
public readonly record struct RuleHookValue(RuleHookValueKind Kind, int Value)
{
    public static RuleHookValue Boolean(bool value) => new(RuleHookValueKind.Boolean, value ? 1 : 0);
    public static RuleHookValue Integer(int value) => new(RuleHookValueKind.Integer, value);
}

public sealed record RuleHookField(string Name, RuleHookValueKind Kind);

/// <summary>The primitive signature after a content adapter has resolved the site's declared facts.</summary>
public sealed record RuleHookSignature(string Id, string Site, string Export, RuleHookValueKind Result,
    int Minimum, int Maximum, OwnedList<RuleHookField> Fields);

public interface IRuleHookProgram
{
    RuleHookSignature Signature { get; }
    RuleHookValue Invoke(OwnedList<RuleHookValue> inputs, CancellationToken cancellationToken = default);
}

/// <summary>Explicit optional host capability. Compilation must not execute source or retain invocation state.</summary>
public interface IRuleHookCompiler
{
    string Profile { get; }
    string Identity { get; }
    IRuleHookProgram Compile(RuleHookSignature signature, string source);
}

public static class RuleHookApi
{
    public const string Version = "openciv2-rule-hooks/1";
    public const string NumericProfile = "openciv2-numeric-lua-pilot/1";
}

/// <summary>Safe diagnostics contain identifiers and fixed codes, never Lua errors or captured facts.</summary>
public sealed class RuleHookException(string hook, string site, string code)
    : Exception($"Rule hook '{hook}' at '{site}': {code}")
{
    public string Hook { get; } = hook;
    public string Site { get; } = site;
    public string Code { get; } = code;
}
