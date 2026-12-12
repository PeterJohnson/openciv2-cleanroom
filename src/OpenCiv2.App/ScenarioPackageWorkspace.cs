using OpenCiv2.Base;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.App;

/// <summary>Host-only package authoring. Validation captures resources but grants no
/// execution authority and never installs a candidate over a running game.</summary>
public sealed record ScenarioPackageDraft(string Path, string Manifest, OwnedList<string> Parents, string Locale, string Variables = "", string GlobalRules = "");
public sealed record ScenarioPackageCandidate(ContentArchive Content, ResolvedPack Pack)
{
    public OwnedList<ScenarioGlobalRules.Field> GlobalRules { get; } = ScenarioGlobalRules.Read(Pack);
}
public interface IScenarioPackageWorkspace
{
    Task<string> ReadManifestAsync(string path, CancellationToken cancellation);
    Task<ScenarioPackageCandidate> ValidateAsync(ScenarioPackageDraft draft, CancellationToken cancellation);
    Task ExportAsync(ScenarioPackageCandidate candidate, string path, CancellationToken cancellation);
}
