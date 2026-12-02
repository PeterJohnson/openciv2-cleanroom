using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void ScenarioMediaDirectories(string output, List<string> checks)
    {
        foreach (bool customRules in new[] { false, true })
            foreach (bool parentExists in new[] { false, true })
            {
                string root = Path.GetFullPath(Path.Combine(output, "folder-media-" + customRules + "-" + parentExists));
                string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
                if (Directory.Exists(home)) { Directory.Delete(home, true); }
                Directory.CreateDirectory(Path.Combine(home, "SOUND")); Directory.CreateDirectory(saves);
                if (parentExists) { Directory.CreateDirectory(Path.Combine(home, "SCENARIO")); }
                File.WriteAllBytes(Path.Combine(home, "SOUND", "HOME.WAV"), EventWave());
                FoundationSuite.WithScenarioModeOwner(home, (game, runtime) =>
                {
                    Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable media fixture editing");
                    runtime.World.Globals.GameOptions.Sound = true;
                    var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", runtime.World.Events.Collection, home, home);
                    using var content = new DesktopClassicGameplayContent(resources);
                    var events = DesktopEventEditor.Bind(game, content);
                    var mode = DesktopScenarioFolders.Bind(game, content);
                    using var directMedia = new ClassicGameMedia(new(home), home, home, scenarioDirectory: () => game.ClassicScenarioDirectory);
                    var presentation = new SinglePlayerDesktopPresentation();
                    using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation)
                    { EventEditor = events, ScenarioModeEditor = mode };
                    DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "folder.oc2save"), new ClassicStorage(saves), primary: true);
                    EventWorldResult Edit(EventWorldEditKind kind, ulong id = 0, EventTriggerEdit? trigger = null, EventActionEdit? action = null)
                    {
                        var view = events.Inspect()!; var result = events.Apply(new(kind, view.Revision, view.Session, id, trigger, action));
                        Require(result.Receipt.Accepted, "accepted folder-media event edit: " + kind); return result;
                    }
                    Edit(EventWorldEditKind.Begin);
                    ulong id = Edit(EventWorldEditKind.AddTrigger, trigger: new EventTriggerEdit.Turn(100)).AddedEvent;
                    Edit(EventWorldEditKind.AddAction, id, action: new EventActionEdit.PlayWaveFile("HOME"));
                    Edit(EventWorldEditKind.Finish);
                    var entry = runtime.World.Events.Collection.Find(id)!;
                    var observed = new ObservedFolderMedia(content);
                    var actions = new ScenarioPresentationActions(runtime.World, observed, lines => lines, () => { });
                    actions.Wave(entry); Require(observed.Played == home + "\\SOUND\\HOME.WAV", "initial media uses original directory");
                    var before = content.Resources;
                    var state = mode.Inspect()!;
                    Require(mode.PreviewFolder(new(ScenarioModeEditKind.Folder, state.Revision, Folder: "../bad")) is null, "invalid folder has no media preview");
                    Require(!mode.Apply(new(ScenarioModeEditKind.Folder, state.Revision - 1, Folder: "new")).Receipt.Accepted
                        && ReferenceEquals(before, content.Resources), "stale folder does not publish media");
                    if (parentExists)
                    {
                        File.WriteAllText(Path.Combine(home, "SCENARIO", "TAKEN"), "preserve");
                        Require(mode.Apply(new(ScenarioModeEditKind.Folder, state.Revision, Folder: "taken")).Receipt.Code == "folder_exists"
                            && ReferenceEquals(before, content.Resources), "existing file blocks folder and media changes");
                    }
                    var result = mode.Apply(new(ScenarioModeEditKind.Folder, mode.Inspect()!.Revision, Folder: "new"));
                    string selected = home + "\\SCENARIO\\NEW";
                    Require(result.Receipt.Accepted && result.Receipt.Code == (parentExists ? "" : "scenario_folder_output_failed"), "folder output preserves S03 success/failure boundary");
                    Require(game.ClassicScenarioDirectory == selected && content.ScenarioDirectory == selected, "published owner and live media directories agree");
                    Require(directMedia.ScenarioDirectory == selected && directMedia.WaveExists(home + "\\SOUND\\HOME.WAV"), "direct desktop media follows owner directory and keeps home fallback");
                    Require(!content.WaveExists(selected + "\\SOUND\\HOME.WAV"), "new folder retains explicit sound absence");
                    actions.Wave(entry); Require(observed.Played == home + "\\SOUND\\HOME.WAV", "S02 falls back to captured home sound after folder publication");
                    if (parentExists)
                    {
                        File.WriteAllBytes(Path.Combine(home, "SCENARIO", "NEW", "SOUND", "NEW.WAV"), EventWave());
                        Edit(EventWorldEditKind.Begin); Edit(EventWorldEditKind.EditAction, id, action: new EventActionEdit.PlayWaveFile("NEW")); Edit(EventWorldEditKind.Finish);
                        actions.Wave(entry); Require(observed.Played == selected + "\\SOUND\\NEW.WAV", "subsequent event edit captures sound from the selected folder");
                    }
                    else { Require(!Directory.Exists(Path.Combine(home, "SCENARIO")), "missing parent is not implicitly created"); }
                    Require(owner.SaveNative() == CoreSaveStatus.Success, "ordinary native file captures changed directory");
                    byte[] image = File.ReadAllBytes(owner.NativeSavePath!);
                    var saved = DesktopSinglePlayerSaveCodec.Decode(image);
                    Require(saved.Resources.ScenarioDirectory == selected, "native envelope stores published media context");
                    Directory.Delete(home, true);
                    using var restored = DesktopSinglePlayerPersistence.Load(image, saves, new(), null, null, CancellationToken.None, null, null)!;
                    Require(restored.Game.RuleIdentity.CustomMode == customRules && restored.Game.RuleIdentity == game.RuleIdentity,
                        "scenario-mode restore retains selected custom rules");
                    Require(restored.Game.ClassicScenarioDirectory == selected && restored.ScenarioModeEditor is not null && restored.Save() == CoreSaveStatus.Success,
                        "source-free restore reattaches folder editing and native saving");
                    var copy = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(restored.SavePath));
                    Require(ClassicGameplayResourcesCodec.Encode(copy.Resources).SequenceEqual(ClassicGameplayResourcesCodec.Encode(saved.Resources)), "source-free resave retains media context exactly");
                }, customRules);
                checks.Add("scenario-folder-media-save-restore-custom-" + customRules + "-parent-" + parentExists);
            }
        string limitHome = Path.GetFullPath(Path.Combine(output, "folder-media-limit")); Directory.CreateDirectory(limitHome);
        FoundationSuite.WithScenarioModeOwner(limitHome, (game, runtime) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var port = game.EventEditor(new(_ => true, new EventUiStorage()));
            var view = port.Inspect()!; port.Apply(new(EventWorldEditKind.Begin, view.Revision));
            view = port.Inspect()!; var added = port.Apply(new(EventWorldEditKind.AddTrigger, view.Revision, view.Session, Trigger: new EventTriggerEdit.Turn(100)));
            view = port.Inspect()!; port.Apply(new(EventWorldEditKind.AddAction, view.Revision, view.Session, added.AddedEvent, Action: new EventActionEdit.PlayWaveFile("HOME")));
            view = port.Inspect()!; port.Apply(new(EventWorldEditKind.Finish, view.Revision, view.Session));
            var resources = ClassicGameplayResources.Capture(new(limitHome), new(limitHome, limitHome, limitHome), "GAME", runtime.World.Events.Collection, limitHome, limitHome)
                .CaptureAdditionalWaves(Enumerable.Range(1, 127).Select(i => "W" + i));
            using var content = new DesktopClassicGameplayContent(resources);
            var mode = DesktopScenarioFolders.Bind(game, content); var state = mode.Inspect()!;
            var result = mode.Apply(new(ScenarioModeEditKind.Folder, state.Revision, Folder: "limit"));
            Require(result.Receipt.Code == "scenario_media_capture_failed" && !result.Receipt.Accepted && result.FolderRequired,
                "archive exhaustion rejects folder before mutation");
            Require(mode.Inspect() == state && ReferenceEquals(resources, content.Resources)
                && !Directory.Exists(Path.Combine(limitHome, "SCENARIO")), "archive rejection preserves directories, resources and draft revision");
        });
        checks.Add("scenario-folder-media-limit-preflight");
        FoundationSuite.WithScenarioModeOwner(limitHome, (game, runtime) =>
        {
            var resources = ClassicGameplayResources.Capture(new(limitHome), new(limitHome, limitHome, limitHome), "GAME", runtime.World.Events.Collection, limitHome, limitHome);
            using var content = new DesktopClassicGameplayContent(resources);
            var mode = DesktopScenarioFolders.Bind(game, content);
            Require(mode.Apply(new(ScenarioModeEditKind.Prepare, mode.Inspect()!.Revision, true)).FolderRequired, "empty graph prepares folder");
            Require(mode.Apply(new(ScenarioModeEditKind.Folder, mode.Inspect()!.Revision, Folder: "empty")).Receipt.Accepted, "empty graph accepts folder");
            Require(content.Resources.Waves.Count == 0 && content.ScenarioDirectory == game.ClassicScenarioDirectory
                && content.ScenarioDirectory == limitHome + "\\SCENARIO\\EMPTY", "directory publication does not depend on adding wave records");
        });
        checks.Add("scenario-folder-media-empty-graph");
        static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }
    }
    private sealed class ObservedFolderMedia(DesktopClassicGameplayContent content) : IScenarioMedia
    {
        public string? Played;
        public string ScenarioDirectory => content.ScenarioDirectory;
        public string HomeDirectory => content.HomeDirectory;
        public bool WaveExists(string path) => content.WaveExists(path);
        public void PlayWave(string path) { _ = WaveAudio.Decode(content.Resources.ReadWave(path)!.ToArray()); Played = path; }
        public int CdTrackCount() => 0;
        public void CloseCd() { }
        public void PlayCdTrack(int track, bool forced) => throw new NotSupportedException();
    }
}
