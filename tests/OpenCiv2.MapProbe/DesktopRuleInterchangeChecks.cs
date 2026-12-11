using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;

/// <summary>S04 complete-file export through actual desktop controls. Original
/// RULES/DEBUG are explicit external data inputs, never committed fixtures.</summary>
internal static class DesktopRuleInterchangeChecks
{
    internal static void VerifyReturned(string exported, string returned, string output)
    {
        var expected = JsonSerializer.SerializeToNode(Read(exported))!;
        expected["Definitions"]!["Units"]![0]!["CostRows"] = 6;
        var actual = JsonSerializer.SerializeToNode(Read(returned))!;
        if (!JsonNode.DeepEquals(expected, actual))
        { throw new InvalidDataException("Original-returned rules differ from the complete loaded definitions and accepted original unit edit"); }
        File.WriteAllText(output, JsonSerializer.Serialize(new
        {
            passed = true,
            exportedSha256 = Hash(exported),
            returnedSha256 = Hash(returned),
            scope = "Full F03 RuleInput comparison, including required rows, retained references, movement scaling and the original-authored unit edit."
        }));
        Console.WriteLine("Complete original-returned rule definitions verified.");
        static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
        static RuleInput Read(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            using var reader = new OpenCiv2.Formats.Classic.TextReader(new(), new("", "", ""),
                new((_, _) => new("RULES.TXT", new MemoryTextStream(bytes))), TextCase.Ascii);
            return new RuleLoader(reader, TextCase.Ascii).Load("RULES");
        }
    }

    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output, string classicDirectory)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        string home = Path.GetFullPath(Path.Combine(output, "home"));
        if (Directory.Exists(home)) { throw new InvalidOperationException("Use a fresh rule interchange output directory"); }
        Directory.CreateDirectory(Path.Combine(home, "SCENARIO"));
        var source = new ClassicStorage(classicDirectory);
        Dictionary<string, string> inputs = [];
        foreach (string leaf in new[] { "RULES.TXT", "DEBUG.TXT" })
        {
            using var stream = source.OpenReadStream(source.Working, leaf, out string actual)
                ?? throw new InvalidDataException("Missing original data input: " + leaf);
            using var bytes = new MemoryStream(); stream.CopyTo(bytes);
            byte[] data = bytes.ToArray(); File.WriteAllBytes(Path.Combine(home, leaf), data);
            inputs.Add(actual, Convert.ToHexStringLower(SHA256.HashData(data)));
        }
        List<string> checks = [];
        string folder = Path.Combine(home, "SCENARIO", "RULETEST"), scenario = Path.Combine(folder, "RULETEST.SCN");
        FoundationSuite.WithBundledGeneratedOwner((game, runtime) =>
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation);
            var view = new SinglePlayerView(owner, presentation, painter, false,
                scenarioMode: DesktopScenarioFolders.Bind(game), ruleEditor: DesktopAdvanceRuleEditor.Bind(game),
                improvementEditor: DesktopImprovementRuleEditor.Bind(game), unitRuleEditor: DesktopUnitRuleEditor.Bind(game),
                terrainRuleEditor: DesktopTerrainRuleEditor.Bind(game), tribeRuleEditor: DesktopTribeRuleEditor.Bind(game),
                cosmicRuleEditor: DesktopCosmicRuleEditor.Bind(game), chooseScenarioPath: () => Task.FromResult<string?>(scenario),
                exportScenario: path => game.ExportScenario(path, new ClassicStorage(home)))
            { Background = Brushes.White };
            var window = new Window { Width = 1100, Height = 1000, Content = view };
            window.Show(); view.Activate(); Dispatcher.UIThread.RunJobs();
            try
            {
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                editor.Open(presentation.Cursor);
                Press("scenario-mode.toggle"); Press("scenario-mode.confirm");
                Set("scenario-mode.name", "RULETEST"); Press("scenario-mode.create");
                Require(game.Editor.Status is { Scenario: true, Enabled: true } && File.Exists(scenario), "prepared scenario folder through desktop controls");
                var random = runtime.GameplayRandom.Capture(); var visualRandom = runtime.PresentationRandom.Capture();
                Scope("Technology rules"); Press("rule-technology.begin");
                Set("rule-technology.name", "OC2 Flight"); Press("rule-technology.rename");
                Set("rule-technology.ai", "17"); Set("rule-technology.civilized", "-3"); Press("rule-technology.stage"); Finish("rule-technology");
                Require(runtime.Process.Rules.Definitions.Advances[0].Identity.Name == "OC2 Flight", "technology live publication");
                Scope("Improvement and wonder rules"); Press("rule-improvement.begin"); Select("rule-improvement.improvement", 1);
                Set("rule-improvement.name", "OC2 Barracks"); Press("rule-improvement.rename"); Set("rule-improvement.cost", "7"); Set("rule-improvement.upkeep", "2");
                Press("rule-improvement.stage"); Finish("rule-improvement");
                Scope("Unit rules"); Press("rule-unit.begin");
                Set("rule-unit.name", "OC2 Settlers"); Press("rule-unit.rename"); Set("rule-unit.cost", "5"); Set("rule-unit.movement", "2");
                Press("rule-unit.stage"); Finish("rule-unit");
                Scope("Terrain rules"); Press("rule-terrain.begin");
                Set("rule-terrain.name", "OC2 Desert"); Press("rule-terrain.rename"); Set("rule-terrain.food", "2"); Set("rule-terrain.trade", "1");
                Press("rule-terrain.stage"); Finish("rule-terrain");
                Scope("Tribe rules"); Press("rule-tribe.begin"); Select("rule-tribe.section", 1);
                Set("rule-tribe.government-name", "OC2 Anarchy"); Press("rule-tribe.rename-government-name");
                Set("rule-tribe.male-title", "OC2 Chief"); Press("rule-tribe.rename-male-title");
                Select("rule-tribe.section", 2); Set("rule-tribe.commodity-name", "OC2 Hides"); Press("rule-tribe.rename-commodity-name"); Finish("rule-tribe");
                var cosmic = runtime.Process.Rules.Definitions.Cosmic;
                Scope("Cosmic rules"); Press("rule-cosmic.begin");
                Require(((ComboBox)editor.Controls["rule-cosmic.parameter"]).ItemCount > 0, "external DEBUG offers cosmic parameter descriptions");
                Set("rule-cosmic.value", "6"); Press("rule-cosmic.stage"); Finish("rule-cosmic");
                Require(runtime.Process.Rules.Definitions.Cosmic == cosmic, "cosmic export retains current live parameters");
                Require(random == runtime.GameplayRandom.Capture() && visualRandom == runtime.PresentationRandom.Capture(), "rule authoring preserves both random streams");
                Scope("Scenario parameters"); Press("export-scenario");
                Require(File.Exists(scenario) && File.Exists(Path.Combine(folder, "RULES.TXT")), "matching final scenario and complete rules exported");
                File.WriteAllText(Path.Combine(output, "rules-desktop.json"), JsonSerializer.Serialize(new
                {
                    passed = true,
                    checks,
                    inputs,
                    rules = Entry(Path.Combine(folder, "RULES.TXT")),
                    scenario = Entry(scenario),
                    scope = "Bundled stock definitions edited through desktop controls; source RULES/DEBUG supply external rewrite context. Original loading is a separate observation."
                }));
                void Scope(string label)
                {
                    var scope = (ComboBox)editor.Controls["scope"];
                    scope.SelectedIndex = scope.Items.Cast<string>().ToList().IndexOf(label);
                    Require(scope.SelectedIndex >= 0, "editor destination " + label); Dispatcher.UIThread.RunJobs();
                }
                void Finish(string prefix)
                {
                    Press(prefix + ".finish");
                    Require(!editor.ContentSessionOpen && ((TextBlock)editor.Controls[prefix + ".feedback"]).Text!.Contains("exported", StringComparison.Ordinal), "complete rule export " + prefix);
                    view.Measure(new(1100, 1000)); view.Arrange(new(0, 0, 1100, 1000)); Dispatcher.UIThread.RunJobs();
                    using var bitmap = new RenderTargetBitmap(new(1100, 1000), new(96, 96));
                    bitmap.Render(view); bitmap.Save(Path.Combine(output, prefix + ".png"), PngBitmapEncoderOptions.Default);
                }
                void Select(string key, int index) { ((ComboBox)editor.Controls[key]).SelectedIndex = index; Dispatcher.UIThread.RunJobs(); }
                void Set(string key, string text) { ((TextBox)editor.Controls[key]).Text = text; Dispatcher.UIThread.RunJobs(); }
                void Press(string key)
                {
                    var button = (Button)editor.Controls[key];
                    Require(button.IsEffectivelyVisible && button.IsEffectivelyEnabled, "available control " + key);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
                }
            }
            finally { window.Close(); }
        }, home);
        File.WriteAllText(Path.Combine(output, "rules-desktop.identity.json"), ApplicationIdentity.Read(typeof(DesktopRuleInterchangeChecks).Assembly,
            typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly, typeof(ClassicStorage).Assembly));
        Console.WriteLine("Desktop rule interchange checks: " + checks.Count);
        void Require(bool condition, string label) { if (!condition) { throw new InvalidOperationException(label); } checks.Add(label); }
        static object Entry(string path) => new { path, sha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))) };
    }
}
