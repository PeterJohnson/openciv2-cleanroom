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
internal static partial class DesktopEditorChecks
{
    private static void TerrainEditing(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool ordinary in new[] { false, true }) FoundationSuite.WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var point = FoundationSuite.EditorTerrainPoint(runtime);
            var presentation = new SinglePlayerDesktopPresentation();
            using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation);
            var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
            var window = new Window { Width = 1050, Height = 1050, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(point);
            ((ComboBox)editor.Controls["scope"]).SelectedIndex = 4;
            var railroad = (CheckBox)editor.Controls["terrain.railroad"];
            var airbase = (CheckBox)editor.Controls["terrain.airbase"];
            byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            railroad.IsChecked = true; airbase.IsChecked = true;
            for (int i = 0; i < 3; ++i) view.Tick(false);
            Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "terrain drafts and redraws are pure");
            Click("cancel"); Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "terrain draft cancel is pure");
            railroad.IsChecked = true; airbase.IsChecked = true;
            Click("apply"); var tile = runtime.World.Map.TileAt(point);
            Require(tile.Features.HasFlag(MapFeatures.Railroad | MapFeatures.Road) && tile.Airbase, "feature Apply joins real terrain mutation");
            var state = game.Editor.InspectTerrain(point)!;
            game.Editor.ApplyTerrain(new(TerrainWorldEditKind.Features, state.Revision, point, state.OriginalTerrain, 0));
            Click("apply"); Require(!runtime.World.Map.TileAt(point).Features.HasFlag(MapFeatures.Railroad), "stale feature draft rejects");
            Require(((TextBlock)editor.Controls["terrain.feedback"]).Text!.Contains("Reload", StringComparison.Ordinal), "stale terrain draft feedback");
            Click("reload"); Click("repeat"); Require(runtime.World.Map.TileAt(point).Airbase, "repeat retains last applied feature choices");
            Click("prepare"); var accepted = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            railroad.IsChecked = false; Click("cancel"); Require(accepted.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "cancel retains accepted terrain preparation");
            ((ComboBox)editor.Controls["terrain.terrain"]).SelectedIndex = 10; Click("replace");
            Require(runtime.World.Map.TileAt(point).Ocean && runtime.World.Map.TileAt(point).Airbase, "full terrain conversion retains features");
            Require(!editor.Controls["terrain.apply"].IsEffectivelyEnabled, "ocean offers full terrain replacement instead of features");
            ((ComboBox)editor.Controls["terrain.terrain"]).SelectedIndex = 2; Click("replace");
            Require(!runtime.World.Map.TileAt(point).Ocean && editor.Controls["terrain.apply"].IsEffectivelyEnabled, "land conversion reopens feature editing");
            view.Measure(new(1050, 1050)); view.Arrange(new(0, 0, 1050, 1050)); Dispatcher.UIThread.RunJobs();
            using (var bitmap = new RenderTargetBitmap(new(1050, 1050), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, $"terrain-editor-{ordinary}.png"), PngBitmapEncoderOptions.Default); }
            ((Button)editor.Controls["close"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); editor.Open(point);
            Click("repeat"); Require(runtime.World.Map.TileAt(point).Airbase, "repeat survives closing and reopening the editor within its owner");
            window.Close(); checks.Add("terrain-editor-" + ordinary);
            void Click(string id) { var button = (Button)editor.Controls["terrain." + id]; Require(button.IsEffectivelyEnabled, "enabled terrain control: " + id); button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
        });
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
