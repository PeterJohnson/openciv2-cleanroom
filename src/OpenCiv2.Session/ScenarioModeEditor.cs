using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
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
        public ScenarioFolderPreview? PreviewFolder(ScenarioModeEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            if (edit.Kind != ScenarioModeEditKind.Folder || Validate(edit, out var state) is not null
                || state.ConfirmationRequired || state.Directory != state.Home
                || FolderPath(state, edit.Folder!) is not { } path)
            { return null; }
            var events = game.runtime.World.Events.Collection;
            var native = game.nativeScenario?.Events.InspectBindings(game.runtime.World).Where(b => b.Resource is not null)
                .Select(b => b.Identity).ToHashSet();
            var names = Enumerable.Range(0, events.Count).Select(events.At)
                .Where(e => e.Values.Actions.PlayWaveFile && native?.Contains(e.Identity) != true)
                .Select(e => e.Strings[ScenarioPresentationActions.WaveNameField])
                .Where(name => name.Present).Select(name => name.Value).Distinct(StringComparer.Ordinal);
            return new(path, new(names));
        }
        private string? Validate(ScenarioModeEdit edit, out ScenarioModeInspection state)
        {
            state = Inspect()!;
            if (state is null)
            { return "editor_busy"; }
            if (state.Revision == ulong.MaxValue)
            { return "revision_exhausted"; }
            if (edit.Revision != state.Revision)
            { return "stale_target"; }
            int revisions = edit.Kind == ScenarioModeEditKind.Folder ? 3 : state.ConfirmationRequired && state.Directory != state.Home ? 2 : 1;
            if (state.Revision > ulong.MaxValue - (ulong)revisions)
            { return "revision_exhausted"; }
            if (!Enum.IsDefined(edit.Kind) || edit.Kind == ScenarioModeEditKind.Prepare && edit.Folder is not null
                || edit.Kind == ScenarioModeEditKind.Folder && (edit.Folder is null || edit.Confirm))
            { return "invalid_edit"; }
            return null;
        }
        private static string? FolderPath(ScenarioModeInspection state, string name)
        {
            if (name.Length is < 1 or > 8 || name.Any(c => !(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9'
                || "!#$%&'()-@^_`{}~".Contains(c))))
            { return null; }
            name = name.ToUpperInvariant();
            string path = state.Home.TrimEnd('\\', '/') + "\\SCENARIO\\" + name;
            return path.Length + "\\SOUND".Length >= 260 || path.Length + name.Length + 5 >= 260 ? null : path;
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
                string? failure = Validate(edit, out var state);
                if (failure is not null)
                { return Reject(failure); }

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

                string? path = FolderPath(state, edit.Folder!);
                if (path is null)
                { return Reject("invalid_folder"); }
                string name = edit.Folder!.ToUpperInvariant();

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
