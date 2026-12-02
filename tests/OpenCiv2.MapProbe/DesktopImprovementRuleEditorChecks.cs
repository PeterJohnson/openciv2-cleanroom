using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // S04 §4: actual desktop inputs, native output and exclusive owner sessions.
    private static void ImprovementRuleEditing(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
        {
            string tag = native ? "scenario" : "ordinary";
            string home = Path.GetFullPath(Path.Combine(output, "improvement-home-" + tag)); Directory.CreateDirectory(home);
            byte[] prior = "; keep header\r\n@IMPROVE\r\nold rows\r\n\r\n; keep between\r\n@ENDWONDER\r\nold expiry\r\n\r\n@NEXT\r\nkeep tail\r\n"u8.ToArray();
            File.WriteAllBytes(Path.Combine(home, "RULES.TXT"), prior);
            void Run(SinglePlayerGame game, SessionRuntime runtime)
            {
                var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
                using var assetContent = new DesktopClassicGameplayContent(ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home));
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation) { RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, assetContent) };
                var port = DesktopImprovementRuleEditor.Bind(game);
                var view = new SinglePlayerView(owner, presentation, painter, false,
                    eventEditor: native ? DesktopEventEditor.Bind(game) : null,
                    ruleEditor: native ? DesktopAdvanceRuleEditor.Bind(game) : null, improvementEditor: port)
                { Background = Brushes.White };
                var window = new Window { Width = 1050, Height = 950, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(presentation.Cursor);
                ClickControl((Button)editor.Controls["mode"]); ClickControl((Button)editor.Controls["confirm"]);
                var scope = (ComboBox)editor.Controls["scope"]; Scope("Improvement and wonder rules");
                var panel = view.GetLogicalDescendants().OfType<ImprovementRuleEditorPanel>().Single();
                var rules = runtime.Process.Rules.Definitions;
                var before = rules.Snapshot(); var random = runtime.GameplayRandom.Capture(); var presentationRandom = runtime.PresentationRandom.Capture();
                Click("begin");
                Click("images"); Require(!panel.Controls["finish"].IsEnabled && panel.Controls["images.close"].IsEffectivelyVisible, "game view wires rule image import"); Click("images.close");
                Require(!game.Editor.Status.Available && !scope.IsEnabled, "improvement session holds other operations");
                Require(!view.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "Save game")).IsEnabled, "improvement session disables saving");
                Require(Combo("improvement").ItemCount == 67 && Combo("improvement").SelectedIndex == 1, "all rows offered with row1 initially selected");
                Require(Combo("prerequisite").ItemCount == 102 && Combo("expiry").ItemCount == 102, "all technology references offered");
                Require(!panel.Controls["expiry-field"].IsVisible, "ordinary improvement hides expiry");
                Set("name", "Draft improvement"); Set("cost", "bad"); Click("stage");
                Require(Text("feedback").Contains("whole", StringComparison.Ordinal) && rules.Snapshot() == before, "invalid cost leaves rules untouched");
                Set("cost", "999"); Set("upkeep", "-999"); Select("prerequisite", 0); Click("rename");
                Require(Value("cost") == "999", "name staging preserves unsubmitted numeric input");
                Set("name", "Pending name"); Click("stage");
                Require(Value("name") == "Pending name" && Value("cost") == "255" && Value("upkeep") == "0", "field correction preserves unsubmitted name");
                Click("rename"); Require(Combo("improvement").Items.Cast<string>().ElementAt(1).Contains("Pending name", StringComparison.Ordinal), "row selector uses staged names");
                Select("improvement", 0); Set("name", "Discard me"); Select("improvement", 1);
                Require(Text("feedback").Contains("discarded", StringComparison.Ordinal) && Value("name") == "Pending name", "navigation discards only unstaged edits");
                Select("improvement", 39);
                Require(panel.Controls["expiry-field"].IsVisible && !Combo("expiry").IsEnabled && panel.Controls["expiry-note"].IsVisible,
                    "first wonder explains its read-only expiry");
                Require(Combo("expiry").SelectedIndex == (int)before.WonderObsolescence[0] + 2, "first wonder displays actual expiry");
                Set("cost", ((before.Improvements[39].CostRows + 1) % 256).ToString(System.Globalization.CultureInfo.InvariantCulture)); Click("stage"); Capture("first-wonder");
                Select("improvement", 40); Require(Combo("expiry").IsEnabled && !panel.Controls["expiry-note"].IsVisible, "later wonder permits expiry editing");
                Set("name", "Draft wonder"); Click("rename"); Set("cost", "255"); Set("upkeep", "128"); Select("expiry", 101); Click("stage");
                Select("improvement", 66); Set("cost", "37"); Select("prerequisite", 25); Select("expiry", 1); Click("stage");
                Require(rules.Snapshot() == before, "staged improvement and wonder fields leave all live rules unchanged");
                window.Width = 800; window.Height = 600; Dispatcher.UIThread.RunJobs();
                view.Measure(new(800, 600)); view.Arrange(new(0, 0, 800, 600)); Dispatcher.UIThread.RunJobs();
                ((ScrollViewer)editor.Child!).ScrollToEnd(); Dispatcher.UIThread.RunJobs(); Capture("small", 800, 600);
                Require(panel.Controls["finish"].TranslatePoint(new(0, 0), view) is { Y: >= 0 and < 560 }, "small window reaches improvement Apply all");
                window.Width = 1050; window.Height = 950; Dispatcher.UIThread.RunJobs();
                Click("cancel"); Require(rules.Snapshot() == before && File.ReadAllBytes(Path.Combine(home, "RULES.TXT")).AsSpan().SequenceEqual(prior), "cancel preserves rules and original file");
                Click("begin"); Select("improvement", 1); Set("name", "Close draft"); Click("rename"); ClickControl((Button)editor.Controls["close"]);
                Require(rules.Snapshot() == before && game.Editor.Status.Available, "close cancels the entire improvement session"); editor.Open(presentation.Cursor);
                if (native)
                {
                    Scope("Technology rules"); var other = view.GetLogicalDescendants().OfType<AdvanceRuleEditorPanel>().Single();
                    ClickControl((Button)other.Controls["begin"]); Set("cost", "18");
                    Require(!panel.Controls["begin"].IsEnabled, "late field notifications cannot enable Begin during another editor session");
                    ClickControl((Button)other.Controls["cancel"]); Scope("Improvement and wonder rules");
                }
                Click("begin"); Select("improvement", 1); Set("cost", "17"); var current = port.Inspect()!;
                port.Apply(new(ImprovementRuleEditKind.Fields, current.Revision, current.Session, 1, current.Rows[1].Fields with { Cost = 23 }));
                Click("stage"); Require(Text("feedback").Contains("changed", StringComparison.Ordinal), "stale improvement draft cannot overwrite newer changes");
                Click("reload"); Require(Value("cost") == "23", "reload reads accepted improvement draft");
                Select("improvement", 39); int firstCost = (before.Improvements[39].CostRows + 1) % 256;
                Set("cost", firstCost.ToString(System.Globalization.CultureInfo.InvariantCulture)); Click("stage");
                Select("improvement", 40); Set("name", "Applied wonder"); Click("rename");
                Set("cost", "999"); Set("upkeep", "-999"); Select("prerequisite", 0); Select("expiry", 101); Click("stage");
                Click("finish"); Require(port.Inspect()!.Open && Text("feedback").Contains("limited", StringComparison.Ordinal) && rules.Snapshot() == before, "correction notice precedes all rule publication");
                Capture("correction"); Click("finish");
                Require(!port.Inspect()!.Open && rules.Improvements[40].Identity.Name == "Applied wonder" && rules.Improvements[40].CostRows == 255
                    && rules.Improvements[40].Upkeep == 0 && rules.Improvements[40].Prerequisite == AdvanceReference.Never, "Apply publishes all staged improvement fields");
                Require(rules.WonderObsolescence[1] == (AdvanceReference)99 && rules.WonderObsolescence[0] == before.WonderObsolescence[0]
                    && rules.Improvements[39].CostRows == firstCost, "Apply changes later expiry and first-wonder cost while preserving first expiry");
                byte[] backup = File.ReadAllBytes(Path.Combine(home, "RULES.BAK")); string text = ClassicText.DecodeWindows1252(backup);
                Require(text.Contains("Applied wonder", StringComparison.Ordinal) && text.Contains("@ENDWONDER", StringComparison.Ordinal)
                    && text.Contains("keep between", StringComparison.Ordinal) && text.Contains("keep tail", StringComparison.Ordinal), "backup has both sections and preserved surrounding bytes");
                Require(File.ReadAllBytes(Path.Combine(home, "RULES.TXT")).AsSpan().SequenceEqual(prior), "home original survives improvement export");
                Require(Text("feedback").Contains("RULES.BAK", StringComparison.Ordinal), "home backup notice shown"); Capture("applied");
                Click("begin"); Select("improvement", 40); Set("name", "世界"); Click("rename"); Click("finish");
                Require(!port.Inspect()!.Open && rules.Improvements[40].Identity.Name == "世界", "encoding failure retains accepted improvement name");
                Require(Text("feedback").Contains("could not", StringComparison.Ordinal) && Text("feedback").Contains("RULES.BAK", StringComparison.Ordinal), "failed improvement export reports retained changes and backup destination");
                Require(File.ReadAllBytes(Path.Combine(home, "RULES.BAK")).AsSpan().SequenceEqual(backup), "failed encoding preserves previous backup"); Capture("failure");
                Require(runtime.GameplayRandom.Capture() == random && runtime.PresentationRandom.Capture() == presentationRandom, "improvement controls consume no RNG");
                window.Close(); checks.Add("improvement-rules-desktop-" + tag);
                void Scope(string label) { scope.SelectedIndex = scope.Items.Cast<string>().ToList().IndexOf(label); Dispatcher.UIThread.RunJobs(); }
                void Click(string id) => ClickControl((Button)panel.Controls[id]);
                void Set(string id, string value) { ((TextBox)panel.Controls[id]).Text = value; Dispatcher.UIThread.RunJobs(); }
                void Select(string id, int index) { Combo(id).SelectedIndex = index; Dispatcher.UIThread.RunJobs(); }
                ComboBox Combo(string id) => (ComboBox)panel.Controls[id];
                string Value(string id) => ((TextBox)panel.Controls[id]).Text ?? "";
                string Text(string id) => ((TextBlock)panel.Controls[id]).Text ?? "";
                void Capture(string suffix, int width = 1050, int height = 950)
                {
                    view.Measure(new(width, height)); view.Arrange(new(0, 0, width, height)); Dispatcher.UIThread.RunJobs();
                    using var bitmap = new RenderTargetBitmap(new(width, height), new(96, 96)); bitmap.Render(view);
                    bitmap.Save(Path.Combine(output, "improvement-" + tag + "-" + suffix + ".png"), PngBitmapEncoderOptions.Default);
                }
            }
            if (native) { FoundationSuite.WithScenarioCreationOwner((game, runtime, _) => Run(game, runtime), home: home); }
            else { FoundationSuite.WithScenarioModeOwner(home, Run); }
        }
        static void Require(bool condition, string message) { if (!condition) { throw new InvalidOperationException(message); } }
        static void ClickControl(Button button)
        {
            Require(button.IsEffectivelyEnabled, "enabled improvement control: " + button.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        }
    }
}
