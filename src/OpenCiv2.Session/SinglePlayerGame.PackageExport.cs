using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerGame
{
    /// <summary>Author a fresh scenario from a settled native world. Accepted rule changes become
    /// native defaults for fresh starts. It is not an exact resume or a transfer of script authority.</summary>
    public ContentArchive ExportScenarioPackage()
    {
        CheckAlive();
        if (!Ready || Editor.Status is not { Available: true, Enabled: true })
        { throw new InvalidOperationException("Package export requires an idle world with editing enabled"); }
        if (nativeScenario is null || nativeScenario.Profile.Pack.Scenarios.Single(s => s.Id == nativeScenario.Profile.Id).RuleSource != ScenarioRuleSource.Package)
        { throw new NotSupportedException("Current-world package export requires package-owned content"); }
        var content = nativeScenario.Profile.Content;
        if (runtime.World.ScenarioVariables.Capture() is { } variables
            && variables.Schema.Definitions.Where((entry, i) => entry.Initial != variables.Values[i]).Any())
        { content = ScenarioPackageDefaults.Apply(content, ScenarioPackageDefaults.Values(variables.Schema, variables.Values)); }
        var sourceFlags = RuleCompatibility.CaptureUnitFlags(NativeRules.Load(nativeScenario.Profile.Pack).Input);
        var liveFlags = RuleCompatibility.CaptureUnitFlags(runtime.Process.Rules.Definitions);
        NativeRuleEdits? edits = null;
        if (GameRuleIdentityContent.Create(bundle, runtime.Process.Rules.Definitions) != RuleIdentity
            || TribeRuleState.CaptureChanges(runtime.Process.Rules) is not null
            || sourceFlags.Where((value, i) => value != (liveFlags?[i] ?? 0u)).Any())
        { edits = NativeRuleEdits.Capture(nativeScenario.Profile.Pack, runtime.Process.Rules); }
        var snapshot = nativeScenario.Events.Capture(runtime.World);
        var events = snapshot.EditedSounds is null ? null : NativeEventExport.Encode(snapshot, runtime.Process.Rules.Definitions.Snapshot());
        if (nativeScenario.Profile.Content.Packs.Count >= ContentArchive.MaximumPacks)
        { throw new NotSupportedException("The current package has no room for a starting-world overlay"); }
        _ = new ScenarioBriefingContent(nativeScenario.Profile.Pack, nativeScenario.Profile.Id);
        var storage = new PackageWorldStorage();
        // Use the existing admitted and journaled F06 scenario writer. Its accepted preparation
        // remains applied even if later archive construction or external publication fails.
        if (ExportScenario("current-world.SCN", storage) != CoreSaveStatus.Success || storage.Bytes is null)
        { throw new IOException("Could not prepare the starting scenario world"); }
        var archive = ScenarioPackageExport.Create(content, nativeScenario.Profile.Id, storage.Bytes, edits, events);
        if (events is not null)
        {
            var bindings = nativeScenario.Events.CaptureBindings(runtime.World);
            _ = NativeEventContent.Load(archive.Load(), runtime.Process.Rules.Definitions.Snapshot(), bindings.CivilizationNames);
        }
        return archive;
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
