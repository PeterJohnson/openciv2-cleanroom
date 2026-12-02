using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // S04 §5: actual desktop controls, independent drafts, ability child and native file outcomes.
    private static void UnitRuleEditing(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
        {
            string tag = native ? "scenario" : "ordinary";
            string home = Path.GetFullPath(Path.Combine(output, "unit-rule-home-" + tag)); Directory.CreateDirectory(home);
            byte[] prior = "; keep\r\n@UNITS\r\nold\r\n\r\n@NEXT\r\nkeep tail\r\n"u8.ToArray(); File.WriteAllBytes(Path.Combine(home, "RULES.TXT"), prior);
            void Run(SinglePlayerGame game, SessionRuntime runtime)
            {
                var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
                using var content = new DesktopClassicGameplayContent(OpenCiv2.Platform.Native.ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home));
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation)
                { UnitSoundEditor = DesktopUnitSoundEditor.Bind(game, null), UnitAssetImporter = DesktopUnitAssetImporter.Bind(game, content) };
                var port = DesktopUnitRuleEditor.Bind(game);
                var view = new SinglePlayerView(owner, presentation, painter, false, ruleEditor: DesktopAdvanceRuleEditor.Bind(game),
                    improvementEditor: DesktopImprovementRuleEditor.Bind(game), unitRuleEditor: port)
                { Background = Brushes.White };
                var window = new Window { Width = 1050, Height = 950, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(presentation.Cursor);
                ClickControl((Button)editor.Controls["mode"]); ClickControl((Button)editor.Controls["confirm"]);
                var scope = (ComboBox)editor.Controls["scope"]; scope.SelectedIndex = scope.Items.Cast<string>().ToList().IndexOf("Unit rules"); Dispatcher.UIThread.RunJobs();
                var panel = view.GetLogicalDescendants().OfType<UnitRuleEditorPanel>().Single(); var rules = runtime.Process.Rules.Definitions;
                RuleCompatibility.RestoreUnitFlags(rules, new(Enumerable.Repeat(0x8000U, 62)));
                var before = rules.Snapshot(); var random = runtime.GameplayRandom.Capture();
                Click("begin"); Require(!scope.IsEnabled && !game.CanSaveContinuation, "unit session holds operations and saves");
                Click("sounds"); Require(!panel.Controls["finish"].IsEnabled && panel.Controls["sounds.close"].IsEffectivelyVisible,
                    "ordinary/native game view wires the sound child"); Click("sounds.close");
                Click("images"); Require(!panel.Controls["finish"].IsEnabled && panel.Controls["images.close"].IsEffectivelyVisible,
                    "ordinary/native game view wires the image child"); Click("images.close");
                Require(Combo("unit").ItemCount == 62 && Combo("prerequisite").ItemCount == 102 && Combo("obsolete").ItemCount == 102, "unit and technology choices complete");
                Require(Combo("role").ItemCount == 8 && Combo("domain").ItemCount == 3, "role and domain order offered");
                Select("domain", 2); Set("holds", "17"); Select("domain", 1); Set("range", "19"); Select("domain", 0);
                Require(!panel.Controls["holds-field"].IsVisible && !panel.Controls["range-field"].IsVisible && Value("holds") == "17" && Value("range") == "19", "domain visibility preserves hidden values");
                Set("name", "Draft unit"); Set("cost", "bad"); Click("stage"); Require(Text("feedback").Contains("whole", StringComparison.Ordinal), "noninteger input rejected");
                Set("cost", "999"); Click("rename"); Require(Value("cost") == "999", "rename retains unsubmitted numbers");
                Set("name", "Pending name"); Click("stage"); Require(Value("cost") == "127" && Value("name") == "Pending name", "clamp preserves pending name"); Click("rename");
                uint flags = port.Inspect()!.Rows[0].Flags; Click("abilities"); Require(!panel.Controls["finish"].IsEnabled && !Combo("unit").IsEffectivelyEnabled, "ability child holds parent inputs");
                ((CheckBox)panel.Controls["ability-0"]).IsChecked = true; Click("abilities-cancel"); Require(port.Inspect()!.Rows[0].Flags == flags, "cancel abilities retains full flags");
                Click("abilities"); for (int i = 0; i < 15; ++i) { ((CheckBox)panel.Controls["ability-" + i]).IsChecked = i is 0 or 14; }
                Click("abilities-accept");
                Require(port.Inspect()!.Rows[0].Flags == 0x4001, "accept abilities captures low positions and clears upper bits");
                Select("unit", 61); Set("name", "Unstaged"); Select("unit", 0); Require(Value("name") == "Pending name" && Text("feedback").Contains("discarded", StringComparison.Ordinal), "navigation retains only staged drafts");
                window.Width = 800; window.Height = 600; Dispatcher.UIThread.RunJobs(); Layout(800, 600); panel.Controls["finish"].BringIntoView(); Dispatcher.UIThread.RunJobs(); Capture("small", 800, 600);
                Require(panel.Controls["finish"].TranslatePoint(new(0, 0), view) is { Y: >= 0 and < 560 }, "small window reaches Apply all");
                Click("cancel"); Require(rules.Snapshot() == before && RuleCompatibility.CaptureUnitFlags(rules)![0] == 0x8000, "whole cancel retains rules and flags");
                Click("begin"); Set("name", "Close draft"); Click("rename"); Click("abilities"); ClickControl((Button)editor.Controls["close"]);
                Require(rules.Snapshot() == before && game.Editor.Status.Available, "closing with abilities open cancels session"); editor.Open(presentation.Cursor);
                Click("begin"); Set("cost", "21"); var current = port.Inspect()!;
                port.Apply(new(UnitRuleEditKind.Fields, current.Revision, current.Session, 0, current.Rows[0].Fields with { Cost = 23 }));
                Click("stage"); Require(Text("feedback").Contains("changed", StringComparison.Ordinal), "stale draft rejected"); Click("reload"); Require(Value("cost") == "23", "reload restores latest draft");
                Set("name", "Applied unit"); Click("rename"); Set("movement", "999"); Set("hp", "999"); Select("domain", 2); Set("holds", "17"); Select("domain", 1); Set("range", "19"); Select("domain", 0); Click("stage");
                Click("abilities"); for (int i = 0; i < 15; ++i) { ((CheckBox)panel.Controls["ability-" + i]).IsChecked = i is 0 or 14; }
                Click("abilities-accept");
                Click("finish"); Require(port.Inspect()!.Open && Text("feedback").Contains("limited", StringComparison.Ordinal) && rules.Snapshot() == before, "correction notice precedes publication");
                Click("finish"); Require(rules.Units[0].Identity.Name == "Applied unit" && rules.Units[0].CostRows == 23 && rules.Units[0].HitPoints == 120
                    && rules.Units[0].Capacity == 17 && rules.Units[0].Range == 19 && StateConversion.EncodeUnitAbilities(rules.Units[0].Abilities) == 0x4001, "Apply publishes fields and abilities");
                byte[] backup = File.ReadAllBytes(Path.Combine(home, "RULES.BAK")); Require(ClassicText.DecodeWindows1252(backup).Contains("Applied unit", StringComparison.Ordinal)
                    && File.ReadAllBytes(Path.Combine(home, "RULES.TXT")).AsSpan().SequenceEqual(prior), "home unit export writes backup and preserves source");
                Require(Text("feedback").Contains("RULES.BAK", StringComparison.Ordinal), "backup notice visible"); Capture("applied", 800, 600);
                Click("begin"); Set("name", "世界"); Click("rename"); Click("finish");
                Require(rules.Units[0].Identity.Name == "世界" && Text("feedback").Contains("could not", StringComparison.Ordinal)
                    && File.ReadAllBytes(Path.Combine(home, "RULES.BAK")).AsSpan().SequenceEqual(backup), "failed encoding retains rules and previous backup"); Capture("failure", 800, 600);
                Require(runtime.GameplayRandom.Capture() == random, "unit controls consume no RNG"); window.Close(); checks.Add("unit-rule-controls-" + tag);
                void Click(string id) => ClickControl((Button)panel.Controls[id]);
                void Set(string id, string value) { ((TextBox)panel.Controls[id]).Text = value; Dispatcher.UIThread.RunJobs(); }
                void Select(string id, int index) { Combo(id).SelectedIndex = index; Dispatcher.UIThread.RunJobs(); }
                ComboBox Combo(string id) => (ComboBox)panel.Controls[id];
                string Value(string id) => ((TextBox)panel.Controls[id]).Text ?? "";
                string Text(string id) => ((TextBlock)panel.Controls[id]).Text ?? "";
                void Layout(int width, int height) { view.Measure(new(width, height)); view.Arrange(new(0, 0, width, height)); Dispatcher.UIThread.RunJobs(); }
                void Capture(string suffix, int width, int height) { Layout(width, height); using var bitmap = new RenderTargetBitmap(new(width, height), new(96, 96)); bitmap.Render(view); bitmap.Save(Path.Combine(output, "unit-rules-" + tag + "-" + suffix + ".png"), PngBitmapEncoderOptions.Default); }
            }
            if (native) { FoundationSuite.WithScenarioCreationOwner((game, runtime, _) => Run(game, runtime), home: home); }
            else { FoundationSuite.WithScenarioModeOwner(home, Run); }
        }
        UnitRuleMediaPersistence(output, checks);
        static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }
        static void ClickControl(Button button) { Require(button.IsEffectivelyEnabled, "enabled unit control: " + button.Content); button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
    }
    private static void UnitRuleMediaPersistence(string output, List<string> checks)
    {
        foreach (bool fail in new[] { false, true })
        {
            string home = Path.GetFullPath(Path.Combine(output, "unit-media-" + fail)); Directory.CreateDirectory(Path.Combine(home, "SOUND"));
            string saves = Path.Combine(home, "saves"); Directory.CreateDirectory(saves);
            byte[] wave = EventWave(); File.WriteAllBytes(Path.Combine(home, "SOUND", "NEW.WAV"), wave);
            using (var huge = File.Create(Path.Combine(home, "SOUND", "HUGE.WAV"))) { huge.SetLength(ClassicGameplayResourcesCodec.MaximumWaveBytes + 1L); }
            File.WriteAllBytes(Path.Combine(home, "RULES.TXT"), "@UNITS\nold\n\n"u8.ToArray());
            FoundationSuite.WithScenarioModeOwner(home, (game, runtime) =>
            {
                var entry = runtime.World.Events.Collection.Append(); entry.Values.Trigger = EventTrigger.Turn; entry.Values.Turn = 9999; entry.Values.Actions.PlayWaveFile = true;
                var shared = new EventString(runtime.Process.Rules.Definitions.Units[0].Identity.Name); entry.SetString(0, shared); entry.SetString(34, shared);
                var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", runtime.World.Events.Collection, home, home);
                using var content = new DesktopClassicGameplayContent(resources); int publications = 0; content.ResourcesChanged += _ => ++publications;
                var port = DesktopUnitRuleEditor.Bind(game, content); var presentation = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation) { UnitRuleEditor = port };
                DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "edited.oc2save"), new ClassicStorage(saves), primary: true);
                game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); Apply(UnitRuleEditKind.Begin); Apply(UnitRuleEditKind.Rename, "HUGE.WAV");
                var view = port.Inspect()!; var finish = new UnitRuleEdit(UnitRuleEditKind.Finish, view.Revision, view.Session);
                Require(port.PreviewClassicWaves(finish)!.Single() == "HUGE.WAV" && shared.Value != "HUGE.WAV", "preview follows aliases without live mutation");
                Require(port.Apply(finish with { Revision = view.Revision - 1 }).Receipt.Code == "stale_target" && publications == 0, "stale finish skips capture");
                Require(port.Apply(finish).Receipt.Code == "event_media_capture_failed" && port.Inspect()!.Open && publications == 0, "capture failure retains open draft and unchanged resources");
                Apply(UnitRuleEditKind.Cancel); Require(publications == 0 && shared.Value != "HUGE.WAV", "cancel publishes no media or names");
                Apply(UnitRuleEditKind.Begin); Apply(UnitRuleEditKind.Rename, "NEW.WAV");
                if (fail) { Directory.CreateDirectory(Path.Combine(home, "EVENTS.TXT")); }
                var draft = port.Inspect()!;
                Require(port.PreviewClassicWaves(new(UnitRuleEditKind.Finish, draft.Revision, draft.Session, Name: "unused")) is null, "malformed finish has no preview");
                port.Apply(new(UnitRuleEditKind.Fields, draft.Revision, draft.Session, 0, draft.Rows[0].Fields with { Cost = 999 }));
                Require(Apply(UnitRuleEditKind.Finish).ClampNotice && publications == 0, "correction notice performs no media capture");
                var result = Apply(UnitRuleEditKind.Finish); Require(result.Exported == true && result.EventsExported == !fail && publications == 1, "unit output outcomes are independent; resources publish once");
                string path = home + "\\SOUND\\NEW.WAV"; Require(content.Resources.ReadWave(path)!.SequenceEqual(wave) && shared.Value == "NEW.WAV", "renamed live wave is captured");
                Require(owner.SaveNative() == CoreSaveStatus.Success, "unit-renamed media can be saved"); byte[] image = File.ReadAllBytes(owner.NativeSavePath!);
                var saved = DesktopSinglePlayerSaveCodec.Decode(image); Require(saved.Resources.ReadWave(path)!.SequenceEqual(wave), "native save includes renamed sound bytes");
                File.Delete(Path.Combine(home, "SOUND", "NEW.WAV"));
                using var restored = DesktopSinglePlayerPersistence.Load(image, saves, new(), null, null, CancellationToken.None, null, null)!;
                Require(restored.UnitRuleEditor is not null && restored.Save() == CoreSaveStatus.Success, "restored owner reattaches unit editor and resaves without sound source");
                var resaved = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(restored.SavePath)); Require(resaved.Resources.ReadWave(path)!.SequenceEqual(wave), "cold resave retains media bytes");
                UnitRuleResult Apply(UnitRuleEditKind kind, string? name = null) { var view = port.Inspect()!; var result = port.Apply(new(kind, view.Revision, kind == UnitRuleEditKind.Begin ? 0 : view.Session, Name: name)); Require(result.Receipt.Accepted, "unit media accepted " + result.Receipt.Code); return result; }
            });
            checks.Add("unit-rule-renamed-media-cold-restore-" + fail);
        }
        static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }
    }
}
