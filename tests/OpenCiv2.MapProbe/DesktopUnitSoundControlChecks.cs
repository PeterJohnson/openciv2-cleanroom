using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void UnitSoundControls(string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
        {
            string tag = "sound-controls-" + native, home = Path.GetFullPath(Path.Combine(output, tag));
            if (Directory.Exists(home)) { Directory.Delete(home, true); }
            string folder = Path.Combine(home, "SOUND"), fallback = Path.Combine(home, "fallback");
            Directory.CreateDirectory(folder); Directory.CreateDirectory(Path.Combine(fallback, "SOUND"));
            byte[] wave = EventWave(), replacement = EventWave(); replacement[^1] = 140;
            string target = Path.Combine(folder, "HELISHOT.WAV");
            File.WriteAllBytes(Path.Combine(fallback, "SOUND", "HELISHOT.WAV"), wave);
            void Run(SinglePlayerGame game, SessionRuntime runtime)
            {
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable sound UI fixture");
                using var content = new DesktopClassicGameplayContent(ClassicGameplayResources.Capture(new(home),
                    new(home, home, home), "GAME", new EventCollection(), home, fallback));
                var rules = DesktopUnitRuleEditor.Bind(game, content); var sound = DesktopUnitSoundEditor.Bind(game, content);
                var picker = new SoundPicker(); var media = new SoundPreviewMedia();
                var panel = new UnitRuleEditorPanel(rules, () => { }, sound, picker, media);
                var scroll = new ScrollViewer { Content = panel, Background = Brushes.White };
                var window = new Window { Width = 800, Height = 600, Content = scroll }; window.Show(); Dispatcher.UIThread.RunJobs();
                panel.Load(); panel.Refresh(true); Click("begin");
                ((ComboBox)panel.Controls["unit"]).SelectedIndex = 29;
                ((ComboBox)panel.Controls["domain"]).SelectedIndex = 1;
                ((TextBox)panel.Controls["attack"]).Text = "2"; ((TextBox)panel.Controls["range"]).Text = "0";
                Require(!panel.Controls["sounds"].IsEnabled, "unstaged fields cannot open sounds"); Click("stage");
                Click("abilities"); for (int i = 0; i < 15; ++i) { ((CheckBox)panel.Controls["ability-" + i]).IsChecked = false; }
                Click("abilities-accept"); Click("sounds");
                Require(!panel.Controls["unit"].IsEffectivelyEnabled && !panel.Controls["finish"].IsEnabled, "sound child holds parent controls");
                Require(panel.Controls["sounds.attack-choose"].IsEnabled && panel.Controls["sounds.crash-choose"].IsEnabled
                    && !panel.Controls["sounds.bomb-choose"].IsEnabled, "staged helicopter roles select available controls");
                var options = runtime.World.Globals.GameOptions; var random = runtime.GameplayRandom.Capture(); ulong revision = sound.Inspect(29)!.Revision;
                Click("sounds.attack-preview");
                Require(media.Last!.Caption == "HELISHOT.WAV" && media.Last.Audio!.Samples[1] == 1 / 128f, "current preview falls back to home sound");
                File.WriteAllBytes(target, replacement); Click("sounds.attack-preview");
                Require(media.Last!.Audio!.Samples[1] == 12 / 128f, "scenario sound overrides home preview");
                File.WriteAllBytes(target, [1, 2]); Click("sounds.attack-preview");
                Require(Feedback().Contains("supported WAV", StringComparison.Ordinal), "invalid scenario override does not silently preview fallback");
                File.Delete(target);
                Require(runtime.World.Globals.GameOptions == options && runtime.GameplayRandom.Capture() == random
                    && sound.Inspect(29)!.Revision == revision, "previews do not change options, RNG or editor revision");
                picker.Next = Task.FromResult<StoredDocument?>(new("bad.wav", [1, 2])); Click("sounds.attack-choose");
                Require(!panel.Controls["sounds.draft"].IsVisible && Feedback().Contains("Cannot select", StringComparison.Ordinal), "invalid WAV does not create a replacement draft");
                picker.Next = Task.FromResult<StoredDocument?>(null); Click("sounds.attack-choose");
                Require(!File.Exists(target), "picker cancellation writes no file");
                Select(replacement); Click("sounds.selected-preview");
                Require(media.Last!.Audio!.Samples[1] == 12 / 128f && !File.Exists(target), "selected-file preview precedes publication");
                Click("sounds.replace");
                Require(File.ReadAllBytes(target).SequenceEqual(replacement) && rules.Inspect()!.Open && !game.CanSaveContinuation,
                    "explicit replacement writes fixed effect while parent stays held");
                File.Delete(target); Click("sounds.attack-preview");
                Require(media.Last!.Audio!.Samples[1] == 12 / 128f, "preview retains published audio after source removal");
                Select(wave); Directory.Move(folder, folder + "-held"); Click("sounds.replace"); Directory.Move(folder + "-held", folder);
                Require(Feedback().Contains("could not be written", StringComparison.Ordinal), "missing SOUND reports retained accepted output failure");
                Select(wave); var current = rules.Inspect()!; var stalePreview = sound.Inspect(29)!;
                rules.Apply(new(UnitRuleEditKind.Rename, current.Revision, current.Session, 29, Name: "Renamed rotor"));
                Require(((IUnitSoundPreviewSource)sound).Preview(stalePreview, UnitSoundSlot.Attack).Receipt.Code == "stale_editor",
                    "stale preview is rejected before reading files");
                Click("sounds.replace"); Require(Feedback().Contains("Close and reopen", StringComparison.Ordinal) && !File.Exists(target), "stale selection rejects before writing");
                Click("sounds.close");
                Require(((ComboBox)panel.Controls["unit"]).Items[29]!.ToString()!.Contains("Renamed rotor", StringComparison.Ordinal),
                    "closing a stale sound child refreshes parent row names");
                Click("sounds");
                Select(wave); Click("sounds.discard"); Require(!panel.Controls["sounds.draft"].IsVisible, "discard selected WAV retains the independent sound");
                var pending = new TaskCompletionSource<StoredDocument?>(); picker.Next = pending.Task; Click("sounds.attack-choose");
                Require(!panel.Controls["sounds.attack-preview"].IsEnabled, "file selection holds competing sound commands");
                Click("sounds.close"); Click("sounds"); pending.SetResult(new("late.wav", wave)); Dispatcher.UIThread.RunJobs();
                Require(picker.LastCancellation.IsCancellationRequested && !panel.Controls["sounds.draft"].IsVisible, "closing abandons late file selection");
                media.Pending = new(); Click("sounds.attack-preview"); Click("sounds.stop");
                Require(media.LastCancellation.IsCancellationRequested, "stop cancels the active preview");
                media.Pending.SetResult(MediaResult.Cancelled); Dispatcher.UIThread.RunJobs(); media.Pending = null;
                media.Pending = new(); Click("sounds.attack-preview"); Click("sounds.close"); Click("sounds");
                media.Pending.SetResult(MediaResult.Completed); Dispatcher.UIThread.RunJobs(); media.Pending = null;
                Require(media.LastCancellation.IsCancellationRequested && Feedback() == "", "late preview completion cannot overwrite reopened child feedback");
                Select(replacement); Click("sounds.replace");
                panel.Controls["sounds.close"].BringIntoView(); Dispatcher.UIThread.RunJobs();
                Require(panel.Controls["sounds.close"].TranslatePoint(new(0, 0), scroll) is { Y: >= 0 and < 600 }, "small window reaches sound close controls");
                using (var image = new RenderTargetBitmap(new(800, 600), new(96, 96)))
                {
                    scroll.Measure(new(800, 600)); scroll.Arrange(new(0, 0, 800, 600)); scroll.UpdateLayout();
                    image.Render(scroll); image.Save(Path.Combine(home, "controls.png"), PngBitmapEncoderOptions.Default);
                }
                Click("cancel"); Require(File.ReadAllBytes(target).SequenceEqual(replacement) && game.Editor.Status.Available,
                    "parent cancellation retains accepted sound and releases gameplay");
                Click("begin"); ((ComboBox)panel.Controls["unit"]).SelectedIndex = 29;
                ((TextBox)panel.Controls["attack"]).Text = "1"; Click("stage");
                ((TextBox)panel.Controls["attack"]).Text = "0"; Click("stage"); Click("sounds");
                Require(Enum.GetValues<UnitSoundSlot>().All(s => !panel.Controls["sounds." + s.ToString().ToLowerInvariant() + "-choose"].IsEnabled),
                    "zero staged attack disables every sound role");
                Click("sounds.close"); ((TextBox)panel.Controls["attack"]).Text = "2";
                ((ComboBox)panel.Controls["domain"]).SelectedIndex = 1; ((TextBox)panel.Controls["range"]).Text = "0";
                Click("stage"); Click("sounds"); media.Pending = new(); Click("sounds.attack-preview");
                window.Close(); Dispatcher.UIThread.RunJobs();
                Require(media.LastCancellation.IsCancellationRequested, "detaching the view cancels playback");
                media.Pending.SetResult(MediaResult.Cancelled); Dispatcher.UIThread.RunJobs(); media.Pending = null;
                panel.Cancel();

                void Select(byte[] bytes) { picker.Next = Task.FromResult<StoredDocument?>(new("selected.wav", bytes)); Click("sounds.attack-choose"); }
                string Feedback() => ((TextBlock)panel.Controls["sounds.feedback"]).Text ?? "";
                void Click(string id)
                {
                    Dispatcher.UIThread.RunJobs();
                    var button = (Button)panel.Controls[id];
                    if (!button.IsEffectivelyEnabled) { throw new InvalidOperationException("Disabled sound control: " + id); }
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
                }
                void Require(bool condition, string message)
                { if (!condition) { throw new InvalidOperationException(message); } checks.Add(tag + ": " + message); }
            }
            if (native) { FoundationSuite.WithScenarioCreationOwner((game, runtime, _) => Run(game, runtime), home: home); }
            else { FoundationSuite.WithScenarioModeOwner(home, Run); }
        }
    }
    private sealed class SoundPicker : IFileTransfer
    {
        public Task<StoredDocument?> Next = Task.FromResult<StoredDocument?>(null);
        public CancellationToken LastCancellation;
        public Task<StoredDocument?> ImportAsync(CancellationToken cancellation) { LastCancellation = cancellation; return Next; }
        public Task<ExportResult> ExportAsync(StoredDocument document) => throw new NotSupportedException();
    }
    private sealed class SoundPreviewMedia : IPresentationMedia
    {
        public MediaRequest? Last;
        public CancellationToken LastCancellation;
        public TaskCompletionSource<MediaResult>? Pending;
        public Task<MediaResult> PlayAsync(MediaRequest request, CancellationToken cancellation = default)
        { Last = request; LastCancellation = cancellation; return Pending?.Task ?? Task.FromResult(MediaResult.Completed); }
    }
}
