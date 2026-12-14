using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media.Imaging;

namespace OpenCiv2.App;

internal sealed partial class WorldEditorView
{
    private static (string Icon, int Pointer) Tool(string? name) => name switch
    {
        "Terrain and features" or "Terrain rules" => ("resource/civ2.exe/14/2", 508),
        "Technologies and research" or "Technology rules" => ("resource/civ2.exe/14/4", 509),
        "Civilizations and turn" or "Tribe rules" => ("crop/file/editorpt/463,447,32,32", 507),
        "City graphics" => ("crop/file/editorpt/331,447,32,32", 510),
        "Human control and map view" => ("crop/file/editorpt/430,447,32,32", 500),
        "Create units" => ("crop/file/editorpt/364,447,32,32", 507),
        "Destroy units or civilization" => ("crop/file/editorpt/298,447,32,32", 505),
        "Cosmic rules" or "Scenario parameters" => ("resource/civ2.exe/14/1", 509),
        _ => ("crop/file/editorpt/133,447,32,32", 509)
    };

    internal static Control ToolLabel(RuleIconSource icons, string? name) =>
        RuleIconControl.WithSymbol(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center },
            icons.Artwork(Tool(name).Icon), name ?? "Editor", 18);

    private void DecorateTools(RuleIconSource icons)
    {
        scope.ItemTemplate = new FuncDataTemplate<string>((name, _) => ToolLabel(icons, name));

        // Only the editor action owns this cursor. Map targeting and text entry
        // continue to use their own pointers. The arrow tip is at the top left.
        Cursor? pointer = null;
        void ClearPointer()
        {
            if (pointer is null)
            { return; }
            apply.ClearValue(CursorProperty);
            pointer.Dispose();
            pointer = null;
        }
        apply.PointerExited += (_, _) => ClearPointer();
        apply.DetachedFromVisualTree += (_, _) => ClearPointer();
        scope.SelectionChanged += (_, _) => ClearPointer();
        apply.PointerEntered += (_, _) =>
        {
            ClearPointer();
            var scale = TopLevel.GetTopLevel(apply)?.RenderScaling ?? 1;
            int size = (int)Math.Round(32 * scale);
            if (size is < 16 or > 128 || icons.Artwork($"resource/civ2.exe/12/{Tool(scope.SelectedItem as string).Pointer}") is not { } image)
            { return; }
            try
            {
                using var original = RuleIconControl.BitmapFor(image);
                using var bitmap = original.CreateScaledBitmap(new(size, size), BitmapInterpolationMode.HighQuality);
                int tip = (int)Math.Round(scale);
                pointer = new Cursor(bitmap, new PixelPoint(tip, tip));
                apply.Cursor = pointer;
            }
            catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException)
            { ClearPointer(); }
        };
    }
}
