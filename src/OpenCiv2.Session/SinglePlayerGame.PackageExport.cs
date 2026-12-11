using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerGame
{
    /// <summary>Author a fresh scenario from a settled native world. This bounded profile keeps
    /// authored definitions unchanged. It is not an exact resume or a transfer of script authority.</summary>
    public ContentArchive ExportScenarioPackage()
    {
        CheckAlive();
        if (!Ready || Editor.Status is not { Available: true, Enabled: true })
        { throw new InvalidOperationException("Package export requires an idle world with editing enabled"); }
        if (nativeScenario is null || nativeScenario.Profile.Pack.Scenarios.Single(s => s.Id == nativeScenario.Profile.Id).RuleSource != ScenarioRuleSource.Package)
        { throw new NotSupportedException("Current-world package export requires package-owned content"); }
        if (ScenarioScriptsEnabled || runtime.ScenarioAuthorityUsed || runtime.World.ScenarioVariables.Schema is not null)
        { throw new NotSupportedException("Current-world package export does not yet support enabled scenario tasks or scenario variables"); }
        var sourceFlags = RuleCompatibility.CaptureUnitFlags(NativeRules.Load(nativeScenario.Profile.Pack).Input);
        var liveFlags = RuleCompatibility.CaptureUnitFlags(runtime.Process.Rules.Definitions);
        if (GameRuleIdentityContent.Create(bundle, runtime.Process.Rules.Definitions) != RuleIdentity
            || TribeRuleState.CaptureChanges(runtime.Process.Rules) is not null
            || sourceFlags.Where((value, i) => value != (liveFlags?[i] ?? 0u)).Any())
        { throw new NotSupportedException("Live rule edits must be authored into the package before current-world export"); }
        if (nativeScenario.Events.Capture(runtime.World).EditedSounds is not null)
        { throw new NotSupportedException("Live event edits must be authored into the package before current-world export"); }
        if (nativeScenario.Profile.Content.Packs.Count >= ContentArchive.MaximumPacks)
        { throw new NotSupportedException("The current package has no room for a starting-world overlay"); }
        _ = new ScenarioBriefingContent(nativeScenario.Profile.Pack, nativeScenario.Profile.Id);
        var storage = new PackageWorldStorage();
        // Use the existing admitted and journaled F06 scenario writer. Its accepted preparation
        // remains applied even if later archive construction or external publication fails.
        if (ExportScenario("current-world.SCN", storage) != CoreSaveStatus.Success || storage.Bytes is null)
        { throw new IOException("Could not prepare the starting scenario world"); }
        return ScenarioPackageExport.Create(nativeScenario.Profile.Content, nativeScenario.Profile.Id, storage.Bytes);
    }

    private sealed class PackageWorldStorage : IFileStorage
    {
        public byte[]? Bytes { get; private set; }
        public CoreInput? Read(string path) => throw new NotSupportedException();
        public bool Remove(string path) => throw new NotSupportedException();
        public CoreOutput Replace(string path) => new Output(this);
        private sealed class Output(PackageWorldStorage owner) : CoreOutput
        {
            private readonly MemoryStream stream = new();
            protected override bool WriteItem(ReadOnlySpan<byte> bytes) { stream.Write(bytes); return true; }
            protected override bool Finish() { owner.Bytes = stream.ToArray(); stream.Dispose(); return true; }
        }
    }
}
