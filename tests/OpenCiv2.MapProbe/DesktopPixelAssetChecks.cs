using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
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
    private static void PixelAssetControls(string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
            foreach (bool initialized in new[] { false, true })
            {
                string root = Path.GetFullPath(Path.Combine(output, $"pixels-{native}-{initialized}"));
                if (Directory.Exists(root)) Directory.Delete(root, true);
                string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves"); Directory.CreateDirectory(home); Directory.CreateDirectory(saves);
                File.WriteAllBytes(Path.Combine(home, "EDITORPT.GIF"), FoundationSuite.AssetInputGif());
                File.WriteAllBytes(Path.Combine(home, "UNITS.BMP"), DistinctAssetSheet(13).EncodeBmp());
                File.WriteAllBytes(Path.Combine(home, "ICONS.BMP"), DistinctAssetSheet(13).EncodeBmp());
                var initialUnits = ClassicAssetFamily.Load(ClassicAssetKind.Unit, DistinctAssetSheet(13));
                if (initialized) initialUnits.Replace(ClassicAssetKind.Unit, 0, new(80, 50, 7, Enumerable.Repeat((byte)13, 80 * 50).ToArray()));
                var initial = initialized ? new ClassicAssetArchive([new(initialUnits, DistinctAssetPalette())]) : ClassicAssetArchive.Empty;
                void Run(SinglePlayerGame game)
                {
                    Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable editor");
                    var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home).WithGraphics(initial);
                    var persistence = new EventMediaScenarioPersistence(); var presentation = new SinglePlayerDesktopPresentation();
                    using var recording = native ? new DesktopNativeReplay(new string('a', 64), new string('b', 64)) : null;
                    using var content = new DesktopClassicGameplayContent(resources);
                    using var owner = native
                        ? DesktopScenarioResources.Load(DesktopScenarioResourcesCodec.Encode(EventMediaScenarioPersistence.Encode(game.CaptureNativeScenarioOwner()), resources, persistence.MaximumBytes),
                            saves, presentation, null, null, CancellationToken.None, persistence, _ => throw new InvalidOperationException(), recording)!
                        : new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation)
                        {
                            RuleEditor = DesktopAdvanceRuleEditor.Bind(game),
                            UnitRuleEditor = DesktopUnitRuleEditor.Bind(game, content),
                            UnitAssetImporter = DesktopUnitAssetImporter.Bind(game, content),
                            RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, content)
                        };
                    if (!native) DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "pixels.oc2save"), new ClassicStorage(saves), primary: true);
                    owner.NotifyExecutionBoundary(); var picker = new AssetPicker();
                    var panel = new UnitRuleEditorPanel(owner.UnitRuleEditor!, () => { }, assetPort: owner.UnitAssetImporter, assetPicker: picker);
                    var scroll = new ScrollViewer { Content = panel, Background = Brushes.White };
                    var window = new Window { Width = 720, Height = 700, Content = scroll }; window.Show(); Dispatcher.UIThread.RunJobs();
                    panel.Load(); panel.Refresh(true); Click("begin"); Click("images"); Click("images.pixel.open");
                    Require(panel.Controls["images.pixel.body"].IsVisible && !panel.Controls["images.choose"].IsEnabled && !panel.Controls["images.export.begin"].IsEnabled,
                        "pixel child excludes competing import and export controls");
                    Require(owner.Graphics!.Identity == initial.Identity, "opening and source initialization are inert");
                    Paint(19, 5, 6); Click("images.pixel.cancel"); Require(owner.Graphics.Identity == initial.Identity, "Cancel discards painted pixels");
                    Click("images.pixel.open"); Paint(19, 5, 6); Click("images.pixel.undo"); Click("images.pixel.undo");
                    ((ComboBox)panel.Controls["images.pixel.tool"]).SelectedItem = ClassicPixelTool.Marker;
                    Coordinates(14, 8); Click("images.pixel.paint");
                    ((ComboBox)panel.Controls["images.pixel.tool"]).SelectedItem = ClassicPixelTool.Dots;
                    Paint(9, 7, 6);
                    ((ComboBox)panel.Controls["images.pixel.tool"]).SelectedItem = ClassicPixelTool.Line;
                    Dispatcher.UIThread.RunJobs();
                    var canvas = panel.Controls["images.pixel.canvas"]; var swatches = panel.Controls["images.pixel.palette"];
                    int pointerScale = initialized ? 2 : 4;
                    using (var pointer = new Pointer(311, PointerType.Mouse, true))
                    {
                        var down = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
                        var moving = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
                        swatches.RaiseEvent(new PointerPressedEventArgs(swatches, pointer, window, swatches.TranslatePoint(new(10 * 12 + 1, 2 * 12 + 1), window)!.Value, 0, down, KeyModifiers.None, 1));
                        Require(AutomationProperties.GetName(canvas)!.Contains("left color 42", StringComparison.Ordinal), "palette receives pointer coordinates in window space");
                        canvas.RaiseEvent(new PointerPressedEventArgs(canvas, pointer, window, canvas.TranslatePoint(new(2 * pointerScale + 1, 3 * pointerScale + 1), window)!.Value, 1, down, KeyModifiers.None, 1));
                        var overPalette = swatches.TranslatePoint(new(1, 1), window)!.Value;
                        canvas.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, canvas, pointer, window, overPalette, 2, moving, KeyModifiers.None));
                        canvas.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, canvas, pointer, window, canvas.TranslatePoint(new(5 * pointerScale + 1, 3 * pointerScale + 1), window)!.Value, 3, moving, KeyModifiers.None));
                        canvas.RaiseEvent(new PointerReleasedEventArgs(canvas, pointer, window, canvas.TranslatePoint(new(5 * pointerScale + 1, 3 * pointerScale + 1), window)!.Value, 4,
                            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
                    }
                    Require(AutomationProperties.GetName(panel.Controls["images.pixel.canvas"])!.Contains("marker 14,8", StringComparison.Ordinal), "canvas reports marker and owned pixel extent");
                    panel.Controls["images.pixel.canvas"].BringIntoView(); Dispatcher.UIThread.RunJobs();
                    scroll.Measure(new(720, 700)); scroll.Arrange(new(0, 0, 720, 700));
                    using (var bitmap = new RenderTargetBitmap(new(720, 700), new(96, 96))) { bitmap.Render(scroll); bitmap.Save(Path.Combine(root, "pixel-draft.png"), PngBitmapEncoderOptions.Default); }
                    panel.Controls["images.pixel.apply"].BringIntoView(); Dispatcher.UIThread.RunJobs();
                    Require(panel.Controls["images.pixel.apply"].TranslatePoint(new(0, 0), scroll) is { Y: >= 0 and < 700 }, "small desktop window reaches Apply");
                    Click("images.pixel.apply"); var accepted = owner.Graphics!;
                    var units = accepted.Family("UNITS")!.OpenFamily(); var sprite = units.Sprite(ClassicAssetKind.Unit, 0);
                    Require(sprite.Pixel(4, 3) == 42, "palette pointer selection and line drag preserve continuity over palette: " + sprite.Pixel(2, 3) + "," + sprite.Pixel(4, 3));
                    Require(sprite.Key == 13 && sprite.Pixel(5, 6) == 19 && sprite.Pixel(7, 6) == 7 && units.UnitMarker(0) == new ArtPoint(14, 8), "Apply publishes painted sprite, OK conversion and marker");
                    Require(((TextBlock)panel.Controls["images.pixel.feedback"]).Text!.Contains("sheet written", StringComparison.Ordinal), "Apply reports actual file publication");
                    var outputSheet = ClassicAssetSheet.Decode(File.ReadAllBytes(Path.Combine(home, "UNITS.BMP")), DistinctAssetPalette()); var cell = ClassicAssetLayout.Cell(ClassicAssetKind.Unit, 0);
                    Require(outputSheet.Pixel(cell.X + 5, cell.Y + 6) == 19 && outputSheet.Pixel(cell.X + 7, cell.Y + 6) == 7,
                        "written sprite retains normalized color 7 as opaque when the sampled key is 13");
                    Click("images.pixel.open");
                    picker.Next = Task.FromResult<ClassicAssetSelection?>(new("UNITS.BMP", new(DistinctAssetSheet(42).EncodeBmp()))); Click("images.pixel.import");
                    ((ComboBox)panel.Controls["images.pixel.import-cell"]).SelectedIndex = 2; Click("images.pixel.import-use");
                    Require(owner.Graphics.Identity == accepted.Identity, "single import changes only draft"); Click("images.pixel.cancel");
                    Click("images.pixel.open");
                    ((ComboBox)panel.Controls["images.pixel.tool"]).SelectedItem = ClassicPixelTool.Marker; Coordinates(31, 9); Click("images.pixel.paint");
                    var bulkSheet = DistinctAssetSheet(61); bulkSheet.Paint(ClassicAssetKind.Unit, 2, new(64, 48, 7, Enumerable.Repeat((byte)74, 64 * 48).ToArray()));
                    bulkSheet.PaintUnitMarker(0, 44, 14);
                    var priorFile = File.ReadAllBytes(Path.Combine(home, "UNITS.BMP"));
                    picker.Next = Task.FromResult<ClassicAssetSelection?>(new("UNITS.BMP", new(bulkSheet.EncodeBmp()))); Click("images.pixel.import");
                    ((ComboBox)panel.Controls["images.pixel.import-cell"]).SelectedIndex = 2; Click("images.pixel.import-all");
                    Require(panel.Controls["images.pixel.bulk-confirmation"].IsVisible && !panel.Controls["images.pixel.import-use"].IsEnabled, "nested bulk confirmation excludes single acceptance");
                    panel.Controls["images.pixel.bulk-confirm"].BringIntoView(); Dispatcher.UIThread.RunJobs();
                    Require(panel.Controls["images.pixel.bulk-confirm"].TranslatePoint(new(0, 0), scroll) is { Y: >= 0 and < 700 }, "small window reaches nested bulk confirmation");
                    scroll.Measure(new(720, 700)); scroll.Arrange(new(0, 0, 720, 700));
                    using (var bitmap = new RenderTargetBitmap(new(720, 700), new(96, 96))) { bitmap.Render(scroll); bitmap.Save(Path.Combine(root, "bulk-confirmation.png"), PngBitmapEncoderOptions.Default); }
                    Click("images.pixel.bulk-decline"); Require(owner.Graphics.Identity == accepted.Identity, "declined nested bulk retains live images and draft");
                    Click("images.pixel.import-all"); Click("images.pixel.bulk-confirm");
                    var acceptedRevision = owner.UnitAssetImporter!.Inspect(0)!.Request;
                    ((Button)panel.Controls["images.pixel.bulk-confirm"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Require(owner.UnitAssetImporter.Inspect(0)!.Request == acceptedRevision, "duplicate nested confirmation cannot republish");
                    var bulkAccepted = owner.Graphics!; var bulkUnits = bulkAccepted.Family("UNITS")!.OpenFamily();
                    Require(bulkUnits.Sprite(ClassicAssetKind.Unit, 0).Pixel(0, 0) == 61 && bulkUnits.Sprite(ClassicAssetKind.Unit, 2).Pixel(0, 0) == 74
                        && bulkUnits.UnitMarker(0) == new ArtPoint(14, 8), "nested bulk uses each live target and never imports marker rows");
                    Require(priorFile.SequenceEqual(File.ReadAllBytes(Path.Combine(home, "UNITS.BMP"))), "nested bulk publication writes no sheet file");
                    Require(AutomationProperties.GetName(panel.Controls["images.pixel.canvas"])!.Contains(initialized ? "80 by 50" : "64 by 48", StringComparison.Ordinal)
                        && AutomationProperties.GetName(panel.Controls["images.pixel.canvas"])!.Contains("marker 31,9", StringComparison.Ordinal), "nested bulk preserves original working extent and unsubmitted marker");
                    Click("images.pixel.undo"); Click("images.pixel.undo");
                    ((ComboBox)panel.Controls["images.pixel.tool"]).SelectedItem = ClassicPixelTool.Dots;
                    Paint(55, initialized ? 70 : 10, initialized ? 49 : 10); Click("images.pixel.apply");
                    var afterBulkPixel = owner.Graphics!.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 0);
                    Require(afterBulkPixel.Key == 61 && afterBulkPixel.Width == (initialized ? 80 : 64) && afterBulkPixel.Pixel(0, 0) == 61
                        && afterBulkPixel.Pixel(initialized ? 70 : 10, initialized ? 49 : 10) == 55, "pixel acceptance retains old extent and refreshed target instead of selected source cell");
                    Click("images.pixel.open");
                    picker.Next = Task.FromResult<ClassicAssetSelection?>(new("UNITS.BMP", new(DistinctAssetSheet(65).EncodeBmp()))); Click("images.pixel.import"); Click("images.pixel.import-all"); Click("images.pixel.bulk-confirm");
                    accepted = owner.Graphics!; Click("images.pixel.cancel");
                    Require(owner.Graphics.Identity == accepted.Identity && owner.Graphics.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 0).Pixel(0, 0) == 65,
                        "outer pixel Cancel retains accepted nested bulk images");
                    Click("images.pixel.open"); var pending = new TaskCompletionSource<ClassicAssetSelection?>(); picker.Next = pending.Task; Click("images.pixel.import");
                    Click("images.pixel.cancel"); Click("images.pixel.open"); pending.SetResult(new("UNITS.BMP", new(DistinctAssetSheet(55).EncodeBmp()))); Dispatcher.UIThread.RunJobs();
                    Require(picker.LastCancellation.IsCancellationRequested && !panel.Controls["images.pixel.import-use"].IsEffectivelyVisible, "late chooser cannot populate a reopened draft");
                    picker.Next = Task.FromResult<ClassicAssetSelection?>(new("UNITS.BMP", new(DistinctAssetSheet(88).EncodeBmp()))); Click("images.pixel.import"); Click("images.pixel.import-all");
                    var rules = owner.UnitRuleEditor!; var current = rules.Inspect()!;
                    Require(rules.Apply(new(UnitRuleEditKind.Rename, current.Revision, current.Session, Name: "Changed unit")).Receipt.Accepted, "advance parent revision while pixel draft is open");
                    Click("images.pixel.bulk-confirm"); Require(owner.Graphics.Identity == accepted.Identity
                        && ((TextBlock)panel.Controls["images.pixel.feedback"]).Text!.Contains("stale_target", StringComparison.Ordinal), "stale nested bulk confirmation cannot publish");
                    Click("images.pixel.import-cancel");
                    Click("images.pixel.apply"); Require(((TextBlock)panel.Controls["images.pixel.feedback"]).Text!.Contains("selection changed", StringComparison.Ordinal) && owner.Graphics.Identity == accepted.Identity,
                        "stale pixel acceptance cannot overwrite accepted graphics");
                    Click("images.pixel.cancel"); Click("images.close"); Click("images"); Click("images.pixel.open");
                    picker.Next = Task.FromResult<ClassicAssetSelection?>(new("UNITS.BMP", new(DistinctAssetSheet(42).EncodeBmp()))); Click("images.pixel.import"); Click("images.pixel.import-use"); Click("images.pixel.apply");
                    Require(owner.Graphics.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 0).Pixel(0, 0) == 42, "accepted single import reaches live graphics");
                    Click("images.pixel.open"); picker.Next = Task.FromResult<ClassicAssetSelection?>(new("UNITS.BMP", new(DistinctAssetSheet(88).EncodeBmp())));
                    Click("images.pixel.import"); Click("images.pixel.import-all"); var abandonedBulk = (Button)panel.Controls["images.pixel.bulk-confirm"];
                    accepted = owner.Graphics; Click("cancel"); abandonedBulk.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Require(owner.Graphics.Identity == accepted.Identity && owner.CanSave, "outer Cancel retains accepted pixels and releases Save");
                    window.Close(); Dispatcher.UIThread.RunJobs();
                    // Also initialize a non-unit sheet and retain the shared UNITS marker backing.
                    var (request, cancel) = OpenAssetRules(owner, RuleAssetParent.Advance);
                    var pixels = (IPixelAssetEditor)owner.RuleAssetImporter!; var selection = pixels.Inspect(request())!;
                    var opened = ((IPixelAssetPreviewSource)pixels).OpenPixels(selection); Require(opened.Receipt.Accepted, "non-unit preview initializes its selected family");
                    var d = opened.Draft!; d.SelectColor(19, ClassicPaintButtons.Left); d.Press(3, 4, ClassicPaintButtons.Left); d.Release();
                    var sp = d.Snapshot(); byte[] raw = new byte[sp.Width * sp.Height]; sp.CopyPixels(raw);
                    Require(pixels.Apply(new(selection.Request, opened.SourceSha256!, sp.Width, sp.Height, sp.Key, new(raw), opened.Palette, new(d.Marker.X, d.Marker.Y), true)).Exported == true,
                        "non-unit acceptance publishes and writes scoped ICONS"); d.Cancel(); cancel();
                    string exported = Path.Combine(root, "exported"); Directory.CreateDirectory(exported);
                    File.Copy(Path.Combine(home, "UNITS.BMP"), Path.Combine(exported, "UNITS.BMP"));
                    Directory.Delete(home, true);
                    // Existing captured backdrops make reopening independent of source files; failed output retains acceptance.
                    ClicklessBegin(owner.UnitRuleEditor!);
                    var unitPixels = (IPixelAssetEditor)owner.UnitAssetImporter!; selection = owner.UnitAssetImporter!.Inspect(0)!;
                    opened = ((IPixelAssetPreviewSource)unitPixels).OpenPixels(selection); Require(opened.Receipt.Accepted, "accepted pixel draft reopens after source deletion");
                    d = opened.Draft!; d.SelectColor(201, ClassicPaintButtons.Left); d.Press(1, 1, ClassicPaintButtons.Left); d.Release(); sp = d.Snapshot(); raw = new byte[sp.Width * sp.Height]; sp.CopyPixels(raw);
                    var failed = unitPixels.Apply(new(selection.Request, opened.SourceSha256!, sp.Width, sp.Height, sp.Key, new(raw), opened.Palette, new(d.Marker.X, d.Marker.Y), true));
                    Require(failed.Receipt.Accepted && failed.Exported == false, "failed sheet output retains accepted pixels"); d.Cancel();
                    var failedExport = ((IRuleAssetExporter)owner.UnitAssetImporter!).Export(new(owner.UnitAssetImporter.Inspect(0)!.Request, true));
                    Require(failedExport.Receipt.Accepted && failedExport.Exported == false, "separate sheet retry retains source-free fallback outcome");
                    current = owner.UnitRuleEditor!.Inspect()!; owner.UnitRuleEditor.Apply(new(UnitRuleEditKind.Cancel, current.Revision, current.Session));
                    var final = owner.Graphics!; byte[] image = Save(owner); owner.Dispose();
                    if (recording is not null)
                    {
                        byte[] capsule = recording.Capture(); var recorded = DesktopNativeReplayCodec.Decode(capsule);
                        Require(recorded.Document.Replay.Tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.PixelAsset), "native recorder captures accepted pixel commands");
                        string? replayed = null; DesktopNativeReplay.Replay(capsule, new string('a', 64), null, a => replayed = a.Identity);
                        Require(replayed == final.Identity && !Directory.Exists(home), "source-free replay reproduces pixels, palettes, markers and backdrops without output files");
                        PixelJournalTamper(initial, recorded.Document.Replay.Tape, final);
                    }
                    using var restored = native
                        ? DesktopScenarioResources.Load(image, saves, new(), null, null, CancellationToken.None, persistence, _ => throw new InvalidOperationException(), null)!
                        : DesktopSinglePlayerPersistence.Load(image, saves, new(), null, null, CancellationToken.None, null, null)!;
                    Require(restored.Graphics!.Identity == final.Identity && restored.UnitAssetImporter is IPixelAssetEditor, "fresh restored owner retains exact accepted graphics and pixel capability");
                    _ = Save(restored); Require(!Directory.Exists(home), "source-free resave never recreates source directories");
                    byte[] Save(SinglePlayerDesktopGame target)
                    { if (native) return persistence.Save(); Require(target.SaveNative() == CoreSaveStatus.Success, "ordinary pixel owner saves"); return File.ReadAllBytes(target.NativeSavePath!); }
                    void Coordinates(int px, int py) { ((NumericUpDown)panel.Controls["images.pixel.x"]).Value = px; ((NumericUpDown)panel.Controls["images.pixel.y"]).Value = py; }
                    void Paint(int c, int px, int py) { ((NumericUpDown)panel.Controls["images.pixel.color"]).Value = c; Click("images.pixel.left-color"); Coordinates(px, py); Click("images.pixel.paint"); }
                    void Click(string id) { Dispatcher.UIThread.RunJobs(); var b = (Button)panel.Controls[id]; Require(b.IsEffectivelyEnabled, "enabled control " + id); b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
                    void PixelJournalTamper(ClassicAssetArchive start, SinglePlayerReplayTape tape, ClassicAssetArchive end)
                    {
                        var hashes = tape.Frames.Select(f => f.Input switch
                        {
                            SinglePlayerReplayInput.PixelAsset { Result.Receipt.Accepted: true } p => p.PublishedSha256,
                            SinglePlayerReplayInput.UnitAssetImport { Result.Receipt.Accepted: true } u => u.PublishedSha256,
                            SinglePlayerReplayInput.RuleAssetImport { Result.Receipt.Accepted: true } r => r.PublishedSha256,
                            _ => null
                        }).Where(h => h is not null).Select(h => h!).ToArray();
                        DesktopGraphicsJournal.Validate(start, hashes, end.Identity, tape);
                        var frames = tape.Frames.ToArray(); int i = Array.FindIndex(frames, f => f.Input is SinglePlayerReplayInput.PixelAsset { Source.Succeeded: true });
                        var first = (SinglePlayerReplayInput.PixelAsset)frames[i].Input; var source = ClassicAssetArchiveCodec.Decode(first.Source!.Archive!.ToArray());
                        var forged = source.With(new(ClassicAssetFamily.Load(ClassicAssetKind.City, DistinctAssetSheet(88)), DistinctAssetPalette()));
                        frames[i] = frames[i] with { Input = first with { Source = new(true, new(ClassicAssetArchiveCodec.Encode(forged))) } };
                        try { DesktopGraphicsJournal.Validate(start, hashes, end.Identity, tape with { Frames = new(frames) }); }
                        catch (InvalidDataException) { Require(true, "journal rejects unrelated first-read graphics injection"); return; }
                        throw new InvalidOperationException("Forged pixel source accepted");
                    }
                }
                if (native) FoundationSuite.WithScenarioCreationOwner((game, _, _) => Run(game), home: home);
                else FoundationSuite.WithScenarioModeOwner(home, (game, _) => Run(game));
                void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks.Add($"pixels {native}/{initialized}: {message}"); }
            }
        static void ClicklessBegin(IUnitRuleEditor rules) { var view = rules.Inspect()!; rules.Apply(new(UnitRuleEditKind.Begin, view.Revision, view.Session)); }
    }
}
