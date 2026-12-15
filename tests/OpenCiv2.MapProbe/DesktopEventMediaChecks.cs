using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // S03 accepted event media through the real desktop file envelope, including source-free restore.
    private static void EventMediaPersistence(string output, List<string> checks)
    {
        foreach (bool customRules in new[] { false, true })
            foreach (bool outputFailure in new[] { false, true })
            {
                string root = Path.GetFullPath(Path.Combine(output, "event-media-" + customRules + "-" + outputFailure));
                string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
                Directory.CreateDirectory(Path.Combine(home, "SOUND")); Directory.CreateDirectory(saves);
                byte[] wave = EventWave(); // Authored decodable PCM; no physical playback assertion.
                File.WriteAllBytes(Path.Combine(home, "SOUND", "NEW.WAV"), wave);
                using (var huge = File.Create(Path.Combine(home, "SOUND", "HUGE.WAV")))
                { huge.SetLength(ClassicGameplayResourcesCodec.MaximumWaveBytes + 1L); }
                FoundationSuite.WithScenarioModeOwner(home, (game, runtime) =>
                {
                    var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", runtime.World.Events.Collection, home, home);
                    using var content = new DesktopClassicGameplayContent(resources);
                    int publications = 0; content.ResourcesChanged += _ => ++publications;
                    var presentation = new SinglePlayerDesktopPresentation();
                    var port = DesktopEventEditor.Bind(game, content);
                    using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation)
                    { EventEditor = port };
                    DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "edited.oc2save"), new ClassicStorage(saves), primary: true);
                    Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "media editor enabled");
                    Apply(EventWorldEditKind.Begin);
                    ulong cancelled = Apply(EventWorldEditKind.AddTrigger, trigger: new EventTriggerEdit.Turn(2)).AddedEvent;
                    Apply(EventWorldEditKind.AddAction, cancelled, action: new EventActionEdit.PlayWaveFile("NEW"));
                    Apply(EventWorldEditKind.Cancel);
                    Require(ReferenceEquals(resources, content.Resources) && publications == 0, "cancel does not capture or publish draft media");
                    Apply(EventWorldEditKind.Begin);
                    ulong id = Apply(EventWorldEditKind.AddTrigger, trigger: new EventTriggerEdit.Turn(2)).AddedEvent;
                    Apply(EventWorldEditKind.AddAction, id, action: new EventActionEdit.PlayWaveFile("HUGE"));
                    var invalid = port.Inspect()!;
                    Require(port.Apply(new(EventWorldEditKind.Finish, invalid.Revision - 1, invalid.Session)).Receipt.Code == "stale_target",
                        "stale Finish performs no media capture");
                    Require(port.Apply(new(EventWorldEditKind.Finish, invalid.Revision, invalid.Session, 1)).Receipt.Code == "invalid_edit",
                        "malformed Finish performs no media capture");
                    var failure = Send(EventWorldEditKind.Finish);
                    Require(!failure.Receipt.Accepted && failure.Receipt.Code == "event_media_capture_failed" && failure.Open,
                        "capture failure keeps editing open for correction or cancellation");
                    Require(ReferenceEquals(resources, content.Resources) && publications == 0 && !owner.CanSaveNative
                        && !File.Exists(Path.Combine(home, "EVENTS.TXT")), "failed capture publishes no media or EVENTS and holds saving");
                    Apply(EventWorldEditKind.EditAction, id, action: new EventActionEdit.PlayWaveFile("NEW"));
                    Apply(EventWorldEditKind.AddAction, id, action: new EventActionEdit.ChangeMoney(-3, 999999));
                    Require(Apply(EventWorldEditKind.Finish).ClampNotice && ReferenceEquals(resources, content.Resources), "clamp notice does not capture media");
                    ulong dormant = Apply(EventWorldEditKind.AddTrigger, trigger: new EventTriggerEdit.Turn(3)).AddedEvent;
                    Apply(EventWorldEditKind.AddAction, dormant, action: new EventActionEdit.PlayWaveFile("HUGE"));
                    var view = port.Inspect()!;
                    Require(port.Apply(new(EventWorldEditKind.DeleteAction, view.Revision, view.Session, dormant, ActionKind: EventActionKind.PlayWaveFile)).Receipt.Accepted,
                        "newly deleted sound retains no active resource requirement");
                    ulong missing = Apply(EventWorldEditKind.AddTrigger, trigger: new EventTriggerEdit.Turn(4)).AddedEvent;
                    Apply(EventWorldEditKind.AddAction, missing, action: new EventActionEdit.PlayWaveFile("MISSING"));
                    if (outputFailure) { Apply(EventWorldEditKind.AddAction, id, action: new EventActionEdit.Text(new(["世界"]))); }
                    var finish = Apply(EventWorldEditKind.Finish);
                    string path = home + "\\SOUND\\NEW.WAV";
                    Require(!finish.Open && finish.Exported == !outputFailure && publications == 1, "Finish publishes once even when text output fails");
                    Require(content.WaveExists(path) && content.Resources.ReadWave(path)!.SequenceEqual(wave), "live media uses accepted archive");
                    Require(WaveAudio.Decode(content.Resources.ReadWave(path)!.ToArray()).Frames == 2, "accepted media remains decodable for playback");
                    Require(!content.WaveExists(home + "\\SOUND\\MISSING.WAV"), "missing new media is a captured absence");
                    content.Resources.ValidateEvents(runtime.World.Events.Collection);
                    Require(owner.SaveNative() == CoreSaveStatus.Success, "pre-attached save callback captures replacement resources");
                    byte[] image = File.ReadAllBytes(owner.NativeSavePath!);
                    var saved = DesktopSinglePlayerSaveCodec.Decode(image);
                    Require(saved.Resources.ReadWave(path)!.SequenceEqual(wave), "desktop file includes edited wave bytes");
                    Directory.Delete(home, true);
                    using var restored = DesktopSinglePlayerPersistence.Load(image, saves, new(), null, null, CancellationToken.None, null, null)!;
                    Require(restored.Game.RuleIdentity.CustomMode == customRules && restored.Game.RuleIdentity == game.RuleIdentity,
                        "source-free restore retains selected rule sources and identity");
                    Require(restored.Ready && restored.EventEditor is not null && restored.Save() == CoreSaveStatus.Success,
                        "source-free cold restore installs editor and resaves");
                    var restoredPort = restored.EventEditor!; var initial = restoredPort.Inspect()!;
                    Require(restoredPort.Apply(new(EventWorldEditKind.Begin, initial.Revision)).Receipt.Accepted, "restored media editor opens without files");
                    var opened = restoredPort.Inspect()!;
                    var done = restoredPort.Apply(new(EventWorldEditKind.Finish, opened.Revision, opened.Session));
                    Require(done.Receipt.Accepted && !done.Open && done.Exported == false, "unchanged media needs no source during Finish despite failed EVENTS output");
                    Require(restored.Save() == CoreSaveStatus.Success, "restored Finish preserves native saving");
                    var resaved = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(restored.SavePath));
                    Require(ClassicGameplayResourcesCodec.Encode(saved.Resources).SequenceEqual(ClassicGameplayResourcesCodec.Encode(resaved.Resources)),
                        "cold resave preserves captured media exactly");
                    EventWorldResult Send(EventWorldEditKind kind, ulong target = 0, EventTriggerEdit? trigger = null, EventActionEdit? action = null)
                    {
                        var inspection = port.Inspect()!;
                        return port.Apply(new(kind, inspection.Revision, inspection.Session, target, trigger, action));
                    }
                    EventWorldResult Apply(EventWorldEditKind kind, ulong target = 0, EventTriggerEdit? trigger = null, EventActionEdit? action = null)
                    {
                        var result = Send(kind, target, trigger, action); Require(result.Receipt.Accepted, "media edit accepted: " + kind + " " + result.Receipt.Code); return result;
                    }
                }, customRules);
                checks.Add("events-media-publication-cold-file-restore-custom-" + customRules + "-output-failure-" + outputFailure);
            }
        NativeEventMediaPersistence(output, checks);
        static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }
    }
    internal static byte[] EventWave()
    {
        var bytes = new ByteWriter();
        bytes.Append("RIFF"u8); bytes.U32(38); bytes.Append("WAVEfmt "u8); bytes.U32(16);
        bytes.U16(1); bytes.U16(1); bytes.U32(8000); bytes.U32(8000); bytes.U16(1); bytes.U16(8);
        bytes.Append("data"u8); bytes.U32(2); bytes.Append([128, 129]);
        return bytes.ToArray();
    }

    private static void NativeEventMediaPersistence(string output, List<string> checks)
    {
        string root = Path.GetFullPath(Path.Combine(output, "event-media-native"));
        string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
        if (Directory.Exists(home)) { Directory.Delete(home, true); }
        Directory.CreateDirectory(Path.Combine(home, "SOUND")); Directory.CreateDirectory(saves);
        byte[] wave = EventWave(); File.WriteAllBytes(Path.Combine(home, "SOUND", "NEW.WAV"), wave);
        FoundationSuite.WithScenarioCreationOwner((game, _, _) =>
        {
            Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "native fixture enables file-context inspection");
            var files = game.EventEditor(new(_ => true, new EventUiStorage())).Inspect()!.Files!;
            File.WriteAllText(Path.Combine(home, "DESCRIBE." + files.Language), DesktopEncyclopediaFixture.Describe);
            File.WriteAllText(Path.Combine(home, "PEDIA." + files.Language), DesktopEncyclopediaFixture.Pedia);
            var resources = ClassicGameplayResources.Capture(new(home), new(files.Working, files.Search, files.Home, files.Language), "GAME", new(), files.Directory, files.Home);
            Require(resources.Encyclopedia.IsCaptured, "native source captures future Civilopedia text");
            var provider = new EventMediaScenarioPersistence();
            byte[] image = DesktopScenarioResourcesCodec.Encode(EventMediaScenarioPersistence.Encode(game.CaptureNativeScenarioOwner()), resources, provider.MaximumBytes);
            using var recording = new DesktopNativeReplay(new string('a', 64), new string('b', 64));
            using var owner = DesktopScenarioResources.Load(image, saves, new(), null, null, CancellationToken.None, provider,
                _ => throw new InvalidOperationException("No scripts in this test"), recording)!;
            owner.NotifyExecutionBoundary();
            Require(owner.Editor.Status.Enabled, "native media editor remains enabled after restore");
            var port = owner.EventEditor!;
            Apply(EventWorldEditKind.Begin);
            ulong id = Apply(EventWorldEditKind.AddTrigger, trigger: new EventTriggerEdit.Turn(9999)).AddedEvent;
            Apply(EventWorldEditKind.AddAction, id, action: new EventActionEdit.NativeSound(port.Inspect()!.Audio[0].Id));
            Apply(EventWorldEditKind.Finish);
            var native = DesktopScenarioResourcesCodec.Decode(provider.Save(), provider.MaximumBytes);
            Require(owner.ScenarioModeEditor!.PreviewFolder(new(ScenarioModeEditKind.Folder, owner.ScenarioModeEditor.Inspect()!.Revision, Folder: "shift"))!.ClassicWaves.Count == 0, "folder preview excludes native audio paths");
            Require(native.Resources.Waves.Count == 0, "native sound selection never captures its package path as a classic file");
            Apply(EventWorldEditKind.Begin);
            Apply(EventWorldEditKind.EditAction, id, action: new EventActionEdit.PlayWaveFile("NEW"));
            Apply(EventWorldEditKind.Finish);
            image = provider.Save();
            var classic = DesktopScenarioResourcesCodec.Decode(image, provider.MaximumBytes);
            string path = resources.ScenarioDirectory + "\\SOUND\\NEW.WAV";
            Require(classic.Resources.ReadWave(path)!.SequenceEqual(wave), "native scenario save callback captures replaced classic media");
            var mode = owner.ScenarioModeEditor!;
            Directory.CreateDirectory(Path.Combine(home, "SCENARIO"));
            var folder = mode.PreviewFolder(new(ScenarioModeEditKind.Folder, mode.Inspect()!.Revision, Folder: "shift"))!;
            Require(folder.ClassicWaves.Contains("NEW.WAV"), "folder preview includes the active classic choice");
            Require(mode.Apply(new(ScenarioModeEditKind.Folder, mode.Inspect()!.Revision, Folder: "shift")).Receipt.Accepted,
                "native scenario accepts folder transition");
            File.WriteAllBytes(Path.Combine(home, "SCENARIO", "SHIFT", "SOUND", "MOVED.WAV"), wave);
            Apply(EventWorldEditKind.Begin);
            Apply(EventWorldEditKind.EditAction, id, action: new EventActionEdit.PlayWaveFile("MOVED"));
            Apply(EventWorldEditKind.Finish);
            image = provider.Save();
            var moved = DesktopScenarioResourcesCodec.Decode(image, provider.MaximumBytes);
            string movedPath = folder.Directory + "\\SOUND\\MOVED.WAV";
            Require(moved.Resources.ScenarioDirectory == folder.Directory && moved.Resources.ReadWave(movedPath)!.SequenceEqual(wave),
                "native scenario file keeps the accepted directory and its subsequently edited media");
            Require(moved.Resources.Encyclopedia.IsCaptured && moved.Resources.Encyclopedia.ScenarioDescribePresent == false
                && moved.Resources.Encyclopedia.ScenarioPediaPresent == false, "accepted folder captures Civilopedia absences before creation");
            Require(moved.Resources.Encyclopedia.Description(OpenCiv2.Formats.Content.EncyclopediaKind.Concept, 0, true).Text == "Captured concept\r\n",
                "concept fallback remains captured after a scenario folder transition");
            // A later resource publication must not rewrite the initial replay inputs.
            // Sound edit frames will apply their own bytes at their recorded position.
            recording.UseResources(new(moved.Resources.Working, moved.Resources.Context, moved.Resources.ScenarioDirectory,
                moved.Resources.MediaHome, new(new(moved.Resources.Text.Resources.Select(r => r with
                { Bytes = new([99]), ResolvedPath = r.ResolvedPath.Length == 0 ? "late/present" : r.ResolvedPath }))), new(moved.Resources.Waves.Select(w =>
                    w with { Bytes = w.Bytes is null ? new([7]) : new([8]) }))));
            owner.Dispose();
            byte[] replay = recording.Capture();
            var tape = DesktopNativeReplayCodec.Decode(replay);
            var environment = DesktopNativeReplayCodec.DecodeEnvironment(tape.Environment);
            Require(ClassicTextSnapshotCodec.Encode(moved.Resources.Text).SequenceEqual(environment.Text),
                "native replay keeps first text bytes and absences and adds accepted folder inputs");
            Require(environment.Waves.Single(w => w.Path == path).Bytes!.SequenceEqual(wave),
                "native replay environment follows accepted media publication");
            Require(environment.Waves.Single(w => w.Path == movedPath).Bytes!.SequenceEqual(wave),
                "native replay retains media from the changed directory");
            var missing = environment.Waves.Where(w => moved.Resources.ReadWave(w.Path) is null).ToArray();
            Require(missing.Length != 0 && missing.All(w => w.Bytes is null),
                "native replay retains captured absences after later resource publication");
            var media = new DesktopCapturedMedia(environment.Working, resources.ScenarioDirectory, resources.MediaHome,
                environment.Waves, () => folder.Directory);
            Require(media.ScenarioDirectory == folder.Directory && media.WaveExists(movedPath), "replay media follows the current directory");
            media.PlayWave(movedPath);
            Directory.Delete(home, true);
            _ = DesktopNativeReplay.Replay(replay, new string('a', 64), null);
            using var restored = DesktopScenarioResources.Load(image, saves, new(), null, null, CancellationToken.None, provider,
                _ => throw new InvalidOperationException(), null)!;
            var roundTrip = DesktopScenarioResourcesCodec.Decode(provider.Save(), provider.MaximumBytes);
            Require(ClassicTextSnapshotCodec.Encode(roundTrip.Resources.Text).SequenceEqual(ClassicTextSnapshotCodec.Encode(moved.Resources.Text)),
                "native source-free restore and resave retains the complete Civilopedia input closure");
            Require(roundTrip.Resources.ScenarioDirectory == folder.Directory && roundTrip.Resources.ReadWave(movedPath)!.SequenceEqual(wave), "native scenario media survives source-free restore and resave");
            EventWorldResult Apply(EventWorldEditKind kind, ulong target = 0, EventTriggerEdit? trigger = null, EventActionEdit? action = null)
            {
                var view = port.Inspect()!; var result = port.Apply(new(kind, view.Revision, view.Session, target, trigger, action));
                Require(result.Receipt.Accepted, "native media edit accepted: " + kind + " " + result.Receipt.Code); return result;
            }
        }, home: home);
        checks.Add("events-native-media-file-restore-isolated-replay");
        static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }
    }

    // Minimal no-task provider exercises the production scenario resource wrapper and its
    // archive callback. Actual Lua/step task envelopes retain their separate qualification.
    private sealed class EventMediaScenarioPersistence : IDesktopScenarioPersistence, IDesktopScenarioRestore
    {
        private SinglePlayerDesktopGame? live;
        private Func<byte[], byte[]>? archive;
        public int MaximumBytes => NativeScenarioOwnerStateCodec.MaximumBytes + 8;
        public NativeScenarioOwnerState Owner { get; private set; } = null!;
        public bool SupportsReplay => true;
        public OwnedList<ClientIdentity> PlayerAuthorizations => new([]);
        public static byte[] Encode(NativeScenarioOwnerState owner) => "OC2DSK01"u8.ToArray().Concat(NativeScenarioOwnerStateCodec.Encode(owner)).ToArray();
        public IDesktopScenarioRestore Read(byte[] bytes)
        { Owner = NativeScenarioOwnerStateCodec.Decode(bytes.AsSpan(8)); return this; }
        public bool Approve(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation) => true;
        public void Attach(SinglePlayerDesktopGame owner, NativeScenarioOwnerRestoration restoration, SinglePlayerDesktopPresentation presentation, Func<byte[], byte[]> archive)
        { live = owner; this.archive = archive; }
        public byte[] Save() => archive!(Encode(live!.Game.CaptureNativeScenarioOwner()));
        public void Prepare(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation presentation, Func<byte[], byte[]> archive) => throw new NotSupportedException();
        public void PreparePlayer(SinglePlayerDesktopGame owner, DesktopPlayerSave save) => throw new NotSupportedException();
        public IDesktopPlayerRestore ReadPlayer(byte[] bytes, NativeSinglePlayerOwnerState engine) => throw new NotSupportedException();
    }

}
