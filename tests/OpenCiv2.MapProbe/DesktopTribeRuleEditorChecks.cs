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
    // S04 §7: actual desktop controls, retained imports, staged tables and independent file results.
    private static void TribeRuleEditing(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
        {
            string tag = native ? "scenario" : "ordinary";
            string home = Path.GetFullPath(Path.Combine(output, "tribe-rule-home-" + tag)); Directory.CreateDirectory(home);
            string oldRows = string.Concat(Enumerable.Range(0, 21).Select(i => $"Old male,Old female,0,1,0,Plural{i},Adj{i},0,0,0, 2,King,Queen, ; retained {i}\r\n"));
            byte[] prior = ClassicText.EncodeWindows1252("keep header\r\n@GOVERNMENTS\r\nold\r\n\r\n@LEADERS\r\n" + oldRows + "\r\n@CARAVAN\r\nold\r\n\r\n@NEXT\r\nkeep tail\r\n");
            File.WriteAllBytes(Path.Combine(home, "RULES.TXT"), prior); File.Delete(Path.Combine(home, "RULES.BAK"));
            void Run(SinglePlayerGame game, SessionRuntime runtime)
            {
                var rules = runtime.Process.Rules; var definitions = rules.Definitions;
                for (int i = 0; i < 21; ++i)
                {
                    var leader = rules.Leaders[i]; leader.Names[0] = new("Male" + i); leader.Names[1] = new("Female" + i);
                    leader.Plural = new("Plural" + i); leader.Adjective = new("Adj" + i);
                    leader.CityStyle = (short)(i % 4); leader.Attack = -1; leader.Expand = 0; leader.Civilize = 1;
                }
                // Row20 is unmatched in this authored fixture and retains non-nominal values.
                for (int i = 1; i < 8; ++i)
                { if (runtime.World.Civilizations[i].Tribe == 20) { runtime.World.Civilizations[i].Tribe = 19; } }
                rules.Leaders[20].CityStyle = short.MinValue; rules.Leaders[20].Attack = sbyte.MinValue;
                for (int i = 0; i < 7; ++i)
                { definitions.Governments[i] = definitions.Governments[i] with { Identity = new("gov." + i, "Gov" + i), Titles = new("Male" + i, "Female" + i) }; }
                for (int i = 0; i < 16; ++i) { definitions.Commodities[i] = new("goods." + i, "Goods" + i); }
                var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
                var port = DesktopTribeRuleEditor.Bind(game);
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation) { TribeRuleEditor = port };
                var view = new SinglePlayerView(owner, presentation, painter, false, terrainRuleEditor: DesktopTerrainRuleEditor.Bind(game), tribeRuleEditor: port) { Background = Brushes.White };
                var window = new Window { Width = 1050, Height = 950, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(presentation.Cursor);
                ClickControl((Button)editor.Controls["mode"]); ClickControl((Button)editor.Controls["confirm"]);
                var scope = (ComboBox)editor.Controls["scope"]; Scope("Tribe rules");
                var panel = view.GetLogicalDescendants().OfType<TribeRuleEditorPanel>().Single();
                rules.Leaders[20].Plural = rules.Leaders[19].Plural;
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture(); var presentationRandom = runtime.PresentationRandom.Capture();
                Click("begin");
                Select("tribe", 20);
                Require(Text("leaders").Contains("Male20", StringComparison.Ordinal)
                    && Text("leaders").Contains("Female20", StringComparison.Ordinal)
                    && Text("leaders").Contains("20, 21", StringComparison.Ordinal), "duplicate plurals keep independent numbered leader rows");
                Select("tribe", 0);
                Require(!game.Editor.Status.Available && !scope.IsEnabled && editor.ContentSessionOpen, "tribe session holds other operations");
                Require(!DesktopMenuInput.Require(view, "single-player.save").IsEnabled, "tribe session disables saving");
                Require(Combo("tribe").ItemCount == 21 && Combo("government").ItemCount == 7 && Combo("commodity").ItemCount == 16, "tribe editor offers all rows");
                Require(Combo("city-style").ItemCount == 4 && Combo("attack").ItemCount == 3 && Combo("expansion").ItemCount == 3 && Combo("civilization").ItemCount == 3, "all nominal tribe values offered");
                Select("tribe", 0); Select("city-style", 3); Select("attack", 2); Select("expansion", 0); Select("civilization", 1);
                Select("section", 1); Set("government-name", "New government"); Set("male-title", "New male"); Set("female-title", "New female");
                Click("rename-government-name");
                Require(Value("male-title") == "New male" && Value("female-title") == "New female" && Combo("attack").SelectedIndex == 2, "rename preserves all other unstaged inputs");
                Require(Combo("government").SelectedItem!.ToString()!.Contains("New government", StringComparison.Ordinal), "government rename refreshes picker");
                Click("rename-male-title"); Click("rename-female-title");
                Select("government", 6); Set("female-title", new string('x', 15)); Click("rename-female-title");
                Require(Text("feedback").Contains("1–14", StringComparison.Ordinal) && !panel.Controls["finish"].IsEnabled, "too-long title rejects and remains pending");
                Set("female-title", "Last female"); Click("rename-female-title");
                Select("section", 2); Select("commodity", 15); Set("commodity-name", ""); Click("rename-commodity-name");
                Require(Text("feedback").Contains("1–9", StringComparison.Ordinal), "empty commodity rejected");
                Set("commodity-name", "1234567890"); Click("rename-commodity-name"); Require(!panel.Controls["finish"].IsEnabled, "long commodity remains unstaged");
                Set("commodity-name", "New goods"); Click("rename-commodity-name");
                Require(!panel.Controls["finish"].IsEnabled && Text("state").Contains("Tribes", StringComparison.Ordinal), "hidden pending tribe fields block Apply and name the group");
                Select("section", 0); Click("stage");
                Require(port.Inspect()!.Rows[0].Fields == new TribeRuleValues(3, 2, 0, 1), "tribe choices stage without live conversion");
                Select("attack", 0); Select("tribe", 1); Require(Text("feedback").Contains("discarded", StringComparison.Ordinal), "row change discards pending fields");
                Select("tribe", 0); Require(Combo("attack").SelectedIndex == 2, "row change retains staged fields");
                Select("tribe", 20);
                Require(Combo("city-style").SelectedItem!.ToString()!.Contains("-32768", StringComparison.Ordinal) && Combo("attack").SelectedItem!.ToString()!.Contains("-127", StringComparison.Ordinal), "signed imports display exactly");
                Require(panel.Controls["finish"].IsEnabled, "untouched imported selectors are not dirty");
                Select("expansion", 2); Click("stage"); Require(Text("feedback").Contains("retained values", StringComparison.Ordinal), "imported staging requests valid replacements");
                Click("discard-0"); Require(panel.Controls["finish"].IsEnabled, "discard restores retained selectors");
                Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "staged tribe edits preserve world and tables");
                Capture("imports");
                window.Width = 800; window.Height = 600; Dispatcher.UIThread.RunJobs(); Layout(800, 600);
                panel.Controls["finish"].BringIntoView(); Dispatcher.UIThread.RunJobs(); Capture("small", 800, 600);
                Require(panel.Controls["finish"].TranslatePoint(new(0, 0), view) is { Y: >= 0 and < 560 }, "small window reaches tribe Apply");
                window.Width = 1050; window.Height = 950; Dispatcher.UIThread.RunJobs();
                Click("cancel"); Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && !File.Exists(Path.Combine(home, "RULES.BAK")), "cancel has no world or file effects");
                Click("begin"); Select("section", 1); Set("government-name", "Close draft"); Click("rename-government-name"); ClickControl((Button)editor.Controls["close"]);
                Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && game.Editor.Status.Available, "closing cancels tribe session"); editor.Open(presentation.Cursor);
                Scope("Terrain rules"); var terrain = view.GetLogicalDescendants().OfType<TerrainRuleEditorPanel>().Single(); ClickControl((Button)terrain.Controls["begin"]);
                Set("government-name", "Late input"); Require(!panel.Controls["begin"].IsEnabled, "late tribe notification respects another editor hold");
                ClickControl((Button)terrain.Controls["cancel"]); Scope("Tribe rules"); Click("begin"); Select("government", 0);
                Set("government-name", "Stale draft"); var current = port.Inspect()!;
                port.Apply(new(TribeRuleEditKind.RenameGovernment, current.Revision, current.Session, Name: "Accepted"));
                Click("rename-government-name"); Require(Text("feedback").Contains("changed", StringComparison.Ordinal), "stale rename rejected"); Click("reload");
                Require(Value("government-name") == "Accepted", "reload reads new draft");
                Set("male-title", "New male"); Click("rename-male-title"); Set("female-title", "New female"); Click("rename-female-title");
                Select("government", 6); Set("female-title", "Last female"); Click("rename-female-title"); Capture("titles");
                Select("section", 2); Select("commodity", 15); Set("commodity-name", "New goods"); Click("rename-commodity-name");
                Select("section", 0); Select("tribe", 0); Select("city-style", 3); Select("attack", 2); Select("expansion", 0); Select("civilization", 1); Click("stage"); Click("finish");
                Require(!port.Inspect()!.Open && definitions.Governments[0].Identity.Name == "Accepted" && definitions.Governments[0].Titles.Male == "New male"
                    && definitions.Governments[0].Titles.Female == "New female" && definitions.Governments[6].Titles.Female == "Last female" && definitions.Commodities[15].Name == "New goods", "Apply publishes all renamed families");
                Require(rules.Leaders[0].CityStyle == 3 && rules.Leaders[0].Attack == 1 && rules.Leaders[0].Expand == -1 && rules.Leaders[0].Civilize == 0
                    && rules.Leaders[20].CityStyle == short.MinValue && rules.Leaders[20].Attack == sbyte.MinValue, "Apply converts nominal traits and retains imported row");
                byte[] backup = File.ReadAllBytes(Path.Combine(home, "RULES.BAK")); string text = ClassicText.DecodeWindows1252(backup);
                Require(text.Contains("Accepted", StringComparison.Ordinal) && text.Contains("Last female", StringComparison.Ordinal) && text.Contains("New goods", StringComparison.Ordinal)
                    && text.Contains("retained 20", StringComparison.Ordinal) && text.Contains("keep tail", StringComparison.Ordinal), "native rule output retains leader tails and unrelated source");
                Require(File.ReadAllBytes(Path.Combine(home, "RULES.TXT")).AsSpan().SequenceEqual(prior) && Text("feedback").Contains("RULES.BAK", StringComparison.Ordinal)
                    && Text("feedback").Contains("Home CITY", StringComparison.Ordinal), "home output reports RULES backup and CITY skip"); Capture("applied");
                Click("begin"); Select("section", 1); Select("government", 0); Set("government-name", "世界"); Click("rename-government-name"); Click("finish");
                Require(definitions.Governments[0].Identity.Name == "世界" && Text("feedback").Contains("RULES output failed", StringComparison.Ordinal)
                    && Text("feedback").Contains("RULES.BAK", StringComparison.Ordinal) && Text("feedback").Contains("Home CITY", StringComparison.Ordinal), "failed encoding retains rules and reports both outcomes");
                Require(File.ReadAllBytes(Path.Combine(home, "RULES.BAK")).AsSpan().SequenceEqual(backup), "failed encoding preserves backup"); Capture("failure");
                Click("begin"); Set("government-name", "Accepted"); Click("rename-government-name"); Click("finish");
                // Move through the real scenario-folder port to exercise all non-home CITY outcomes.
                var mode = DesktopScenarioFolders.Bind(game);
                if (runtime.World.Globals.Status.Scenario) { mode.Apply(new(ScenarioModeEditKind.Prepare, mode.Inspect()!.Revision)); }
                Require(mode.Apply(new(ScenarioModeEditKind.Prepare, mode.Inspect()!.Revision, true)).FolderRequired, "scenario folder requested");
                int suffix = 0; while (Directory.Exists(Path.Combine(home, "SCENARIO", "EDIT" + suffix))) { ++suffix; }
                Require(mode.Apply(new(ScenarioModeEditKind.Folder, mode.Inspect()!.Revision, Folder: "EDIT" + suffix)).Receipt.Accepted, "scenario folder accepted");
                string directory = Path.Combine(home, "SCENARIO", "EDIT" + suffix); Directory.CreateDirectory(directory);
                editor.Open(presentation.Cursor); Click("begin"); Click("finish");
                Require(Text("feedback").Contains("No CITY file", StringComparison.Ordinal) && Text("feedback").Contains("exported", StringComparison.Ordinal), "absent CITY reported independently of successful rules");
                var mapping = new OpenCiv2.Core.TribeRuleEditor(runtime.World, rules).CityNames()[0];
                string city = Path.Combine(directory, "CITY.TXT"); File.WriteAllBytes(city, ClassicText.EncodeWindows1252("@" + mapping.Before + " suffix\r\nCity\r\n@STOP\r\n"));
                Click("begin"); Click("finish");
                Require(Text("feedback").Contains("CITY headers updated", StringComparison.Ordinal) && ClassicText.DecodeWindows1252(File.ReadAllBytes(city)).StartsWith("@" + mapping.After.ToUpperInvariant() + "\r\n", StringComparison.Ordinal), "native CITY rewrite reported"); Capture("city");
                File.Delete(city); Directory.CreateDirectory(city); Click("begin"); Click("finish");
                Require(Text("feedback").Contains("CITY output failed", StringComparison.Ordinal) && Text("feedback").Contains("exported", StringComparison.Ordinal), "CITY failure does not hide successful RULES result");
                Click("begin"); Set("government-name", "世界"); Click("rename-government-name"); Click("finish");
                Require(Text("feedback").Contains("CITY output failed", StringComparison.Ordinal) && Text("feedback").Contains("RULES output failed", StringComparison.Ordinal), "both file failures reported");
                Require(game.Editor.Status.Available && definitions.Governments[0].Identity.Name == "世界", "file failures retain accepted rules and release hold"); Capture("both-failures"); Directory.Delete(city);
                Require(runtime.GameplayRandom.Capture() == random && runtime.PresentationRandom.Capture() == presentationRandom, "tribe controls consume no RNG");
                window.Close(); checks.Add("tribe-rules-desktop-" + tag);
                void Scope(string label) { scope.SelectedIndex = scope.Items.Cast<string>().ToList().IndexOf(label); Dispatcher.UIThread.RunJobs(); }
                void Click(string id) => ClickControl((Button)panel.Controls[id]);
                void Set(string id, string value) { ((TextBox)panel.Controls[id]).Text = value; Dispatcher.UIThread.RunJobs(); }
                void Select(string id, int index) { Combo(id).SelectedIndex = index; Dispatcher.UIThread.RunJobs(); }
                ComboBox Combo(string id) => (ComboBox)panel.Controls[id];
                string Value(string id) => ((TextBox)panel.Controls[id]).Text ?? "";
                string Text(string id) => ((TextBlock)panel.Controls[id]).Text ?? "";
                void Layout(int width, int height) { view.Measure(new(width, height)); view.Arrange(new(0, 0, width, height)); Dispatcher.UIThread.RunJobs(); }
                void Capture(string suffix, int width = 1050, int height = 950)
                {
                    Layout(width, height); using var bitmap = new RenderTargetBitmap(new(width, height), new(96, 96)); bitmap.Render(view);
                    bitmap.Save(Path.Combine(output, "tribe-rule-" + tag + "-" + suffix + ".png"), PngBitmapEncoderOptions.Default);
                }
            }
            if (native) { FoundationSuite.WithScenarioCreationOwner((game, runtime, _) => Run(game, runtime), home: home); }
            else { FoundationSuite.WithScenarioModeOwner(home, Run); }
        }
        static void Require(bool condition, string message) { if (!condition) { throw new InvalidOperationException(message); } }
        static void ClickControl(Button button)
        { Require(button.IsEffectivelyEnabled, "enabled tribe control: " + button.Content); button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
    }
}
