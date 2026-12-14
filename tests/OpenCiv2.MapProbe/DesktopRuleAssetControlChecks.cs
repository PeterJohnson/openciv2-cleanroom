using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void RuleAssetControls(string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
            foreach (var parent in new[] { RuleAssetParent.Advance, RuleAssetParent.Improvement, RuleAssetParent.Terrain })
            {
                string root = Path.GetFullPath(Path.Combine(output, $"rule-asset-controls-{native}-{parent}")); Directory.CreateDirectory(root);
                void Run(SinglePlayerGame game, SessionRuntime runtime)
                {
                    Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable rule asset controls");
                    uint[] palette = ClassicAssetPalette.Create(); palette[202] = 0x123456;
                    var initial = new ClassicAssetArchive(new[] { ClassicAssetKind.Technology, ClassicAssetKind.Terrain, ClassicAssetKind.TerrainOverlay, ClassicAssetKind.Unit }
                        .Select(kind => new ClassicAssetSnapshot(ClassicAssetFamily.Load(kind, AssetSheet(13)), palette, new(64, 48, 7, new byte[64 * 48]), new(64, 32, 7, new byte[64 * 32]))));
                    using var content = new DesktopClassicGameplayContent(ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root).WithGraphics(initial));
                    var assets = DesktopRuleAssetImporter.Bind(game, content)!; var picker = new RuleImagePicker();
                    StackPanel panel; Dictionary<string, Control> controls; Action load, cancel, rename;
                    string rowId;
                    switch (parent)
                    {
                        case RuleAssetParent.Advance:
                            var advances = DesktopAdvanceRuleEditor.Bind(game); var advancePanel = new AdvanceRuleEditorPanel(advances, () => { }, assets, picker);
                            panel = advancePanel; controls = advancePanel.Controls; load = advancePanel.Load; cancel = advancePanel.Cancel; rowId = "technology";
                            rename = () => { var v = advances.Inspect()!; advances.Apply(new(AdvanceRuleEditKind.Rename, v.Revision, v.Session, Name: "Changed art")); };
                            break;
                        case RuleAssetParent.Improvement:
                            var improvements = DesktopImprovementRuleEditor.Bind(game); var improvementPanel = new ImprovementRuleEditorPanel(improvements, () => { }, assets, picker);
                            panel = improvementPanel; controls = improvementPanel.Controls; load = improvementPanel.Load; cancel = improvementPanel.Cancel; rowId = "improvement";
                            rename = () => { var v = improvements.Inspect()!; improvements.Apply(new(ImprovementRuleEditKind.Rename, v.Revision, v.Session, 1, Name: "Changed art")); };
                            break;
                        default:
                            var terrains = DesktopTerrainRuleEditor.Bind(game); var terrainIcons = new RuleIconSource();
                            terrainIcons.Select(MapArtSelection.ApplyAccepted(null, initial));
                            var terrainPanel = new TerrainRuleEditorPanel(terrains, () => { }, assets, picker, terrainIcons);
                            panel = terrainPanel; controls = terrainPanel.Controls; load = terrainPanel.Load; cancel = terrainPanel.Cancel; rowId = "terrain";
                            rename = () => { var v = terrains.Inspect()!; terrains.Apply(new(TerrainRuleEditKind.Rename, v.Revision, v.Session, Name: "Changed art")); };
                            break;
                    }
                    var scroll = new ScrollViewer { Content = panel, Background = Brushes.White };
                    var window = new Window { Width = 680, Height = 600, Content = scroll }; window.Show(); Dispatcher.UIThread.RunJobs();
                    load();
                    if (panel is ImprovementRuleEditorPanel improvementControls) { improvementControls.Refresh(true); }
                    if (panel is TerrainRuleEditorPanel terrainControls) { terrainControls.Refresh(true); }
                    Click("begin");
                    if (parent == RuleAssetParent.Terrain)
                    {
                        var row = (ComboBox)controls[rowId];
                        var groups = (ComboBox)controls["images.mode"];
                        var targets = (ComboBox)controls["images.target"];
                        var preview = (RuleIconControl)controls["images.current-image"];
                        foreach (int index in new[] { 0, 3, 4, 5, 11, 30 })
                        {
                            row.SelectedIndex = index;
                            Dispatcher.UIThread.RunJobs();
                            Click("images");
                            var help = (Expander)controls["images.terrain-help"];
                            Require(help.IsEffectivelyVisible && !help.IsExpanded, "terrain layer help available");
                            help.IsExpanded = true;
                            for (int group = 0; group < (index == 0 ? 4 : 1); ++group)
                            {
                                groups.SelectedIndex = group;
                                Dispatcher.UIThread.RunJobs();
                                int count = group switch { 0 => index is 3 or 4 or 5 ? 17 : 1, 1 => 24, 2 => 20, _ => 32 };
                                Require(targets.ItemCount == count, "full terrain preview group");
                                for (int i = 0; i < count; ++i)
                                {
                                    targets.SelectedIndex = i;
                                    Dispatcher.UIThread.RunJobs();
                                    Require(preview.IsEffectivelyVisible && preview.Pixels is not null, $"terrain preview {index}/{group}/{i}");
                                }
                            }
                            Click("images.close");
                            Require(row.SelectedIndex == index, "overlay return preserves rule selection");
                        }
                        row.SelectedIndex = 0;
                        Dispatcher.UIThread.RunJobs();
                    }
                    if (parent == RuleAssetParent.Advance)
                    {
                        var row = (ComboBox)controls[rowId];
                        foreach (int index in new[] { 63, 64, 99 })
                        {
                            row.SelectedIndex = index; Dispatcher.UIThread.RunJobs(); Click("images");
                            Require(controls["images.pixel.open"].IsEnabled == (index < 64), $"shared marker backing boundary for advance {index}");
                            if (index == 63) { Click("images.pixel.open"); Click("images.pixel.cancel"); }
                            else { controls["images.pixel.open"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
                            Click("images.close");
                            Require(content.Resources.Graphics.Identity == initial.Identity, "cancelled or unavailable pixel children preserve all families");
                        }
                        row.SelectedIndex = 0; Dispatcher.UIThread.RunJobs();
                    }
                    ((TextBox)controls["name"]).Text = "Staged art"; Dispatcher.UIThread.RunJobs();
                    Require(!controls["images"].IsEnabled, "unstaged rule changes prevent image entry"); Click("rename");
                    if (parent == RuleAssetParent.Advance)
                    { ((ComboBox)controls["epoch"]).SelectedIndex = 3; ((ComboBox)controls["category"]).SelectedIndex = 4; Dispatcher.UIThread.RunJobs(); Click("stage"); }
                    Click("images");
                    Require(!controls[rowId].IsEffectivelyVisible && !controls["finish"].IsEnabled && controls["cancel"].IsEffectivelyEnabled,
                        "image child holds row edits and export while retaining parent Cancel");
                    Require(((TextBlock)controls["images.state"]).Text!.Contains("Staged art", StringComparison.Ordinal), "image child shows staged parent name");
                    var kinds = parent switch
                    {
                        RuleAssetParent.Advance => new[] { ClassicAssetKind.Technology },
                        RuleAssetParent.Improvement => new[] { ClassicAssetKind.Building, ClassicAssetKind.Explosion },
                        _ => new[] { ClassicAssetKind.Terrain, ClassicAssetKind.TerrainMiscellaneous, ClassicAssetKind.TerrainOverlay, ClassicAssetKind.Coast }
                    };
                    var modes = (ComboBox)controls["images.mode"]; Require(modes.ItemCount == kinds.Length + (parent == RuleAssetParent.Improvement ? 1 : 0), "supported image groups include the single-image cursor");
                    var random = runtime.GameplayRandom.Capture();
                    for (int i = 0; i < kinds.Length; i++)
                    {
                        modes.SelectedIndex = i; Dispatcher.UIThread.RunJobs(); var kind = kinds[i]; var chosen = RuleChosen(kind);
                        string previous = content.Resources.Graphics.Identity;
                        Select(new("UNITS.BMP", chosen.Bytes)); Require(!controls["images.draft"].IsVisible, "wrong-family selection does not create a draft");
                        Select(new(chosen.Path, new([1, 2]))); Require(!controls["images.draft"].IsVisible, "malformed image does not create a draft");
                        Select(chosen);
                        Require(picker.LastKind == kind && content.Resources.Graphics.Identity == previous && runtime.GameplayRandom.Capture() == random,
                            "chooser uses the selected group and preview preserves graphics and RNG");
                        var cells = (ComboBox)controls["images.cell"];
                        Require(cells.ItemCount == ClassicAssetLayout.Count(kind) && cells.SelectedIndex == 0, "group picker offers its complete source cell range");
                        if (kind == ClassicAssetKind.Terrain)
                        { cells.SelectedIndex = 11; Require(cells.SelectedItem!.ToString()!.Contains("preview only", StringComparison.Ordinal), "unused terrain source cells are marked preview-only"); }
                        cells.SelectedIndex = cells.ItemCount - 1; Dispatcher.UIThread.RunJobs();
                        Require(AutomationProperties.GetName(controls["images.preview"]) == "Preview of source image " + cells.ItemCount, "preview labels follow the selected source cell");
                        Click("images.import-all"); Require(controls["images.confirmation"].IsVisible && !modes.IsEnabled && !controls["images.choose"].IsEnabled,
                            "confirmation holds group and file selection");
                        Click("images.decline"); Require(content.Resources.Graphics.Identity == previous, "declining bulk confirmation retains all accepted state");
                        Click("images.import-all"); Click("images.confirm");
                        var family = content.Resources.Graphics.Family(ClassicAssetLayout.SheetName(kind))!.OpenFamily();
                        var included = ClassicAssetLayout.BulkCells(kind).ToArray();
                        Require(family.Sprite(kind, included[0]).Pixel(0, 0) == 42 && family.Sprite(kind, included[^1]).Pixel(0, 0) == 55,
                            "confirmation imports all target images independently of the previewed cell");
                        Require(!controls["images.draft"].IsVisible && !game.CanSaveContinuation, "successful import clears selection and retains the rule session hold");
                        Select(chosen); Click("images.discard"); Require(!controls["images.draft"].IsVisible, "discard clears an unused selection");
                        Click("images.pixel.open");
                        picker.Next = Task.FromResult<ClassicAssetSelection?>(chosen); Click("images.pixel.import");
                        ((ComboBox)controls["images.pixel.import-cell"]).SelectedIndex = ClassicAssetLayout.Count(kind) - 1;
                        Click("images.pixel.import-all"); Click("images.pixel.bulk-confirm");
                        Require(controls["images.pixel.body"].IsVisible && !controls["images.pixel.bulk-confirmation"].IsVisible,
                            "generic nested bulk refresh retains its pixel parent for " + kind);
                        string bulk = content.Resources.Graphics.Identity; Click("images.pixel.undo"); Click("images.pixel.cancel");
                        Require(content.Resources.Graphics.Identity == bulk, "generic pixel Cancel retains bulk images for " + kind);
                    }
                    modes.SelectedIndex = 0; Dispatcher.UIThread.RunJobs(); var image = RuleChosen(kinds[0]); Select(image);
                    string accepted = content.Resources.Graphics.Identity; rename(); Click("images.import-all"); Click("images.confirm");
                    Require(Feedback().Contains("Close and reopen", StringComparison.Ordinal) && content.Resources.Graphics.Identity == accepted, "stale confirmation does not publish graphics");
                    Click("images.close"); Click("images");
                    Require(((TextBlock)controls["images.state"]).Text!.Contains("Changed art", StringComparison.Ordinal), "reopened child refreshes the parent selection");
                    var pending = new TaskCompletionSource<ClassicAssetSelection?>(); picker.Next = pending.Task; Click("images.choose");
                    Click("images.close"); Click("images"); pending.SetResult(image); Dispatcher.UIThread.RunJobs();
                    Require(picker.LastCancellation.IsCancellationRequested && !controls["images.draft"].IsVisible && Feedback() == "", "late chooser completion cannot populate a reopened child");
                    Select(image); Click("images.import-all"); controls["images.confirm"].BringIntoView(); Dispatcher.UIThread.RunJobs();
                    Require(controls["images.confirm"].TranslatePoint(new(0, 0), scroll) is { Y: >= 0 and < 600 }, "small window reaches rule image confirmation");
                    Capture("confirmation"); Click("images.decline"); controls["images.preview"].BringIntoView(); Dispatcher.UIThread.RunJobs(); Capture("preview");
                    Select(new(image.Path, new(AssetSheet(88).EncodeBmp())));
                    AssetExportControls(root, controls, "images.", Click, kinds[0], () => content.Resources.Graphics.Identity, checks, scroll);
                    Click("cancel"); Require(content.Resources.Graphics.Identity == accepted && game.Editor.Status.Available, "parent Cancel retains imported rule graphics and releases the hold");
                    Click("begin"); Click("images"); pending = new(); picker.Next = pending.Task; Click("images.choose"); Click("cancel");
                    pending.SetResult(image); Dispatcher.UIThread.RunJobs();
                    Require(picker.LastCancellation.IsCancellationRequested && !controls["images.draft"].IsVisible && game.Editor.Status.Available, "parent Cancel abandons pending image selection");
                    Click("begin");
                    if (parent == RuleAssetParent.Improvement)
                    {
                        ((ComboBox)controls[rowId]).SelectedIndex = 0; Dispatcher.UIThread.RunJobs(); Click("images");
                        Require(((ComboBox)controls["images.mode"]).ItemCount == 2 && ((ComboBox)controls["images.mode"]).SelectedItem!.ToString() == "Explosions",
                            "improvement row zero offers explosions and cursor without a nonexistent building icon"); Click("images.close");
                    }
                    Click("images"); pending = new(); picker.Next = pending.Task; Click("images.choose"); window.Close(); Dispatcher.UIThread.RunJobs();
                    pending.SetResult(image); Dispatcher.UIThread.RunJobs(); Require(picker.LastCancellation.IsCancellationRequested && !controls["images.draft"].IsVisible, "detachment abandons pending rule image selection"); cancel();

                    void Select(ClassicAssetSelection value) { picker.Next = Task.FromResult<ClassicAssetSelection?>(value); Click("images.choose"); }
                    string Feedback() => ((TextBlock)controls["images.feedback"]).Text ?? "";
                    void Capture(string name)
                    { using var bitmap = new RenderTargetBitmap(new(680, 600), new(96, 96)); bitmap.Render(scroll); bitmap.Save(Path.Combine(root, name + ".png"), PngBitmapEncoderOptions.Default); }
                    void Click(string id)
                    {
                        Dispatcher.UIThread.RunJobs(); var button = (Button)controls[id];
                        if (!button.IsEffectivelyEnabled) { throw new InvalidOperationException("Disabled rule asset control: " + parent + "." + id); }
                        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
                    }
                }
                if (native) { FoundationSuite.WithScenarioCreationOwner((game, runtime, _) => Run(game, runtime), home: root); }
                else { FoundationSuite.WithScenarioModeOwner(root, Run); }
            }
        void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } checks.Add(message); }
    }
    private static ClassicAssetSelection RuleChosen(ClassicAssetKind kind)
    {
        byte[] pixels = Enumerable.Repeat((byte)42, 640 * 480).ToArray();
        var last = ClassicAssetLayout.Cell(kind, ClassicAssetLayout.Count(kind) - 1);
        for (int y = last.Y; y < last.Y + last.Height; y++) { pixels.AsSpan(y * 640 + last.X, last.Width).Fill(55); }
        var first = ClassicAssetLayout.Cell(kind, 0); pixels[first.Y * 640 + first.X + 1] = 9; pixels[first.Y * 640 + first.X + 2] = 7; pixels[first.Y * 640 + first.X + 3] = 202;
        uint[] colors = ClassicAssetPalette.Create(); colors[42] = 0x21d759; colors[55] = 0xa125d7;
        return new("chosen\\" + ClassicAssetLayout.SheetName(kind) + ".BMP", new(new ClassicAssetSheet(pixels, colors).EncodeBmp()));
    }
    private sealed class RuleImagePicker : IClassicAssetPicker
    {
        internal Task<ClassicAssetSelection?> Next = Task.FromResult<ClassicAssetSelection?>(null);
        internal CancellationToken LastCancellation;
        internal ClassicAssetKind LastKind;
        public Task<ClassicAssetSelection?> PickAsync(ClassicAssetKind kind, CancellationToken cancellation)
        { LastKind = kind; LastCancellation = cancellation; return Next; }
    }
}
