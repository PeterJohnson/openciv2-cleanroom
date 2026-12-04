using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;

internal static partial class DesktopEditorChecks
{
    private static void AssetExportControls(string root, Dictionary<string, Control> controls, string prefix,
        Action<string> click, ClassicAssetKind kind, Func<string> identity, List<string> checks, Control capture)
    {
        string key = prefix + "export.", file = Path.Combine(root, ClassicAssetLayout.SheetName(kind) + ".BMP");
        using (var oversized = File.Create(file)) { oversized.SetLength(ClassicAssetImport.MaximumBytes + 1L); }
        bool rejected = false;
        try { _ = new DesktopAssetExportStorage().ReadAll(file); }
        catch (IOException) { rejected = true; }
        Require(rejected, "oversized export source is a recordable read failure before allocation");
        File.Delete(file);
        string before = identity();
        click(key + "begin");
        Require(controls[key + "confirmation"].IsVisible && !controls[prefix + "choose"].IsEnabled, "export confirmation excludes file selection");
        click(key + "cancel"); Require(!File.Exists(file) && identity() == before, "cancelled export leaves files and accepted images unchanged");
        click(key + "begin"); click(key + "confirm");
        Require(((TextBlock)controls[key + "feedback"]).Text!.Contains("failed", StringComparison.Ordinal) && identity() == before,
            "missing export sources report failure while retaining accepted images");
        File.WriteAllBytes(Path.Combine(root, "EDITORPT.GIF"), FoundationSuite.AssetInputGif());
        File.WriteAllBytes(file, AssetSheet(71).EncodeBmp());
        click(key + "begin");
        controls[key + "confirm"].BringIntoView(); Dispatcher.UIThread.RunJobs();
        if (capture is ScrollViewer scroll) scroll.Background = Brushes.White;
        using (var bitmap = new RenderTargetBitmap(new PixelSize(800, 700), new Vector(96, 96)))
        { bitmap.Render(capture); bitmap.Save(Path.Combine(root, "export-confirmation.png"), PngBitmapEncoderOptions.Default); }
        click(key + "confirm");
        var exported = ClassicAssetSheet.Decode(File.ReadAllBytes(file), ClassicAssetPalette.Create()); var cell = ClassicAssetLayout.Cell(kind, 0);
        Require(exported.Pixel(cell.X, cell.Y) == 42 && exported.Pixel(0, 0) == 71, "export writes accepted images and preserves outside sheet regions");
        Require(((TextBlock)controls[key + "feedback"]).Text!.StartsWith("BMP exported", StringComparison.Ordinal) && identity() == before,
            "successful export reports completion without replacing accepted resources");
        Require(!controls[key + "confirmation"].IsVisible && controls[prefix + "choose"].IsEnabled, "export releases picker controls");
        File.Delete(file);
        void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks.Add("asset export " + kind + ": " + message); }
    }
}
