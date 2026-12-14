using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum ReplaySaveStatus { Success, Output }

/// <summary>Owner-side replay inputs, including controller lifetime and persistence. These
/// are not script capabilities or classic file fields.</summary>
public abstract record SinglePlayerReplayInput
{
    private protected SinglePlayerReplayInput() { }
    public sealed record Command(ControllerId? Controller, LocalReplayStep Step) : SinglePlayerReplayInput;
    // Shared wire vocabulary; only the native-hotseat-owner/1 runner admits these.
    // Authentication records outcomes and presence, never password text.
    public sealed record HotseatAdvance(bool Changed) : SinglePlayerReplayInput;
    public sealed record HotseatAccess(bool Accepted, bool PasswordSupplied, bool Granted) : SinglePlayerReplayInput;
    public sealed record HotseatHandoff(bool Accepted, bool PasswordSupplied) : SinglePlayerReplayInput;
    public sealed record HotseatRetire(CommandId Id, bool Retired) : SinglePlayerReplayInput;
    public sealed record HotseatUpdates(ControllerId Controller) : SinglePlayerReplayInput;
    /// <summary>Version 34: delivery of one host timer registration. Clock and scheduler
    /// inputs belong to the independently supplied host transcript, not this identity.</summary>
    public sealed record HotseatTimerCallback(ulong Registration) : SinglePlayerReplayInput;
    /// <summary>Version 34: suspend or resume the desktop timer around an outer owner view.</summary>
    public sealed record HotseatTimerControl(bool Resume) : SinglePlayerReplayInput;

    public sealed record Bind(ControllerId Controller, ControllerKind Kind) : SinglePlayerReplayInput;
    public sealed record Revoke(ControllerId Controller) : SinglePlayerReplayInput;
    public sealed record Save(string Path, ReplaySaveStatus Status, string? AttemptedSha256) : SinglePlayerReplayInput
    {
        public bool RuleContinuation { get; init; }
        public bool ScenarioExport { get; init; }
        public bool MapExport { get; init; }
    }
    public sealed record Stop : SinglePlayerReplayInput;
    public sealed record Editor(WorldEdit Edit, InputReceipt Receipt, string WorldSha256) : SinglePlayerReplayInput;
    public sealed record ControlEditor(ControlWorldEdit Edit, InputReceipt Receipt, string WorldSha256) : SinglePlayerReplayInput;
    public sealed record AdvanceRules(AdvanceRuleEdit Edit, AdvanceRuleResult Result, RuleFileOutput Output,
        string WorldSha256, string DraftSha256) : SinglePlayerReplayInput;
    public sealed record ImprovementRules(ImprovementRuleEdit Edit, ImprovementRuleResult Result, RuleFileOutput Output,
        string WorldSha256, string DraftSha256) : SinglePlayerReplayInput;
    public sealed record UnitSound(UnitSoundEdit Edit, UnitSoundResult Result, UnitSoundDirectory? Directory, RuleFileOutput Output,
        string WorldSha256, string DraftSha256) : SinglePlayerReplayInput;
    public sealed record UnitAssetImport(UnitAssetImportEdit Edit, UnitAssetImportResult Result, UnitAssetRead? Source,
        string? PublishedSha256, string WorldSha256, string DraftSha256) : SinglePlayerReplayInput;
    public sealed record RuleAssetImport(RuleAssetImportEdit Edit, ClassicAssetTarget? Target, RuleAssetImportResult Result, AssetArchiveRead? Source,
        string? PublishedSha256, string WorldSha256, string DraftSha256, bool ConnectedTerrain = true) : SinglePlayerReplayInput;
    public sealed record RuleAssetExport(RuleAssetExportEdit Edit, ClassicAssetTarget? Target, RuleAssetExportResult Result,
        AssetArchiveRead? Source, RuleFileOutput Output, string WorldSha256, string DraftSha256, bool ConnectedTerrain = true) : SinglePlayerReplayInput;
    public sealed record PixelAsset(PixelAssetEdit Edit, ClassicAssetTarget? Target, PixelAssetResult Result,
        AssetArchiveRead? Source, string? PublishedSha256, RuleFileOutput Output, string WorldSha256, string DraftSha256,
        bool SampledKey = true, bool ConnectedTerrain = true) : SinglePlayerReplayInput;
    public sealed record CosmicRules(CosmicRuleEdit Edit, CosmicRuleResult Result, RuleFileOutput Output,
        string WorldSha256, string DraftSha256) : SinglePlayerReplayInput;
    public sealed record TribeRules(TribeRuleEdit Edit, TribeRuleResult Result, RuleFileOutput Output, RuleFileOutput CityOutput,
        string WorldSha256, string DraftSha256) : SinglePlayerReplayInput;
    public sealed record TerrainRules(TerrainRuleEdit Edit, TerrainRuleResult Result, RuleFileOutput Output,
        string WorldSha256, string DraftSha256) : SinglePlayerReplayInput;
    public sealed record UnitRules(UnitRuleEdit Edit, UnitRuleResult Result, RuleFileOutput Output, RuleFileOutput EventsOutput,
        string WorldSha256, string DraftSha256, string MediaSha256) : SinglePlayerReplayInput;
    public sealed record EventEditor(EventWorldEdit Edit, EventWorldResult Result, EventEditorOutput Output,
        string WorldSha256, string MediaSha256) : SinglePlayerReplayInput;
    public sealed record ScenarioMode(ScenarioModeEdit Edit, ScenarioModeResult Result, ScenarioModeOutput Output,
        string WorldSha256, string FilesSha256) : SinglePlayerReplayInput;
    public sealed record TerrainEditor(TerrainWorldEdit Edit, InputReceipt Receipt, string WorldSha256, string FilesSha256) : SinglePlayerReplayInput;
    public sealed record ScenarioEditor(ScenarioWorldEdit Edit, InputReceipt Receipt, string WorldSha256) : SinglePlayerReplayInput;
    public sealed record CivilizationEditor(CivilizationWorldEdit Edit, InputReceipt Receipt,
        string WorldSha256, string ProcessSha256) : SinglePlayerReplayInput;
    public sealed record GovernmentSelectionEditor(GovernmentSelectionWorldEdit Edit, CommandId Id, CommandStatus Status, string Code) : SinglePlayerReplayInput;
    public sealed record ResearchCompletionEditor(ResearchCompletionWorldEdit Edit, CommandId Id, CommandStatus Status, string Code) : SinglePlayerReplayInput;
    public sealed record ResearchChoiceEditor(ResearchChoiceWorldEdit Edit, CommandId Id, CommandStatus Status, string Code) : SinglePlayerReplayInput;
    public sealed record UnitCreationEditor(UnitCreationWorldEdit Edit, CommandId Id, CommandStatus Status, string Code) : SinglePlayerReplayInput;
    public sealed record DestructionEditor(DestructionWorldEdit Edit, CommandId Id, CommandStatus Status, string Code) : SinglePlayerReplayInput;
    public sealed record TechnologyEditor(TechnologyWorldEdit Edit, CommandId Id, CommandStatus Status, string Code) : SinglePlayerReplayInput;
    public sealed record ScenarioBind(ControllerId Controller, string ScriptSha256, uint ApiVersion, ScenarioGrant Grant) : SinglePlayerReplayInput
    { public string? TaskId { get; init; } }
    public sealed record ScenarioSubmit(ControllerId Controller, CommandRequest Request, CommandId Id,
        CommandStatus Status, string Code) : SinglePlayerReplayInput;
    public sealed record ScenarioCancel(ControllerId Controller, CommandId Id, InputReceipt Receipt) : SinglePlayerReplayInput;
    public sealed record ScenarioRevoke(ControllerId Controller) : SinglePlayerReplayInput;

    /// <summary>Consecutive owner advances with one pre-input view. The digest chains every
    /// original advance receipt and execution boundary, including intermediate results.</summary>
    public sealed record AdvanceRun(int Count, string AuditSha256) : SinglePlayerReplayInput;
}

/// <summary>Execution audit, not a restorable world checkpoint. Initial content/setup/storage
/// must be reconstructed by the owner from the initialization manifest bound by the tape.</summary>
public sealed record SinglePlayerReplayBoundary(ulong Session, byte Observer, ulong Revision,
    ulong NextCommand, ulong NextInteraction, ulong NextController, string GameplaySha256,
    string PresentationSha256, string CommandsSha256, bool Ready, bool NeedsInput, bool Stopped, long CompletedRounds)
{
    /// <summary>Version 6 native scenario authority/queue audit. Null for ordinary replay profiles.</summary>
    public string? ScenarioSha256 { get; init; }
}
/// <summary>Host view read by single-player presentation callbacks before an input runs.
/// Selection is a retained target, not permission to reveal or mutate that city.</summary>
public sealed record SinglePlayerReplayView(MapPoint Cursor, CityTarget? SelectedCity)
{
    // A selected city may only be inspected on the map. Preparing an open
    // window additionally affects automatic end-of-turn admission.
    public bool CityOpen { get; init; }
}
public sealed record SinglePlayerReplayFrame(SinglePlayerReplayInput Input, SinglePlayerReplayBoundary After)
{
    public SinglePlayerReplayView? View { get; init; }
}
public sealed record SinglePlayerReplayTape(string InitializationSha256, string ScriptSha256,
    SinglePlayerReplayBoundary Initial, OwnedList<SinglePlayerReplayFrame> Frames)
{
    /// <summary>Version 4 effective rule identity; absent only in historical formats 1–3.</summary>
    public string? RulesSha256 { get; init; }
}

/// <summary>Opaque resource identity. A codec never opens this name as a path.</summary>
public sealed record ReplayFileIdentity(string Name, long Length, string Sha256);

/// <summary>Versioned owner profile, exact implementation identity, selected input files and
/// scalar setup parameters. The profile defines required entries and their interpretation.</summary>
public sealed record SinglePlayerReplayInitialization(string Profile, string EngineSha256,
    OwnedList<ReplayFileIdentity> Files, OwnedList<NamedValue> Parameters);
public sealed record SinglePlayerReplayDocument(SinglePlayerReplayInitialization Initialization,
    SinglePlayerReplayTape Tape);
