namespace OpenCiv2.Contracts;

/// <summary>Effective ordinary-game rule identity. Source receipts remain separate from these
/// normalized values; classic file bytes cannot carry a custom continuation's identity.</summary>
public sealed record GameRuleIdentity(string Format, string Target, string BundleId, string Revision,
    bool CustomMode, string GameplaySha256, string BehaviorSha256, string BindingSha256, string RulesSha256)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? HookBindingsSha256 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? HookProviderSha256 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? CalculationBindingsSha256 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? CalculationProviderSha256 { get; init; }
}
