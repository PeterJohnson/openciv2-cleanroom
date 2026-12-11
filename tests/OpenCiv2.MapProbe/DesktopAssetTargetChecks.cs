using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // Authored distinct colors keep original indexed UI observations meaningful.
    // Reserved palette entries retain P03's definition; no original art is embedded.
    private static uint[] DistinctAssetPalette()
    {
        uint[] palette = ClassicAssetPalette.Create();
        for (int i = 10; i <= 201; i++) palette[i] = (uint)((i + 22) << 16 | 0x60a0);
        palette[13] = 0x226699; palette[42] = 0x22aa55; palette[65] = 0x8855cc;
        palette[101] = 0xffcc22; palette[201] = 0xee3344;
        return palette;
    }
    private static ClassicAssetSheet DistinctAssetSheet(byte color)
        => new(Enumerable.Repeat(color, 640 * 480).ToArray(), DistinctAssetPalette());

    // S04 §9–11: actual target selection and accepted pixels, independent of source-cell selection.
    private static void AssetTargetControls(string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
        {
            string root = Path.GetFullPath(Path.Combine(output, "asset-targets-" + native));
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
            Directory.CreateDirectory(home); Directory.CreateDirectory(saves);
            var kinds = new[] { ClassicAssetKind.City, ClassicAssetKind.Technology, ClassicAssetKind.Unit, ClassicAssetKind.Terrain, ClassicAssetKind.TerrainOverlay };
            var initial = new ClassicAssetArchive(kinds.Select(k => new ClassicAssetSnapshot(
                ClassicAssetFamily.Load(k, DistinctAssetSheet(13)), DistinctAssetPalette(), new(64, 48, 7, new byte[64 * 48]), new(64, 32, 7, new byte[64 * 32]))));
            foreach (var kind in kinds) File.WriteAllBytes(Path.Combine(home, ClassicAssetLayout.SheetName(kind) + ".BMP"), DistinctAssetSheet(13).EncodeBmp());
            void Run(SinglePlayerGame game)
            {
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable editing");
                var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home).WithGraphics(initial);
                var persistence = new EventMediaScenarioPersistence(); var presentation = new SinglePlayerDesktopPresentation();
                using var recording = native ? new DesktopNativeReplay(new string('a', 64), new string('b', 64)) : null;
                using var content = new DesktopClassicGameplayContent(resources);
                using var owner = native
                    ? DesktopScenarioResources.Load(DesktopScenarioResourcesCodec.Encode(EventMediaScenarioPersistence.Encode(game.CaptureNativeScenarioOwner()), resources, persistence.MaximumBytes),
                        saves, presentation, null, null, CancellationToken.None, persistence, _ => throw new InvalidOperationException(), recording)!
                    : new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation)
                    {
                        ImprovementEditor = DesktopImprovementRuleEditor.Bind(game),
                        TerrainRuleEditor = DesktopTerrainRuleEditor.Bind(game),
                        RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, content)
                    };
                if (!native) DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "targets.oc2save"), new ClassicStorage(saves), primary: true);
                owner.NotifyExecutionBoundary();
                // Last targets and every family with more than one target are exercised; base/resource rows remain distinct.
                Check(RuleAssetParent.City, 0, 0, 48, 47, ClassicAssetKind.City, 47);
                Check(RuleAssetParent.City, 0, 1, 4, 3, ClassicAssetKind.CityMiscellaneous, 3);
                Check(RuleAssetParent.City, 0, 2, 16, 15, ClassicAssetKind.Flag, 15);
                Check(RuleAssetParent.Improvement, 1, 1, 8, 7, ClassicAssetKind.Explosion, 7);
                Check(RuleAssetParent.Improvement, 1, 2, 1, 0, ClassicAssetKind.Cursor, 0);
                Check(RuleAssetParent.Terrain, 3, 0, 17, 16, ClassicAssetKind.TerrainOverlay, 31);
                Check(RuleAssetParent.Terrain, 0, 1, 24, 23, ClassicAssetKind.TerrainMiscellaneous, 23);
                Check(RuleAssetParent.Terrain, 0, 2, 20, 19, ClassicAssetKind.TerrainOverlay, 67);
                Check(RuleAssetParent.Terrain, 0, 3, 32, 31, ClassicAssetKind.Coast, 31);
                Check(RuleAssetParent.Terrain, 4, 0, 17, 0, ClassicAssetKind.Terrain, 4);
                Check(RuleAssetParent.Terrain, 5, 0, 17, 0, ClassicAssetKind.Terrain, 5);
                Check(RuleAssetParent.Terrain, 4, 0, 17, 1, ClassicAssetKind.TerrainOverlay, 48);
                Check(RuleAssetParent.Terrain, 4, 0, 17, 16, ClassicAssetKind.TerrainOverlay, 63);
                Check(RuleAssetParent.Terrain, 5, 0, 17, 1, ClassicAssetKind.TerrainOverlay, 32);
                Check(RuleAssetParent.Terrain, 5, 0, 17, 16, ClassicAssetKind.TerrainOverlay, 47);
                Check(RuleAssetParent.Terrain, 14, 0, 1, 0, ClassicAssetKind.Terrain, 25);
                var final = owner.Graphics!;
                CheckConnectedArt(final);
                // Retain authored, actually exported sheets for an independent original-game
                // interchange run; source-free restoration still deletes its own inputs.
                string exported = Path.Combine(root, "exported"); Directory.CreateDirectory(exported);
                foreach (string sheet in new[] { "ICONS", "CITIES", "TERRAIN1", "TERRAIN2" })
                    File.Copy(Path.Combine(home, sheet + ".BMP"), Path.Combine(exported, sheet + ".BMP"));
                Directory.Delete(home, true);
                byte[] saved = Save(owner); owner.Dispose();
                if (recording is not null)
                {
                    byte[] capsule = recording.Capture(); var document = DesktopNativeReplayCodec.Decode(capsule);
                    var inputs = document.Document.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.PixelAsset>().ToArray();
                    Require(inputs.Length == 16 && inputs.All(p => p.Result.Receipt.Accepted && p.Result.Exported == true), "recorder captures exactly sixteen accepted target edits with sheet output");
                    ClassicAssetArchive? replayed = null;
                    DesktopNativeReplay.Replay(capsule, new string('a', 64), null, a => replayed = a);
                    CheckConnectedArt(replayed!);
                    Require(replayed!.Identity == final.Identity && !Directory.Exists(home), "selected targets replay exactly without source files or new output");
                }
                using var restored = native
                    ? DesktopScenarioResources.Load(saved, saves, new(), null, null, CancellationToken.None, persistence, _ => throw new InvalidOperationException(), null)!
                    : DesktopSinglePlayerPersistence.Load(saved, saves, new(), null, null, CancellationToken.None, null, null)!;
                Require(restored.Graphics!.Identity == final.Identity && restored.RuleAssetImporter is IPixelAssetEditor, "restored owner retains every selected target and editor capability");
                CheckConnectedArt(restored.Graphics);
                _ = Save(restored);
                Require(!Directory.Exists(home), "restoration and resave do not recreate source paths");

                void CheckConnectedArt(ClassicAssetArchive archive)
                {
                    var art = MapArtSelection.ApplyAccepted(null, archive)!;
                    foreach (int type in new[] { 4, 5 }) foreach (int variant in new[] { 0, 15 })
                    {
                        var image = art.Image(MapArtCatalog.Stock.Relief[type][variant])!.Pixels;
                        int at = (4 * image.Width + 3) * 4;
                        Require(image.Pixels.Slice(at, 4).SequenceEqual(new byte[] { 255, 204, 34, 255 }),
                            $"connected terrain {type}/{variant} presents the accepted pixel after owner persistence/replay");
                    }
                }

                byte[] Save(SinglePlayerDesktopGame target)
                { if (native) return persistence.Save(); Require(target.SaveNative() == CoreSaveStatus.Success, "native file save succeeds"); return File.ReadAllBytes(target.NativeSavePath!); }

                void Check(RuleAssetParent parent, int row, int group, int count, int selected, ClassicAssetKind kind, int cell)
                {
                    Func<RuleAssetRequest> current; Action close;
                    if (parent == RuleAssetParent.City)
                    { current = () => new(parent, owner.Editor.InspectScenario()!.Revision, 0, row); close = () => { }; }
                    else
                    { var opened = OpenAssetRules(owner, parent); current = () => opened.Current() with { Row = row }; close = opened.Cancel; }
                    var picker = new RuleImagePicker();
                    var panel = new RuleAssetImportPanel(owner.RuleAssetImporter!, picker, current, () => { }, () => { }, "targets");
                    var scroll = new ScrollViewer { Content = panel, Background = Brushes.White };
                    var window = new Window { Width = 720, Height = 700, Content = scroll }; window.Show(); panel.Load(); Dispatcher.UIThread.RunJobs();
                    var controls = panel.Controls; var modes = (ComboBox)controls["mode"]; var targets = (ComboBox)controls["target"];
                    modes.SelectedIndex = group; Dispatcher.UIThread.RunJobs();
                    Require(targets.ItemCount == count, $"{parent}/{row}/{group} offers exactly {count} admitted targets");
                    string before = owner.Graphics!.Identity;
                    for (int i = 0; i < count; i++) { targets.SelectedIndex = i; Dispatcher.UIThread.RunJobs(); Require(controls["pixel.open"].IsEnabled, "offered target opens a valid pixel child"); }
                    Require(owner.Graphics.Identity == before, "browsing every target is inert");
                    targets.SelectedIndex = selected; Dispatcher.UIThread.RunJobs();
                    if (parent == RuleAssetParent.City && group == 0)
                    {
                        var pending = new TaskCompletionSource<ClassicAssetSelection?>(); picker.Next = pending.Task; Click("choose");
                        Require(!targets.IsEnabled, "file chooser locks target selection");
                        targets.SelectedIndex = 1; Dispatcher.UIThread.RunJobs(); pending.SetResult(RuleChosen(kind)); Dispatcher.UIThread.RunJobs();
                        Require(picker.LastCancellation.IsCancellationRequested && !controls["draft"].IsVisible && owner.Graphics.Identity == before,
                            "invalidated target ignores a late file chooser result");
                        targets.SelectedIndex = selected; Dispatcher.UIThread.RunJobs();
                        modes.SelectedIndex = 1; Dispatcher.UIThread.RunJobs(); modes.SelectedIndex = 0; Dispatcher.UIThread.RunJobs();
                        Require(targets.SelectedIndex == selected, "city row survives switching image groups");
                    }
                    var prior = owner.Graphics.Family(ClassicAssetLayout.SheetName(kind))!.OpenFamily();
                    if (kind == ClassicAssetKind.Flag)
                    {
                        targets.BringIntoView(); Dispatcher.UIThread.RunJobs();
                        using var bitmap = new RenderTargetBitmap(new(720, 700), new(96, 96)); bitmap.Render(scroll);
                        bitmap.Save(Path.Combine(root, "dark-flag-target.png"), PngBitmapEncoderOptions.Default);
                    }
                    if (kind == ClassicAssetKind.Cursor)
                    {
                        picker.Next = Task.FromResult<ClassicAssetSelection?>(new("ICONS.BMP", new(DistinctAssetSheet(42).EncodeBmp()))); Click("choose");
                        Require(!controls["import-all"].IsEnabled, "cursor parent disables bulk import");
                        ((Button)controls["import-all"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Require(!controls["confirmation"].IsVisible && owner.Graphics.Identity == before, "forced cursor bulk click cannot open confirmation"); Click("discard");
                    }
                    Click("pixel.open");
                    Require(!targets.IsEnabled && !modes.IsEnabled, "open pixel draft locks target and group selection");
                    if (kind == ClassicAssetKind.Cursor)
                    {
                        picker.Next = Task.FromResult<ClassicAssetSelection?>(new("ICONS.BMP", new(DistinctAssetSheet(42).EncodeBmp()))); Click("pixel.import");
                        Require(!controls["pixel.import-all"].IsEnabled, "cursor child disables bulk but allows single import"); Click("pixel.import-use");
                    }
                    ((NumericUpDown)controls["pixel.color"]).Value = 101;
                    Click("pixel.left-color"); ((NumericUpDown)controls["pixel.x"]).Value = 3; ((NumericUpDown)controls["pixel.y"]).Value = 4; Click("pixel.paint");
                    controls["pixel.apply"].BringIntoView(); Dispatcher.UIThread.RunJobs();
                    Require(controls["pixel.apply"].TranslatePoint(new(0, 0), scroll) is { Y: >= 0 and < 700 }, "target Apply remains reachable in compact window");
                    if (kind == ClassicAssetKind.Flag)
                    { using var bitmap = new RenderTargetBitmap(new(720, 700), new(96, 96)); bitmap.Render(scroll); bitmap.Save(Path.Combine(root, "dark-flag.png"), PngBitmapEncoderOptions.Default); }
                    if (parent == RuleAssetParent.Terrain && row is 4 or 5 && selected != 0)
                    {
                        using var bitmap = new RenderTargetBitmap(new(720, 700), new(96, 96)); bitmap.Render(scroll);
                        bitmap.Save(Path.Combine(root, $"connected-{row}-{selected}.png"), PngBitmapEncoderOptions.Default);
                    }
                    Click("pixel.apply");
                    Require(targets.SelectedIndex == selected && targets.IsEnabled, "accepted edit retains the selected target");
                    var family = owner.Graphics!.Family(ClassicAssetLayout.SheetName(kind))!.OpenFamily();
                    Require(family.Sprite(kind, cell).Pixel(3, 4) == 101, $"accepted pixel reaches exact {kind} cell {cell}");
                    foreach (int other in ClassicAssetLayout.BulkCells(kind))
                    {
                        if (other == cell) continue;
                        var old = prior.Sprite(kind, other); var now = family.Sprite(kind, other);
                        byte[] a = new byte[old.Width * old.Height], b = new byte[now.Width * now.Height]; old.CopyPixels(a); now.CopyPixels(b);
                        Require(a.AsSpan().SequenceEqual(b), "unselected sprites remain unchanged");
                    }
                    Require(family.Sprite(kind, cell).Key == (kind == ClassicAssetKind.Cursor ? 42 : 13), "accepted target samples its top-left pixel key");
                    var bmp = ClassicAssetSheet.Decode(File.ReadAllBytes(Path.Combine(home, ClassicAssetLayout.SheetName(kind) + ".BMP")), DistinctAssetPalette());
                    Require(bmp.Extract(kind, cell).Pixel(3, 4) == 101, "exported sheet contains the selected target edit");
                    panel.Close(); close(); window.Close(); Dispatcher.UIThread.RunJobs();
                    Require(owner.Graphics.Identity != before && owner.CanSave, "closing target and parent retains acceptance and releases saving");
                    void Click(string id)
                    { Dispatcher.UIThread.RunJobs(); var b = (Button)controls[id]; Require(b.IsEffectivelyEnabled, "enabled " + id); b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
                }
            }
            if (native) FoundationSuite.WithScenarioCreationOwner((game, _, _) => Run(game), home: home);
            else FoundationSuite.WithScenarioModeOwner(home, (game, _) => Run(game));
            void Require(bool value, string message)
            { if (!value) throw new InvalidOperationException("Asset targets: " + message); checks.Add($"asset targets {native}: {message}"); }
        }
    }
}
