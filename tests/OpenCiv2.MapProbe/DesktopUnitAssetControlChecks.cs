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
    private static void UnitAssetControls(string output, List<string> checks)
    {
        AssetPickerBounds(checks);
        foreach (bool native in new[] { false, true })
        {
            string root = Path.GetFullPath(Path.Combine(output, "unit-asset-controls-" + native)); Directory.CreateDirectory(root);
            void Run(SinglePlayerGame game, SessionRuntime runtime)
            {
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable asset controls");
                uint[] palette = ClassicAssetPalette.Create(); palette[202] = 0x123456;
                var initial = new ClassicAssetArchive([new(ClassicAssetFamily.Load(ClassicAssetKind.Unit, AssetSheet(13)), palette)]);
                using var content = new DesktopClassicGameplayContent(ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root).WithGraphics(initial));
                var rules = DesktopUnitRuleEditor.Bind(game, content); var assets = DesktopUnitAssetImporter.Bind(game, content)!;
                var picker = new AssetPicker();
                var panel = new UnitRuleEditorPanel(rules, () => { }, assetPort: assets, assetPicker: picker);
                var scroll = new ScrollViewer { Content = panel, Background = Brushes.White };
                var window = new Window { Width = 680, Height = 600, Content = scroll }; window.Show(); Dispatcher.UIThread.RunJobs();
                panel.Load(); panel.Refresh(true); Click("begin");
                ((TextBox)panel.Controls["name"]).Text = "New image unit";
                Dispatcher.UIThread.RunJobs();
                Require(!panel.Controls["images"].IsEnabled, "unstaged names cannot open image import"); Click("rename"); Click("images");
                Require(!panel.Controls["unit"].IsEffectivelyEnabled && !panel.Controls["finish"].IsEnabled, "image child holds parent controls");
                Require(((TextBlock)panel.Controls["images.state"]).Text!.Contains("New image unit", StringComparison.Ordinal), "image child uses staged unit name");
                var random = runtime.GameplayRandom.Capture(); var view = assets.Inspect(0)!;
                var source = (IUnitAssetPreviewSource)assets;
                var chosen = Chosen();
                var preview = source.Preview(view, chosen);
                Require(preview.Receipt.Accepted && preview.Import!.Palette[202] == 0x123456 && preview.Import.Preview.Pixel(0, 0) == 42,
                    "preview uses current reserved colors and imported source pixels");
                var imageControl = new AssetPreviewControl(); imageControl.Show(preview.Import);
                imageControl.Measure(new(256, 192)); imageControl.Arrange(new(0, 0, 256, 192));
                using (var rendered = new RenderTargetBitmap(new(256, 192), new(96, 96)))
                {
                    rendered.Render(imageControl); using var encoded = new MemoryStream(); rendered.Save(encoded, PngBitmapEncoderOptions.Default);
                    using var decoded = SkiaSharp.SKBitmap.Decode(encoded.ToArray());
                    Require(decoded.GetPixel(1, 1) == new SkiaSharp.SKColor(0x21, 0xd7, 0x59)
                        && decoded.GetPixel(5, 1) == SkiaSharp.SKColors.White && decoded.GetPixel(9, 1) == SkiaSharp.SKColors.White
                        && decoded.GetPixel(13, 1) == new SkiaSharp.SKColor(0x12, 0x34, 0x56), "preview renders imported and reserved colors with normalized transparency");
                }
                preview.Import!.Cancel();
                Select(new("wrong.bmp", chosen.Bytes));
                Require(!panel.Controls["images.draft"].IsVisible && Feedback().Contains("supported indexed", StringComparison.Ordinal), "invalid filename is rejected without publication");
                Select(new("UNITS.BMP", new([1, 2])));
                Require(!panel.Controls["images.draft"].IsVisible, "malformed image does not create a draft");
                picker.Next = Task.FromResult<ClassicAssetSelection?>(null); Click("images.choose");
                Select(chosen);
                Require(content.Resources.Graphics.Identity == initial.Identity && assets.Inspect(0) == view && runtime.GameplayRandom.Capture() == random,
                    "selection and preview leave accepted graphics, revision and RNG unchanged");
                var cells = (ComboBox)panel.Controls["images.cell"];
                Require(cells.ItemCount == 63 && cells.SelectedIndex == 0, "picker offers all 63 cells and starts at zero");
                cells.SelectedIndex = 62; Dispatcher.UIThread.RunJobs();
                Require(AutomationProperties.GetName(panel.Controls["images.preview"]) == "Preview of unit image 63", "extra unit cell can be previewed");
                Click("images.import-all");
                Require(panel.Controls["images.confirmation"].IsVisible && !panel.Controls["images.choose"].IsEnabled, "import all requires a separate confirmation");
                Click("images.decline"); Require(content.Resources.Graphics.Identity == initial.Identity, "declining confirmation retains accepted graphics");
                Click("images.import-all"); Click("images.confirm");
                var imported = content.Resources.Graphics;
                Require(imported.Identity != initial.Identity && imported.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 0).Pixel(0, 0) == 42
                    && imported.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 62).Pixel(0, 0) == 55, "confirmed import replaces the family independently of selected preview cell");
                Require(rules.Inspect()!.Open && !game.CanSaveContinuation && !panel.Controls["images.draft"].IsVisible, "publication clears the picker but retains parent exclusion");
                Select(chosen); Click("images.discard"); Require(content.Resources.Graphics.Identity == imported.Identity, "discarding a later selection retains accepted import");
                Select(chosen); var current = rules.Inspect()!;
                rules.Apply(new(UnitRuleEditKind.Rename, current.Revision, current.Session, Name: "Changed unit"));
                Require(source.Preview(view, chosen).Receipt.Code == "stale_editor", "stale preview is rejected");
                Click("images.import-all"); Click("images.confirm");
                Require(Feedback().Contains("Close and reopen", StringComparison.Ordinal) && content.Resources.Graphics.Identity == imported.Identity, "stale confirmation cannot replace accepted images");
                Click("images.close"); Click("images");
                Require(((TextBlock)panel.Controls["images.state"]).Text!.Contains("Changed unit", StringComparison.Ordinal), "reopening refreshes parent identity");
                var pending = new TaskCompletionSource<ClassicAssetSelection?>(); picker.Next = pending.Task; Click("images.choose");
                Click("images.close"); Click("images"); pending.SetResult(chosen); Dispatcher.UIThread.RunJobs();
                Require(picker.LastCancellation.IsCancellationRequested && !panel.Controls["images.draft"].IsVisible && Feedback() == "", "late chooser completion cannot alter a reopened child");
                Select(chosen); Click("images.import-all");
                panel.Controls["images.confirm"].BringIntoView(); Dispatcher.UIThread.RunJobs();
                Require(panel.Controls["images.confirm"].TranslatePoint(new(0, 0), scroll) is { Y: >= 0 and < 600 }, "small window reaches confirmation");
                using (var bitmap = new RenderTargetBitmap(new(680, 600), new(96, 96)))
                { bitmap.Render(scroll); bitmap.Save(Path.Combine(root, "confirmation.png"), PngBitmapEncoderOptions.Default); }
                Click("images.decline"); panel.Controls["images.preview"].BringIntoView(); Dispatcher.UIThread.RunJobs();
                using (var bitmap = new RenderTargetBitmap(new(680, 600), new(96, 96)))
                { bitmap.Render(scroll); bitmap.Save(Path.Combine(root, "preview.png"), PngBitmapEncoderOptions.Default); }
                Select(new("UNITS.BMP", new(AssetSheet(88).EncodeBmp())));
                AssetExportControls(root, panel.Controls, "images.", Click, ClassicAssetKind.Unit, () => content.Resources.Graphics.Identity, checks, scroll);
                Click("cancel"); Require(content.Resources.Graphics.Identity == imported.Identity && game.Editor.Status.Available, "parent Cancel retains accepted images and releases gameplay");
                Click("begin"); Click("images");
                pending = new(); picker.Next = pending.Task; Click("images.choose"); Click("cancel");
                pending.SetResult(chosen); Dispatcher.UIThread.RunJobs();
                Require(picker.LastCancellation.IsCancellationRequested && !panel.Controls["images.draft"].IsVisible && game.Editor.Status.Available, "parent cancellation abandons pending chooser");
                Click("begin"); Click("images"); pending = new(); picker.Next = pending.Task; Click("images.choose");
                window.Close(); Dispatcher.UIThread.RunJobs(); pending.SetResult(chosen); Dispatcher.UIThread.RunJobs();
                Require(picker.LastCancellation.IsCancellationRequested && !panel.Controls["images.draft"].IsVisible, "detachment abandons pending chooser"); panel.Cancel();

                void Select(ClassicAssetSelection image) { picker.Next = Task.FromResult<ClassicAssetSelection?>(image); Click("images.choose"); }
                string Feedback() => ((TextBlock)panel.Controls["images.feedback"]).Text ?? "";
                void Click(string id)
                {
                    Dispatcher.UIThread.RunJobs(); var button = (Button)panel.Controls[id];
                    if (!button.IsEffectivelyEnabled) { throw new InvalidOperationException("Disabled asset control: " + id); }
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
                }
                void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } checks.Add("asset UI " + native + ": " + message); }
            }
            if (native) { FoundationSuite.WithScenarioCreationOwner((game, runtime, _) => Run(game, runtime), home: root); }
            else { FoundationSuite.WithScenarioModeOwner(root, Run); }
        }
        static ClassicAssetSelection Chosen()
        {
            byte[] pixels = Enumerable.Repeat((byte)42, 640 * 480).ToArray();
            var first = ClassicAssetLayout.Cell(ClassicAssetKind.Unit, 0);
            pixels[first.Y * 640 + first.X + 1] = 7; pixels[first.Y * 640 + first.X + 2] = 9; pixels[first.Y * 640 + first.X + 3] = 202;
            var cell = ClassicAssetLayout.Cell(ClassicAssetKind.Unit, 62);
            for (int y = cell.Y; y < cell.Y + cell.Height; ++y) { pixels.AsSpan(y * 640 + cell.X, cell.Width).Fill(55); }
            uint[] colors = ClassicAssetPalette.Create(); colors[42] = 0x21d759; colors[55] = 0xa125d7;
            return new("chosen\\UNITS.BMP", new(new ClassicAssetSheet(pixels, colors).EncodeBmp()));
        }
    }
    private static void AssetPickerBounds(List<string> checks)
    {
        byte[] bytes = [1, 2, 3];
        using var stream = new MemoryStream(bytes);
        var captured = AvaloniaAssetPicker.CaptureAsync(stream, "chosen.bmp\\UNITS.GIF", CancellationToken.None).GetAwaiter().GetResult();
        bytes[0] = 9;
        if (captured.Bytes[0] != 1 || captured.Path != "chosen.bmp\\UNITS.GIF" || !stream.CanRead)
        { throw new InvalidOperationException("Chooser input is not owned or lost its full path"); }
        using var big = new MemoryStream(new byte[ClassicAssetImport.MaximumBytes + 1]);
        Reject(() => AvaloniaAssetPicker.CaptureAsync(big, "UNITS.BMP", CancellationToken.None).GetAwaiter().GetResult());
        if (big.Position != 0) { throw new InvalidOperationException("Oversized seekable input was read"); }
        using var unseekable = new AssetNonseekableStream(big);
        Reject(() => AvaloniaAssetPicker.CaptureAsync(unseekable, "UNITS.BMP", CancellationToken.None).GetAwaiter().GetResult());
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        try { _ = AvaloniaAssetPicker.CaptureAsync(stream, "UNITS.BMP", cancelled.Token).GetAwaiter().GetResult(); throw new InvalidOperationException("Cancelled chooser was captured"); }
        catch (OperationCanceledException) { }
        checks.Add("asset chooser owns full-path bytes and bounds seekable/nonseekable reads before admission");
        static void Reject(Action action) { try { action(); } catch (InvalidDataException) { return; } throw new InvalidOperationException("Oversized chooser input accepted"); }
    }
    private sealed class AssetPicker : IClassicAssetPicker
    {
        public Task<ClassicAssetSelection?> Next = Task.FromResult<ClassicAssetSelection?>(null);
        public CancellationToken LastCancellation;
        public Task<ClassicAssetSelection?> PickAsync(ClassicAssetKind kind, CancellationToken cancellation)
        { if (kind != ClassicAssetKind.Unit) { throw new InvalidOperationException(); } LastCancellation = cancellation; return Next; }
    }
    private sealed class AssetNonseekableStream(Stream input) : Stream
    {
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => input.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => input.ReadAsync(buffer, cancellationToken);
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
