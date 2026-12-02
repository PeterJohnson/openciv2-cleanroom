using System.Globalization;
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
    // S04 §6: actual desktop inputs, omitted rows, hidden controls and native RULES output.
    private static void TerrainRuleEditing(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
        {
            string tag = native ? "scenario" : "ordinary";
            string home = Path.GetFullPath(Path.Combine(output, "terrain-rule-home-" + tag)); Directory.CreateDirectory(home);
            byte[] prior = "; keep header\r\n@TERRAIN\r\nold rows\r\n\r\n@NEXT\r\nkeep tail\r\n"u8.ToArray();
            File.WriteAllBytes(Path.Combine(home, "RULES.TXT"), prior);
            File.Delete(Path.Combine(home, "RULES.BAK"));
            void Run(SinglePlayerGame game, SessionRuntime runtime)
            {
                var rules = runtime.Process.Rules.Definitions;
                // The general generated fixture has blank names. Author exportable names for all stored rows.
                for (int i = 0; i < RuleLimits.Terrains; ++i)
                { rules.Terrain[i] = rules.Terrain[i] with { Identity = new("terrain." + i, "Terrain " + i) }; }
                rules.Terrain[10] = rules.Terrain[10] with
                {
                    MovementCost = 128,
                    Work = new(new(TerrainResult.ImproveInPlace, 254, 255, 255), new(), TerrainResult.ImproveInPlace)
                };
                var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
                var port = DesktopTerrainRuleEditor.Bind(game);
                using var assetContent = new DesktopClassicGameplayContent(ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home));
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation)
                { TerrainRuleEditor = port, RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, assetContent) };
                var view = new SinglePlayerView(owner, presentation, painter, false,
                    unitRuleEditor: native ? DesktopUnitRuleEditor.Bind(game) : null, terrainRuleEditor: port)
                { Background = Brushes.White };
                var window = new Window { Width = 1050, Height = 950, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(presentation.Cursor);
                ClickControl((Button)editor.Controls["mode"]); ClickControl((Button)editor.Controls["confirm"]);
                var scope = (ComboBox)editor.Controls["scope"]; Scope("Terrain rules");
                var panel = view.GetLogicalDescendants().OfType<TerrainRuleEditorPanel>().Single();
                var before = rules.Snapshot(); var random = runtime.GameplayRandom.Capture(); var presentationRandom = runtime.PresentationRandom.Capture();
                Click("begin");
                Click("images"); Require(!panel.Controls["finish"].IsEnabled && panel.Controls["images.close"].IsEffectivelyVisible, "game view wires rule image import"); Click("images.close");
                Require(!game.Editor.Status.Available && !scope.IsEnabled && editor.ContentSessionOpen, "terrain session holds other operations");
                Require(!view.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "Save game")).IsEnabled, "terrain session disables saving");
                Require(Combo("terrain").ItemCount == 31 && Combo("terrain").SelectedIndex == 0, "terrain picker offers 31 rows from row0");
                Require(Combo("terrain").Items.Cast<string>().SequenceEqual(Enumerable.Range(0, 33).Where(i => i is not (13 or 24))
                    .Select(i => $"{i + 1}. Terrain {i}" + (i < 11 ? "" : " (resource)"))), "picker omits exactly rows13 and24");
                Require(Combo("irrigation").ItemCount == 13 && Combo("mining").ItemCount == 13 && Combo("transformation").ItemCount == 12
                    && Combo("irrigation-government").ItemCount == 7, "terrain references expose all nominal choices");
                Require(!Visible("irrigation-bonus") && !Visible("irrigation-time") && !Visible("irrigation-government"), "NoResult hides all irrigation details");
                Select("irrigation", 0); Set("irrigation-bonus", "21"); Set("irrigation-time", "22"); Select("irrigation-government", 6);
                Require(Visible("irrigation-bonus") && Visible("irrigation-time") && Visible("irrigation-government"), "ImproveInPlace shows irrigation details");
                Select("irrigation", 1);
                Require(!Visible("irrigation-bonus") && Value("irrigation-bonus") == "21" && Value("irrigation-time") == "22", "hiding irrigation controls retains values");
                Select("mining", 0); Set("mining-bonus", "31"); Set("mining-time", "32"); Select("mining-government", 5); Select("mining", 6);
                Require(!Visible("mining-bonus") && Visible("mining-time") && Visible("mining-government") && Value("mining-bonus") == "31", "terrain result hides only the bonus");
                Select("transformation", 11); Set("name", "Staged dune"); Set("movement", "bad"); Click("stage");
                Require(Text("feedback").Contains("whole", StringComparison.Ordinal) && rules.Snapshot() == before, "invalid numeric terrain input changes no rules");
                Set("movement", "999"); Set("defense", "-999"); Set("food", "4"); Set("shields", "5"); Set("trade", "6"); Click("rename");
                Require(Value("movement") == "999" && Combo("mining").SelectedIndex == 6 && Combo("transformation").SelectedIndex == 11,
                    "terrain rename retains unsubmitted fields and selections");
                Require(new[] { "irrigation", "mining", "transformation" }.All(id => Combo(id).Items.Cast<object>().Any(x => x.ToString()!.Contains("Staged dune", StringComparison.Ordinal))), "rename rebuilds all three result selectors");
                Set("name", "Pending dune"); Click("stage");
                Require(Value("name") == "Pending dune" && Value("movement") == "127" && Value("defense") == "0", "numeric correction preserves pending name");
                var staged = port.Inspect()!.Rows[0].Fields;
                Require(staged.IrrigationResult == -1 && staged.IrrigationBonus == 21 && staged.IrrigationTime == 22 && staged.IrrigationGovernment == 6
                    && staged.MiningResult == 4 && staged.MiningBonus == 31 && staged.MiningTime == 32 && staged.MiningGovernment == 5 && staged.Transformation == 10,
                    "staging captures hidden and visible auxiliary fields");
                Click("rename"); Select("terrain", 1); Set("name", "Discard me"); Select("terrain", 0);
                Require(Text("feedback").Contains("discarded", StringComparison.Ordinal) && Value("name") == "Pending dune", "row navigation discards only unstaged input");
                Select("terrain", 13); Require(Value("name") == "Terrain 14", "selection13 maps past first omitted resource");
                Require(new[] { "irrigation", "irrigation-government", "mining", "mining-government", "transformation", "irrigation-bonus", "irrigation-time", "mining-bonus", "mining-time" }.All(id => !Visible(id)), "resource rows hide all auxiliary controls");
                Set("food", "42"); Click("stage"); Select("terrain", 23); Require(Value("name") == "Terrain 25", "selection23 maps past second omitted resource");
                Select("terrain", 30); Set("name", "Last resource"); Click("rename"); Set("trade", "43"); Click("stage");
                Select("terrain", 10);
                Require(Value("movement") == "-128" && Value("irrigation-bonus") == "-2" && Value("irrigation-time") == "-1", "imported signed bytes are displayed exactly");
                Require(Combo("transformation").SelectedItem!.ToString()!.Contains("retained", StringComparison.Ordinal)
                    && Combo("irrigation-government").SelectedItem!.ToString()!.Contains("-1", StringComparison.Ordinal) && panel.Controls["finish"].IsEnabled,
                    "imported choices are visible and do not create spurious dirty fields");
                Set("food", "18"); Click("stage"); Require(Text("feedback").Contains("retained values", StringComparison.Ordinal), "staging imported choices requests explicit valid replacements");
                Click("discard"); Set("name", "Retained coast"); Click("rename"); Require(panel.Controls["finish"].IsEnabled, "name-only edit preserves imported choices");
                Require(rules.Snapshot() == before, "all staged terrain edits leave live rules unchanged");
                window.Width = 800; window.Height = 600; Dispatcher.UIThread.RunJobs(); Layout(800, 600);
                panel.Controls["finish"].BringIntoView(); Dispatcher.UIThread.RunJobs(); Capture("small", 800, 600);
                Require(panel.Controls["finish"].TranslatePoint(new(0, 0), view) is { Y: >= 0 and < 560 }, "small window reaches terrain Apply all");
                window.Width = 1050; window.Height = 950; Dispatcher.UIThread.RunJobs();
                Click("cancel"); Require(rules.Snapshot() == before && !File.Exists(Path.Combine(home, "RULES.BAK")), "cancel preserves terrain rules without file output");
                Click("begin"); Select("terrain", 0); Set("name", "Close draft"); Click("rename"); ClickControl((Button)editor.Controls["close"]);
                Require(rules.Snapshot() == before && game.Editor.Status.Available, "closing cancels terrain drafts and releases the hold"); editor.Open(presentation.Cursor);
                if (native)
                {
                    Scope("Unit rules"); var units = view.GetLogicalDescendants().OfType<UnitRuleEditorPanel>().Single();
                    ClickControl((Button)units.Controls["begin"]); Set("food", "19");
                    Require(!panel.Controls["begin"].IsEnabled, "late terrain notifications respect another rule editor hold");
                    ClickControl((Button)units.Controls["cancel"]); Scope("Terrain rules");
                }
                Click("begin"); Select("terrain", 0); Set("food", "17"); var current = port.Inspect()!;
                port.Apply(new(TerrainRuleEditKind.Fields, current.Revision, current.Session, 0, current.Rows[0].Fields with { Food = 23 }));
                Click("stage"); Require(Text("feedback").Contains("changed", StringComparison.Ordinal), "stale terrain draft cannot overwrite newer changes");
                Click("reload"); Require(Value("food") == "23", "reload reads accepted terrain draft");
                Select("irrigation", 0); Set("irrigation-bonus", "21"); Set("irrigation-time", "22"); Select("irrigation-government", 6); Select("irrigation", 1);
                Select("mining", 0); Set("mining-bonus", "31"); Set("mining-time", "32"); Select("mining-government", 5); Select("mining", 6);
                Select("transformation", 11); Set("movement", "999"); Set("defense", "-999"); Set("shields", "5"); Set("trade", "6"); Click("stage");
                Set("name", "Applied dune"); Click("rename"); Select("terrain", 13); Set("food", "42"); Click("stage");
                Select("terrain", 30); Set("trade", "43"); Set("name", "Last resource"); Click("rename"); Click("stage");
                Click("finish"); Require(port.Inspect()!.Open && Text("feedback").Contains("limited", StringComparison.Ordinal) && rules.Snapshot() == before, "numeric notice precedes all terrain publication");
                Capture("correction"); Click("finish");
                Require(!port.Inspect()!.Open && rules.Terrain[0].Identity.Name == "Applied dune" && rules.Terrain[0].MovementCost == 127 && rules.Terrain[0].DefenseFactor == 0
                    && rules.Terrain[0].Food == 23 && rules.Terrain[0].Shields == 5 && rules.Terrain[0].Trade == 6, "Apply publishes basic terrain values");
                Require(rules.Terrain[0].Work == new BaseTerrainWork(new(TerrainResult.NoResult, 21, 22, 6), new((TerrainResult)4, 31, 32, 5), (TerrainResult)10), "Apply publishes hidden and visible base work");
                Require(rules.Terrain[14].Food == 42 && rules.Terrain[32].Trade == 43 && rules.Terrain[32].Identity.Name == "Last resource"
                    && rules.Terrain[14].Work == before.Terrain[14].Work && rules.Terrain[13] == before.Terrain[13] && rules.Terrain[24] == before.Terrain[24], "resource mapping and omitted rows survive Apply");
                Require(rules.Terrain[10] == before.Terrain[10], "untouched imported terrain survives whole-session Apply");
                byte[] backup = File.ReadAllBytes(Path.Combine(home, "RULES.BAK")); string text = ClassicText.DecodeWindows1252(backup);
                Require(text.Contains("Applied dune", StringComparison.Ordinal) && text.Contains("Last resource", StringComparison.Ordinal) && text.Contains("keep tail", StringComparison.Ordinal), "native backup contains terrain rows and preserved outer bytes");
                Require(File.ReadAllBytes(Path.Combine(home, "RULES.TXT")).AsSpan().SequenceEqual(prior) && Text("feedback").Contains("RULES.BAK", StringComparison.Ordinal), "home original survives and backup notice is shown"); Capture("applied");
                Click("begin"); Select("terrain", 0); Set("name", "世界"); Click("rename"); Click("finish");
                Require(!port.Inspect()!.Open && rules.Terrain[0].Identity.Name == "世界" && Text("feedback").Contains("could not", StringComparison.Ordinal)
                    && Text("feedback").Contains("RULES.BAK", StringComparison.Ordinal), "encoding failure retains accepted terrain and reports output failure");
                Require(File.ReadAllBytes(Path.Combine(home, "RULES.BAK")).AsSpan().SequenceEqual(backup), "failed terrain encoding preserves previous backup"); Capture("failure");
                Require(runtime.GameplayRandom.Capture() == random && runtime.PresentationRandom.Capture() == presentationRandom, "terrain controls consume no RNG");
                window.Close(); checks.Add("terrain-rules-desktop-" + tag);
                void Scope(string label) { scope.SelectedIndex = scope.Items.Cast<string>().ToList().IndexOf(label); Dispatcher.UIThread.RunJobs(); }
                void Click(string id) => ClickControl((Button)panel.Controls[id]);
                void Set(string id, string value) { ((TextBox)panel.Controls[id]).Text = value; Dispatcher.UIThread.RunJobs(); }
                void Select(string id, int index) { Combo(id).SelectedIndex = index; Dispatcher.UIThread.RunJobs(); }
                ComboBox Combo(string id) => (ComboBox)panel.Controls[id];
                bool Visible(string id) => panel.Controls[id + "-field"].IsVisible;
                string Value(string id) => ((TextBox)panel.Controls[id]).Text ?? "";
                string Text(string id) => ((TextBlock)panel.Controls[id]).Text ?? "";
                void Layout(int width, int height) { view.Measure(new(width, height)); view.Arrange(new(0, 0, width, height)); Dispatcher.UIThread.RunJobs(); }
                void Capture(string suffix, int width = 1050, int height = 950)
                {
                    Layout(width, height); using var bitmap = new RenderTargetBitmap(new(width, height), new(96, 96)); bitmap.Render(view);
                    bitmap.Save(Path.Combine(output, "terrain-rule-" + tag + "-" + suffix + ".png"), PngBitmapEncoderOptions.Default);
                }
            }
            if (native) { FoundationSuite.WithScenarioCreationOwner((game, runtime, _) => Run(game, runtime), home: home); }
            else { FoundationSuite.WithScenarioModeOwner(home, Run); }
        }
        static void Require(bool condition, string message) { if (!condition) { throw new InvalidOperationException(message); } }
        static void ClickControl(Button button)
        {
            Require(button.IsEffectivelyEnabled, "enabled terrain control: " + button.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        }
    }
}
