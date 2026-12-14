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
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void AdvanceRuleEditing(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
        {
            string tag = native ? "scenario" : "ordinary";
            string home = Path.GetFullPath(Path.Combine(output, "rule-home-" + tag)); Directory.CreateDirectory(home);
            byte[] prior = "; keep header\r\n@CIVILIZE\r\nold rows\r\n\r\n@NEXT\r\nkeep tail\r\n"u8.ToArray();
            File.WriteAllBytes(Path.Combine(home, "RULES.TXT"), prior);
            void Run(SinglePlayerGame game, SessionRuntime runtime)
            {
                var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
                using var assetContent = new DesktopClassicGameplayContent(ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home));
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation) { RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, assetContent) };
                var port = DesktopAdvanceRuleEditor.Bind(game);
                var view = new SinglePlayerView(owner, presentation, painter, false,
                    eventEditor: native ? DesktopEventEditor.Bind(game) : null, ruleEditor: port)
                { Background = Brushes.White };
                var window = new Window { Width = 1050, Height = 950, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(presentation.Cursor);
                ClickControl((Button)editor.Controls["mode"]); ClickControl((Button)editor.Controls["confirm"]);
                var scope = (ComboBox)editor.Controls["scope"]; scope.SelectedIndex = scope.Items.Cast<string>().ToList().IndexOf("Technology rules");
                Dispatcher.UIThread.RunJobs();
                var panel = view.GetLogicalDescendants().OfType<AdvanceRuleEditorPanel>().Single();
                var rules = runtime.Process.Rules.Definitions;
                rules.Units[0] = rules.Units[0] with { Prerequisite = (AdvanceReference)0 };
                var before = rules.Snapshot(); var random = runtime.GameplayRandom.Capture(); var presentationRandom = runtime.PresentationRandom.Capture();
                Click("begin");
                Click("images"); Require(!panel.Controls["finish"].IsEnabled && panel.Controls["images.close"].IsEffectivelyVisible, "game view wires rule image import"); Click("images.close"); Require(!game.Editor.Status.Available && !scope.IsEnabled, "open rules hold other operations");
                Require(!DesktopMenuInput.Require(view, "single-player.save").IsEnabled, "save control disabled");
                Require(((ComboBox)panel.Controls["technology"]).ItemCount == 100, "all 100 technology rows offered");
                Require(Text("usage").Contains(before.Units[0].Identity.Name, StringComparison.Ordinal), "live unit dependency shown");
                Set("name", "Draft rename"); Set("ai", "bad"); Click("stage");
                Require(Text("feedback").Contains("whole", StringComparison.Ordinal) && rules.Snapshot() == before, "invalid fields leave rules unchanged");
                Set("ai", "999"); Set("civilized", "-999"); Select("first", 0); Select("second", 1); Select("epoch", 3); Select("category", 4);
                Click("rename"); Require(((TextBox)panel.Controls["ai"]).Text == "999", "staging name retains unsubmitted fields");
                Require(((ComboBox)panel.Controls["first"]).Items.Cast<string>().ElementAt(2).Contains("Draft rename", StringComparison.Ordinal), "name refreshes prerequisite choices");
                Click("stage"); Require(((TextBox)panel.Controls["ai"]).Text == "127" && ((TextBox)panel.Controls["civilized"]).Text == "-128", "numeric clamps shown in draft");
                Require(rules.Snapshot() == before && runtime.GameplayRandom.Capture() == random, "staging does not change live rules or RNG");
                Select("technology", 1); Set("name", "Discard me"); Select("technology", 0);
                Require(Text("feedback").Contains("discarded", StringComparison.Ordinal), "row navigation reports discarded unsubmitted input");
                Require(((TextBox)panel.Controls["name"]).Text == "Draft rename", "accepted row draft survives navigation");
                Capture("draft"); window.Width = 800; window.Height = 600; Dispatcher.UIThread.RunJobs();
                view.Measure(new(800, 600)); view.Arrange(new(0, 0, 800, 600)); Dispatcher.UIThread.RunJobs();
                editor.EditorScroll.ScrollToEnd(); Dispatcher.UIThread.RunJobs(); Capture("small", 800, 600);
                Require(panel.Controls["finish"].TranslatePoint(new(0, 0), view) is { Y: >= 0 and < 560 }, "small window scrolls to Apply all");
                window.Width = 1050; window.Height = 950; Dispatcher.UIThread.RunJobs();
                Click("cancel"); Require(rules.Snapshot() == before && File.ReadAllBytes(Path.Combine(home, "RULES.TXT")).AsSpan().SequenceEqual(prior), "cancel session retains rules and file");
                Click("begin"); Set("name", "Close draft"); Click("rename"); ClickControl((Button)editor.Controls["close"]);
                Require(rules.Snapshot() == before && game.Editor.Status.Available, "closing cancels staged rules and releases hold");
                editor.Open(presentation.Cursor); Click("begin");
                Set("ai", "17"); var current = port.Inspect()!;
                port.Apply(new(AdvanceRuleEditKind.Fields, current.Revision, current.Session, 0, current.Rows[0].Fields with { AiValue = 23 }));
                Click("stage"); Require(Text("feedback").Contains("changed", StringComparison.Ordinal), "stale row cannot overwrite newer draft");
                Click("reload"); Require(((TextBox)panel.Controls["ai"]).Text == "23", "reload observes newer draft");
                Set("name", "Applied rule"); Click("rename"); Set("ai", "999"); Select("first", 0); Click("stage");
                Click("finish"); Require(port.Inspect()!.Open && Text("feedback").Contains("limited", StringComparison.Ordinal), "correction requires acknowledgement");
                Capture("correction"); Click("finish");
                Require(!port.Inspect()!.Open && rules.Advances[0].Identity.Name == "Applied rule" && rules.Advances[0].AiValue == 127, "Apply publishes real table");
                Require(rules.Advances[0].Enabled == before.Advances[0].Enabled && rules.Advances[0].Prerequisites[0] == AdvanceReference.Never, "Apply preserves Enabled");
                Require(File.ReadAllBytes(Path.Combine(home, "RULES.TXT")).AsSpan().SequenceEqual(prior), "home original retained");
                string backup = File.ReadAllText(Path.Combine(home, "RULES.BAK"));
                Require(backup.Contains("Applied rule", StringComparison.Ordinal) && backup.Contains("keep tail", StringComparison.Ordinal), "home backup contains edited section and old tail");
                Require(Text("feedback").Contains("RULES.BAK", StringComparison.Ordinal), "home backup notice shown"); Capture("applied");
                Click("begin");
                var help = (Expander)panel.Controls["help"];
                help.IsExpanded = true;
                Dispatcher.UIThread.RunJobs();
                Require(panel.Controls["usage"].IsEffectivelyVisible && Text("usage").Contains(before.Units[0].Identity.Name, StringComparison.Ordinal)
                    && ((ComboBox)panel.Controls["first"]).SelectedIndex == 0, "reopened technology shows dependencies and applied prerequisite");
                help.IsExpanded = false;
                Set("name", "世界"); Click("rename"); Click("finish");
                Require(!port.Inspect()!.Open && rules.Advances[0].Identity.Name == "世界", "encoding failure retains applied native name");
                Require(Text("feedback").Contains("could not", StringComparison.Ordinal) && Text("feedback").Contains("RULES.BAK", StringComparison.Ordinal), "failure and home warning both visible"); Capture("failure");
                rules.Advances[0] = rules.Advances[0] with { Enabled = true };
                rules.Advances[1] = rules.Advances[1] with { Enabled = false };
                rules.Advances[2] = rules.Advances[2] with { Enabled = false };
                Click("begin"); Select("technology", 0); Select("first", 3); Click("stage");
                Select("technology", 1); Select("first", 4); Click("stage");
                Select("technology", 2); Select("first", 3); Click("stage");
                var cycleBefore = rules.Snapshot(); Click("finish");
                Require(port.Inspect()!.Open && rules.Snapshot() == cycleBefore && Text("feedback").Contains("cycles", StringComparison.Ordinal), "disabled-cycle rejection leaves repairable draft and unchanged rules");
                Capture("cycle"); Select("first", 1); Click("stage"); Click("finish");
                Require(!port.Inspect()!.Open && rules.Advances[0].Prerequisites[0] == AdvanceReference.None, "repaired draft applies disabled-chain relinking");
                Require(runtime.GameplayRandom.Capture() == random && runtime.PresentationRandom.Capture() == presentationRandom, "editor flow does not draw randomness");
                window.Close(); checks.Add("advance-rules-desktop-" + tag);
                void Click(string id) => ClickControl((Button)panel.Controls[id]);
                void Set(string id, string text) { ((TextBox)panel.Controls[id]).Text = text; Dispatcher.UIThread.RunJobs(); }
                void Select(string id, int index) { ((ComboBox)panel.Controls[id]).SelectedIndex = index; Dispatcher.UIThread.RunJobs(); }
                string Text(string id) => ((TextBlock)panel.Controls[id]).Text ?? "";
                void Capture(string suffix, int width = 1050, int height = 950)
                {
                    view.Measure(new(width, height)); view.Arrange(new(0, 0, width, height)); Dispatcher.UIThread.RunJobs();
                    using var bitmap = new RenderTargetBitmap(new(width, height), new(96, 96)); bitmap.Render(view);
                    bitmap.Save(Path.Combine(output, "rule-" + tag + "-" + suffix + ".png"), PngBitmapEncoderOptions.Default);
                }
            }
            if (native) { FoundationSuite.WithScenarioCreationOwner((game, runtime, _) => Run(game, runtime), home: home); }
            else { FoundationSuite.WithScenarioModeOwner(home, Run); }
        }
        static void Require(bool condition, string message) { if (!condition) { throw new InvalidOperationException(message); } }
        static void ClickControl(Button button)
        {
            Require(button.IsEffectivelyEnabled, "enabled control: " + button.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        }
    }
}
