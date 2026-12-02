using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum ScenarioModeEditKind { Prepare = 0, Folder = 1 }
public sealed record ScenarioModeEdit(ScenarioModeEditKind Kind, ulong Revision, bool Confirm = false, string? Folder = null);
public sealed record ScenarioModeInspection(ulong Revision, bool Scenario, bool Editing, bool ConfirmationRequired, string Home, string Directory);
public sealed record ScenarioFolderPreview(string Directory, OwnedList<string> ClassicWaves);
public sealed record ScenarioModeResult(InputReceipt Receipt, bool FolderRequired);
/// <summary>Observed host filesystem outcomes. They carry no permission to access recorded paths.</summary>
public sealed record ScenarioModeOutput(bool? Exists, bool? DirectoryCreated, bool? SoundCreated,
    ReplaySaveStatus? SaveStatus, string? AttemptedSha256);
/// <summary>S03 §7 trusted owner capability. A cancelled folder draft retains accepted preparation.</summary>
public interface IScenarioModeEditor
{
    ScenarioModeInspection? Inspect();
    /// <summary>Pure admitted folder path and active classic sounds; no filesystem existence check.</summary>
    ScenarioFolderPreview? PreviewFolder(ScenarioModeEdit edit);
    ScenarioModeResult Apply(ScenarioModeEdit edit);
}
