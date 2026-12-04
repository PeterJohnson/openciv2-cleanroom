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
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using SkiaSharp;

internal static partial class DesktopEditorChecks
{
    private static void CityAssetControls(string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
        {
            string root = Path.GetFullPath(Path.Combine(output, "city-assets-" + native)); Directory.CreateDirectory(root);
            void Run(SinglePlayerGame game, SessionRuntime runtime)
            {
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable city image editing");
                var initial = new ClassicAssetArchive([new(ClassicAssetFamily.Load(ClassicAssetKind.City, AssetSheet(13)), ClassicAssetPalette.Create())]);
                using var content = new DesktopClassicGameplayContent(ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root).WithGraphics(initial));
                var picker = new RuleImagePicker(); int changed = 0, closed = 0;
                var view = new WorldEditorView(game.Editor, () => changed++, () => closed++, _ => { },
                    ruleAssetImporter: DesktopRuleAssetImporter.Bind(game, content), cityAssetPicker: picker);
                var window = new Window { Width = 800, Height = 700, Content = view, Background = Brushes.White };
                window.Show(); Dispatcher.UIThread.RunJobs(); view.Open(game.Player.OwnUnits().Records.First().Position);
                var controls = view.Controls; var scope = (ComboBox)controls["scope"];
                scope.SelectedIndex = ((IEnumerable<string>)scope.ItemsSource!).ToList().IndexOf("City graphics"); Dispatcher.UIThread.RunJobs();
                var modes = (ComboBox)controls["city-images.mode"];
                Require(modes.ItemCount == 3 && game.Editor.Status.Available, "standalone city groups require no rule draft");
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                var kinds = new[] { ClassicAssetKind.City, ClassicAssetKind.CityMiscellaneous, ClassicAssetKind.Flag };
                for (int i = 0; i < kinds.Length; i++)
                {
                    modes.SelectedIndex = i; Dispatcher.UIThread.RunJobs(); string previous = content.Resources.Graphics.Identity;
                    picker.Next = Task.FromResult<ClassicAssetSelection?>(RuleChosen(kinds[i])); Click("city-images.choose");
                    Require(picker.LastKind == kinds[i] && previous == content.Resources.Graphics.Identity, "city preview is inert and uses selected group");
                    var cells = (ComboBox)controls["city-images.cell"]; Require(cells.ItemCount == ClassicAssetLayout.Count(kinds[i]), "city preview offers every source cell");
                    cells.SelectedIndex = cells.ItemCount - 1; Dispatcher.UIThread.RunJobs();
                    Click("city-images.import-all"); Click("city-images.decline"); Require(previous == content.Resources.Graphics.Identity, "declined city replacement retains graphics");
                    Click("city-images.import-all"); Click("city-images.confirm");
                    Require(content.Resources.Graphics.Family("CITIES")!.OpenFamily().Sprite(kinds[i], 0).Pixel(0, 0) == 42,
                        "city confirmation publishes its whole image group");
                    Require(game.Editor.Status.Available && ((TextBlock)controls["city-images.feedback"]).Text!.Contains("Closing the editor"), "city import releases its hold and explains retained effects");
                }
                Require(changed == 3, "accepted city groups notify the host once each");
                Bytes(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
                Require(random == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(), "city browsing and import preserve both RNGs");
                string accepted = content.Resources.Graphics.Identity;
                picker.Next = Task.FromResult<ClassicAssetSelection?>(RuleChosen(ClassicAssetKind.Flag)); Click("city-images.choose");
                Click("city-images.import-all");
                var scroll = (ScrollViewer)view.Child!; scroll.Background = Brushes.White;
                scroll.Measure(new Size(800, 700)); scroll.Arrange(new Rect(0, 0, 800, 700)); scroll.UpdateLayout();
                controls["city-images.confirm"].BringIntoView(); Dispatcher.UIThread.RunJobs();
                Require(controls["city-images.confirm"].TranslatePoint(new Point(0, 0), scroll) is { Y: >= 0 and < 700 }, "city confirmation is reachable in the small editor viewport");
                using (var bitmap = new RenderTargetBitmap(new PixelSize(800, 700), new Vector(96, 96)))
                {
                    bitmap.Render(scroll);
                    using var encoded = new MemoryStream(); bitmap.Save(encoded, PngBitmapEncoderOptions.Default);
                    using var pixels = SKBitmap.Decode(encoded.ToArray());
                    Require(pixels.Pixels.Count(color => color.Alpha > 200 && color.Green > 150 && color.Red < 50 && color.Blue < 150) > 1000, "city capture contains the imported preview pixels");
                    File.WriteAllBytes(Path.Combine(root, "confirmation.png"), encoded.ToArray());
                }
                Click("city-images.decline");
                AssetExportControls(root, controls, "city-images.", Click, ClassicAssetKind.Flag, () => content.Resources.Graphics.Identity, checks, scroll);
                var pending = new TaskCompletionSource<ClassicAssetSelection?>(); picker.Next = pending.Task; Click("city-images.choose");
                scope.SelectedIndex = 0; Dispatcher.UIThread.RunJobs(); pending.SetResult(RuleChosen(ClassicAssetKind.Flag)); Dispatcher.UIThread.RunJobs();
                Require(picker.LastCancellation.IsCancellationRequested && !controls["city-images.draft"].IsVisible && accepted == content.Resources.Graphics.Identity,
                    "switching sections cancels a city picker and ignores its late result");
                Click("close"); Require(closed == 1 && accepted == content.Resources.Graphics.Identity, "closing the world editor retains accepted city graphics");
                window.Close(); Dispatcher.UIThread.RunJobs();
                void Click(string id)
                {
                    var button = (Button)controls[id]; Require(button.IsEffectivelyEnabled, "city control enabled: " + id);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
                }
                void Bytes(byte[] first, byte[] second) => Require(first.AsSpan().SequenceEqual(second), "city imports leave world bytes unchanged");
            }
            if (native) FoundationSuite.WithScenarioCreationOwner((game, runtime, _) => Run(game, runtime), home: root);
            else FoundationSuite.WithScenarioModeOwner(root, Run);
        }
        void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks.Add(message); }
    }
}
