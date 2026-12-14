using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // S04 §7: real resource defaults, native output and controls on both desktop owner kinds.
    private static void CosmicRuleEditing(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
        {
            string tag = native ? "scenario" : "ordinary";
            string home = Path.GetFullPath(Path.Combine(output, "cosmic-rule-home-" + tag)); Directory.CreateDirectory(home);
            int[] defaults = [3, 50, 2, 7, 10, 1, 2, 4, 10, 8, 12, 10, 20, 3, 3, 10, 10, 50, 50, 10, 100, 5];
            byte[] prior = ClassicText.EncodeWindows1252("keep header\r\n@COSMIC\r\n" + string.Concat(defaults.Select((v, i) => $"{v}; retained {i}\r\n")) + "\r\n@NEXT\r\nkeep tail\r\n");
            string rules = Path.Combine(home, "RULES.TXT"), debug = Path.Combine(home, "DEBUG.TXT"), backup = Path.Combine(home, "RULES.BAK");
            File.WriteAllBytes(rules, prior); File.Delete(debug); File.Delete(backup);
            void Descriptions(int count) => File.WriteAllBytes(debug, ClassicText.EncodeWindows1252("@EDITCOSMIC\r\n" + string.Concat(Enumerable.Range(0, count).Select(i => $"Description {i}: authored parameter help\r\n")) + "\r\n"));
            void Run(SinglePlayerGame game, SessionRuntime runtime)
            {
                runtime.Process.Rules.Definitions.Cosmic = runtime.Process.Rules.Definitions.Cosmic with { RoadMovementMultiplier = 255, FoodBoxRows = 11 };
                var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
                var port = DesktopCosmicRuleEditor.Bind(game);
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation) { CosmicRuleEditor = port };
                var view = new SinglePlayerView(owner, presentation, painter, false, terrainRuleEditor: DesktopTerrainRuleEditor.Bind(game), cosmicRuleEditor: port) { Background = Brushes.White };
                var window = new Window { Width = 1050, Height = 950, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(presentation.Cursor);
                ClickControl((Button)editor.Controls["mode"]); ClickControl((Button)editor.Controls["confirm"]);
                var scope = (ComboBox)editor.Controls["scope"]; Scope("Cosmic rules");
                var panel = view.GetLogicalDescendants().OfType<CosmicRuleEditorPanel>().Single();
                byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture(); var presentationRandom = runtime.PresentationRandom.Capture();
                Click("begin"); Require(!port.Inspect()!.Open && game.Editor.Status.Available && Text("feedback").Contains("DEBUG/EDITCOSMIC", StringComparison.Ordinal), "missing descriptions release hold and allow retry");
                Descriptions(22); Click("begin");
                Require(!game.Editor.Status.Available && !scope.IsEnabled && editor.ContentSessionOpen, "cosmic session holds operations");
                Require(!DesktopMenuInput.Require(view, "single-player.save").IsEnabled, "cosmic session disables saving");
                Require(port.Inspect()!.Files!.Home == home && port.Inspect()!.Files!.Scenario == home, "selected content home retained independently of save directory");
                var selector = (ComboBox)panel.Controls["parameter"]; Require(selector.ItemCount == 22, "all descriptions offered");
                for (int i = 0; i < 22; ++i)
                {
                    Select(i); var row = port.Inspect()!.Rows[i];
                    Require(Text("details").Contains($"{row.Minimum}–{row.Maximum}", StringComparison.Ordinal) && Text("details").Contains($"Description {i}:", StringComparison.Ordinal), "full description and named bounds");
                }
                Select(0); Require(Value() == "3" && Text("details").Contains("Current game: 255", StringComparison.Ordinal), "defaults distinct from live imports");
                Set("1.5"); Click("stage"); Require(Text("feedback").Contains("whole decimal", StringComparison.Ordinal) && !panel.Controls["finish"].IsEnabled, "invalid input stays pending");
                var help = (Expander)panel.Controls["help"];
                help.IsExpanded = true;
                Dispatcher.UIThread.RunJobs();
                help.IsExpanded = false;
                Require(selector.SelectedIndex == 0 && Value() == "1.5" && !panel.Controls["finish"].IsEnabled, "help preserves selected effect and invalid pending value");
                Set("2147483648"); Click("stage"); Require(!panel.Controls["finish"].IsEnabled, "overflow stays pending");
                Set("2147483647"); Click("stage"); Require(Value() == "10" && Text("feedback").Contains("limited", StringComparison.Ordinal) && panel.Controls["finish"].IsEnabled, "clamped edit needs no extra acknowledgement");
                Select(3); Require(Value() == "8" && Text("details").Contains("Current game: 11", StringComparison.Ordinal), "F03 normalizes loaded odd food rows only");
                Set("7"); Click("stage"); Set("8"); Select(0); Require(Text("feedback").Contains("discarded", StringComparison.Ordinal) && Value() == "10", "navigation discards unstaged input and retains other edits");
                Select(3); Require(Value() == "7", "staged odd food value retained"); Capture("draft");
                window.Width = 800; window.Height = 600; Dispatcher.UIThread.RunJobs(); Layout(800, 600);
                panel.Controls["finish"].BringIntoView(); Dispatcher.UIThread.RunJobs(); Capture("small", 800, 600);
                Require(panel.Controls["finish"].TranslatePoint(new(0, 0), view) is { Y: >= 0 and < 560 }, "small window reaches cosmic export");
                window.Width = 1050; window.Height = 950; Dispatcher.UIThread.RunJobs();
                Click("cancel"); Unchanged(); Require(!File.Exists(backup), "cancel emits no file");
                Click("begin"); Set("9"); Click("stage"); ClickControl((Button)editor.Controls["close"]);
                Unchanged(); Require(game.Editor.Status.Available && !port.Inspect()!.Open, "closing cancels draft"); editor.Open(presentation.Cursor);
                Scope("Terrain rules"); var terrain = view.GetLogicalDescendants().OfType<TerrainRuleEditorPanel>().Single(); ClickControl((Button)terrain.Controls["begin"]);
                Set("5"); Require(!panel.Controls["begin"].IsEnabled, "late input respects another editor hold"); ClickControl((Button)terrain.Controls["cancel"]);
                Scope("Cosmic rules"); Click("begin"); Select(0); Set("5");
                var current = port.Inspect()!; port.Apply(new(CosmicRuleEditKind.Value, current.Revision, current.Session, CosmicRuleParameter.RoadMovementMultiplier, 6));
                Click("stage"); Require(Text("feedback").Contains("changed", StringComparison.Ordinal), "stale edit rejected"); Click("reload"); Require(Value() == "6", "reload reads accepted draft");
                Select(3); Set("7"); Click("stage"); Click("finish");
                Require(!port.Inspect()!.Open && game.Editor.Status.Available && Text("feedback").Contains("exported", StringComparison.Ordinal) && Text("feedback").Contains("RULES.BAK", StringComparison.Ordinal), "successful home export and notice");
                Unchanged(); Require(File.ReadAllBytes(rules).AsSpan().SequenceEqual(prior), "home rules unchanged");
                string exported = ClassicText.DecodeWindows1252(File.ReadAllBytes(backup));
                Require(exported.Contains("6       ; retained 0", StringComparison.Ordinal) && exported.Contains("7       ; retained 3", StringComparison.Ordinal) && exported.EndsWith("keep tail\r\n", StringComparison.Ordinal), "native output retains staged values comments and tail"); Capture("export");
                File.Delete(backup); Directory.CreateDirectory(backup); Click("begin"); Click("finish");
                Require(!port.Inspect()!.Open && game.Editor.Status.Available && Text("feedback").Contains("could not be exported", StringComparison.Ordinal) && Text("feedback").Contains("RULES.BAK", StringComparison.Ordinal), "failed native output closes and retains backup notice"); Unchanged(); Capture("failure"); Directory.Delete(backup);
                Descriptions(2); Click("begin"); Require(selector.ItemCount == 2 && port.Inspect()!.Rows.Count == 22, "short resource offers only described rows"); Click("cancel");
                Descriptions(0); Click("begin"); Require(selector.ItemCount == 0 && !panel.Controls["fields"].IsVisible && panel.Controls["finish"].IsEnabled && Text("state").Contains("no editable rows", StringComparison.Ordinal), "empty descriptions retain default export"); Click("finish"); Unchanged();
                Require(runtime.GameplayRandom.Capture() == random && runtime.PresentationRandom.Capture() == presentationRandom, "cosmic controls consume no RNG");
                window.Close(); checks.Add("cosmic-rules-desktop-" + tag);
                void Unchanged() => Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "cosmic edit leaves live world and rules unchanged");
                void Scope(string label) { scope.SelectedIndex = scope.Items.Cast<string>().ToList().IndexOf(label); Dispatcher.UIThread.RunJobs(); }
                void Click(string id) => ClickControl((Button)panel.Controls[id]);
                void Set(string text) { ((TextBox)panel.Controls["value"]).Text = text; Dispatcher.UIThread.RunJobs(); }
                string Value() => ((TextBox)panel.Controls["value"]).Text ?? "";
                string Text(string id) => ((TextBlock)panel.Controls[id]).Text ?? "";
                void Select(int index) { selector.SelectedIndex = index; Dispatcher.UIThread.RunJobs(); }
                void Layout(int width, int height) { view.Measure(new Size(width, height)); view.Arrange(new Rect(0, 0, width, height)); Dispatcher.UIThread.RunJobs(); }
                void Capture(string name, int width = 1050, int height = 950)
                { Layout(width, height); using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96)); bitmap.Render(view); bitmap.Save(Path.Combine(output, "cosmic-rules-" + tag + "-" + name + ".png"), PngBitmapEncoderOptions.Default); }
            }
            if (native) { FoundationSuite.WithScenarioCreationOwner((game, runtime, _) => Run(game, runtime), home: home); }
            else { FoundationSuite.WithScenarioModeOwner(home, Run, saveDirectory: Path.Combine(home, "separate-saves")); }
        }
        static void Require(bool condition, string message) { if (!condition) { throw new InvalidOperationException(message); } }
        static void ClickControl(Button button)
        { Require(button.IsEffectivelyEnabled, "enabled cosmic control: " + button.Content); button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
    }
}
