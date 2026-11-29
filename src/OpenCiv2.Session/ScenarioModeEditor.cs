using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed record ScenarioFolderServices(Func<string, bool> Exists, Func<string, bool> CreateDirectory, IFileStorage Output);
public sealed partial class SessionRuntime
{
    internal ulong EditorRevision => state.Revision;
}
public sealed partial class SinglePlayerGame
{
    /// <summary>Issue the separately trusted S03 scenario-mode port with explicit host filesystem services.</summary>
    public IScenarioModeEditor ScenarioModeEditor(ScenarioFolderServices services)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Exists);
        ArgumentNullException.ThrowIfNull(services.CreateDirectory);
        ArgumentNullException.ThrowIfNull(services.Output);
        return new ModeEditor(this, services);
    }
    private sealed class ModeEditor(SinglePlayerGame game, ScenarioFolderServices services) : IScenarioModeEditor
    {
        public ScenarioModeInspection? Inspect()
        {
            game.CheckAlive();
            var status = game.runtime.EditorStatus;
            return status.Available ? new(game.runtime.EditorRevision, status.Scenario, status.Enabled, !status.Enabled && !status.EverCheated,
                game.files.Text.Home, game.files.ScenarioDirectory) : null;
        }
        public ScenarioModeResult Apply(ScenarioModeEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            bool? exists = null, directory = null, sound = null;
            ReplaySaveStatus? saved = null;
            string? digest = null;
            try
            {
                var result = Execute();
                recorder?.Record(new SinglePlayerReplayInput.ScenarioMode(edit, result, new(exists, directory, sound, saved, digest),
                    Convert.ToHexStringLower(SHA256.HashData(NativeWorldCodec.Encode(game.runtime.World, game.runtime.Process))),
                    NativeScenarioOwnerStateCodec.EditorFilesSha256(game.files, game.runtime.World)), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }

            ScenarioModeResult Reject(string code) => new(new(false, code), false);
            ScenarioModeResult Execute()
            {
                var state = Inspect();
                if (state is null)
                {
                    return Reject("editor_busy");
                }

                if (state.Revision == ulong.MaxValue)
                {
                    return Reject("revision_exhausted");
                }

                if (edit.Revision != state.Revision)
                {
                    return Reject("stale_target");
                }

                int revisions = edit.Kind == ScenarioModeEditKind.Folder ? 3 : state.ConfirmationRequired && state.Directory != state.Home ? 2 : 1;
                if (state.Revision > ulong.MaxValue - (ulong)revisions)
                {
                    return Reject("revision_exhausted");
                }

                if (!Enum.IsDefined(edit.Kind) || edit.Kind == ScenarioModeEditKind.Prepare && edit.Folder is not null
                    || edit.Kind == ScenarioModeEditKind.Folder && (edit.Folder is null || edit.Confirm))
                {
                    return Reject("invalid_edit");
                }

                var world = game.runtime.World;
                using var pin = game.runtime.PinWorld();
                if (edit.Kind == ScenarioModeEditKind.Prepare)
                {
                    if (state.ConfirmationRequired)
                    {
                        if (!edit.Confirm)
                        {
                            return Reject("editor_confirmation_required");
                        }

                        world.Globals.Status.Cheated = true;
                        world.Globals.GameOptions.CheatMode = true;
                        game.runtime.Publish();
                    }
                    else if (world.Globals.GameOptions.CheatMode && state.Scenario && state.Directory != state.Home)
                    {
                        world.Globals.Status.Scenario = false;
                        game.runtime.Publish();
                        return new(new(true, ""), false);
                    }
                    if (state.Directory == state.Home)
                    {
                        return new(new(true, ""), true);
                    }

                    world.Globals.GameOptions.CheatMode = true;
                    world.Globals.Status.Scenario = true;
                    game.runtime.Publish();
                    return new(new(true, ""), false);
                }
                if (state.ConfirmationRequired || state.Directory != state.Home)
                {
                    return Reject("edit_unavailable");
                }

                string name = edit.Folder!;
                if (name.Length is < 1 or > 8 || name.Any(c => !(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9'
                    || "!#$%&'()-@^_`{}~".Contains(c))))
                {
                    return Reject("invalid_folder");
                }

                name = name.ToUpperInvariant();
                string path = state.Home.TrimEnd('\\', '/') + "\\SCENARIO\\" + name;
                // S03's declared ASCII filename profile and bounded path repair.
                if (path.Length + "\\SOUND".Length >= 260 || path.Length + name.Length + 5 >= 260)
                {
                    return Reject("invalid_folder");
                }

                exists = services.Exists(path);
                if (exists.Value)
                {
                    return Reject("folder_exists");
                }

                directory = services.CreateDirectory(path);
                game.files.ScenarioDirectory = path;
                game.runtime.Publish();
                sound = services.CreateDirectory(path + "\\SOUND");
                using var output = new ReplaySaveStorage(services.Output);
                saved = ClassicGameFiles.Save(game.runtime, game.files, path + "\\" + name + ".SCN", true, output) == CoreSaveStatus.Success
                    ? ReplaySaveStatus.Success : ReplaySaveStatus.Output;
                digest = output.AttemptedSha256();
                world.Globals.GameOptions.CheatMode = true;
                world.Globals.Status.Scenario = true;
                game.runtime.Publish();
                return new(new(true, directory == true && sound == true && saved == ReplaySaveStatus.Success ? "" : "scenario_folder_output_failed"), false);
            }
        }
    }
}
