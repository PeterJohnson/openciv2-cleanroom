using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

/// <summary>S03 graphical drafts and explicit editor access over the actual single-player owner.</summary>
internal static class DesktopEditorChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Directory.CreateDirectory(output);
        List<string> checks = [];
        FoundationSuite.WithOrdinaryOwner((game, runtime) =>
        {
            var settler = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
            RunCommand(new(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))])));
            var city = game.Player.OwnCities().Records.Single();
            // The generated fixture begins with one settler, consumed by actual founding.
            // Create a fresh test unit through U01 before opening the editor.
            var creation = new UnitCreation(runtime.World, runtime.Process, new(runtime.World, new(100000, 128)), new CreationEffects());
            _ = creation.Create(new(0), game.Player.Identity.Observer, city.Position);
            var unit = game.Player.OwnUnits().Records.First();
            var presentation = new SinglePlayerDesktopPresentation { Cursor = unit.Position };
            using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No file write in UI probe"), "", presentation);
            var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
            var window = new Window { Width = 1200, Height = 850, Content = view };
            int width = 1200, height = 850;
            window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate(); Layout();
            var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
            var open = view.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "single-player.editor");
            Click(open);
            Require(editor.IsVisible && editor.Inspection is null && !game.Editor.Status.Enabled, "explicit editor opens without enabling or revealing objects");
            ClickEditor("mode"); Snapshot("confirm.png");
            ClickEditor("decline");
            Require(!game.Editor.Status.Enabled && !game.Editor.Status.EverCheated, "cancelled confirmation preserves both mode flags");
            ClickEditor("mode"); ClickEditor("confirm");
            Require(game.Editor.Status.Enabled && game.Editor.Status.EverCheated, "accepted enable publishes mode and cheated history");
            var objects = (ComboBox)editor.Controls["object"];
            objects.SelectedIndex = editor.Inspection!.Units.ToList().FindIndex(u => u.Target.Slot == unit.Slot);
            Choose("Set damage");
            byte originalDamage = runtime.World.Entities.Units.At(unit.Slot).Damage;
            ((TextBox)editor.Controls["value"]).Text = "271";
            Snapshot("unit-draft.png");
            byte[] beforeLayout = NativeWorldRecordCodec.Encode(runtime.World);
            Resize(840, 640);
            Snapshot("unit-draft-small.png");
            var closePosition = editor.Controls["close"].TranslatePoint(new(0, 0), view)!.Value;
            Require(closePosition.X >= 0 && closePosition.X + editor.Controls["close"].Bounds.Width <= width
                && closePosition.Y >= 0 && closePosition.Y + editor.Controls["close"].Bounds.Height <= height,
                "small-window editor close control stays inside the viewport");
            Require(beforeLayout.AsSpan().SequenceEqual(NativeWorldRecordCodec.Encode(runtime.World)),
                "resizing and repainting the editor preserve the complete world");
            Resize(1200, 850);
            Require(runtime.World.Entities.Units.At(unit.Slot).Damage == originalDamage, "editing a draft has no game effect");
            ClickEditor("cancel-draft");
            Require(runtime.World.Entities.Units.At(unit.Slot).Damage == originalDamage, "Cancel draft does not commit");
            Choose("Set damage"); ((TextBox)editor.Controls["value"]).Text = "271"; ClickEditor("apply");
            Require(runtime.World.Entities.Units.At(unit.Slot).Damage == 15, "Apply uses low-byte damage through the real owner");
            Choose("Set damage"); ((TextBox)editor.Controls["value"]).Text = "bad"; ClickEditor("apply");
            Require(runtime.World.Entities.Units.At(unit.Slot).Damage == 15, "invalid numeric draft preserves committed damage");
            Choose("Set home city"); ((ComboBox)editor.Controls["source"]).SelectedIndex = 0; ClickEditor("apply");
            Require(runtime.World.Entities.Units.At(unit.Slot).Home is null, "No home explicitly clears the previous home city");
            Choose("Set home city"); ((ComboBox)editor.Controls["source"]).SelectedIndex = 1; ClickEditor("apply");
            Require(runtime.World.Entities.Units.At(unit.Slot).Home == city.Slot, "home chooser assigns an actual owned city");
            Choose("Toggle veteran"); ClickEditor("apply");
            Require(runtime.World.Entities.Units.At(unit.Slot).Flags.Veteran, "veteran Apply affects the selected unit");
            Snapshot("unit-applied.png");
            ClickEditor("close");
            presentation.Cursor = city.Position;
            Click(open);
            objects.SelectedIndex = editor.Inspection!.Units.Count;
            Choose("Set shield stock"); ((TextBox)editor.Controls["value"]).Text = "31"; ClickEditor("apply");
            Require(runtime.World.Entities.Cities.At(city.Slot).ShieldBox == 31, "city shield draft commits through its mutation owner");
            Choose("Toggle objective"); ClickEditor("apply");
            Require(runtime.World.Entities.Cities.At(city.Slot).Flags.Objective, "city objective updates without normal gameplay effects");
            Choose("Set city size"); ((TextBox)editor.Controls["value"]).Text = "9";
            Snapshot("city-draft.png"); ClickEditor("close");
            Require(runtime.World.Entities.Cities.At(city.Slot).Size != 9, "closing editor discards an unaccepted city draft");
            Click(open); objects.SelectedIndex = editor.Inspection!.Units.Count;
            Choose("Set shield stock"); ((TextBox)editor.Controls["value"]).Text = "72";
            var oldOwner = runtime.World.Entities.Cities.At(city.Slot).Owner;
            runtime.World.Entities.Cities.At(city.Slot).Owner = new(2);
            ClickEditor("apply");
            Require(runtime.World.Entities.Cities.At(city.Slot).ShieldBox == 31, "owner change rejects a stale graphical selection");
            runtime.World.Entities.Cities.At(city.Slot).Owner = oldOwner;
            ClickEditor("reload"); ClickEditor("mode");
            Require(!game.Editor.Status.Enabled && game.Editor.Status.EverCheated && editor.Inspection is null,
                "disabling clears editor observations while retaining cheated history");
            ClickEditor("close"); view.Activate(); Layout();
            Require(owner.CanSaveNative == false && game.CanCaptureNativeOwner, "ordinary owner remains natively capturable without an editor binding");
            Snapshot("closed.png");
            window.Close();

            void Require(bool condition, string label)
            {
                if (!condition) { throw new InvalidOperationException(label); }
                checks.Add(label);
            }
            void RunCommand(CommandRequest request)
            {
                var result = game.Player.Submit(request);
                for (int i = 0; i < 100000 && !result.Status.Terminal(); ++i)
                {
                    if (result.Interaction is { } ask)
                    {
                        int reply = ask.Spec.TextInput?.SubmitChoice ?? ask.Spec.DefaultChoice ?? ask.Spec.Choices[0];
                        if (ask.Spec.TextInput is { } text) { game.Player.Reply(ask.Id, reply, text.InitialText); }
                        else { game.Player.Reply(ask.Id, reply); }
                    }
                    game.AdvanceOne();
                    result = game.Player.Result(result.Correlation.Command)!;
                }
                if (result.Status != CommandStatus.Completed) { throw new InvalidOperationException("Fixture command: " + result.Code); }
            }
            void Choose(string label)
            {
                var choices = (ComboBox)editor.Controls["operation"];
                choices.SelectedIndex = choices.Items.Cast<string>().ToList().IndexOf(label);
                if (choices.SelectedIndex < 0) { throw new InvalidOperationException("Missing editor option: " + label); }
            }
            void ClickEditor(string id) => Click((Button)editor.Controls[id]);
            void Click(Button button)
            {
                if (!button.IsEffectivelyEnabled || !button.IsEffectivelyVisible) { throw new InvalidOperationException("Unavailable button: " + button.Content); }
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs(); Layout();
            }
            void Layout() { view.Measure(new(width, height)); view.Arrange(new(0, 0, width, height)); }
            void Resize(int nextWidth, int nextHeight)
            {
                width = nextWidth; height = nextHeight; window.Width = width; window.Height = height;
                // Native configure events need the platform loop, not just queued layout jobs.
                for (int i = 0; i < 20; ++i)
                {
                    using var stop = new CancellationTokenSource(50);
                    Dispatcher.UIThread.MainLoop(stop.Token);
                    if (Math.Abs(window.ClientSize.Width - width) < 1 && Math.Abs(window.ClientSize.Height - height) < 1) { break; }
                }
                if (Math.Abs(window.ClientSize.Width - width) >= 1 || Math.Abs(window.ClientSize.Height - height) >= 1)
                { throw new InvalidOperationException("Native window resize did not settle"); }
                Layout();
            }
            void Snapshot(string name)
            {
                view.InvalidateMeasure(); view.InvalidateArrange(); Layout(); Dispatcher.UIThread.RunJobs();
                using var bitmap = new RenderTargetBitmap(new(width, height), new(96, 96));
                bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
            }
        });
        File.WriteAllText(Path.Combine(output, "desktop-editor.json"), JsonSerializer.Serialize(new { passed = true, checks }));
        File.WriteAllText(Path.Combine(output, "desktop-editor.identity.json"),
            ApplicationIdentity.Read(typeof(DesktopEditorChecks).Assembly, typeof(FoundationSuite).Assembly));
    }
    private sealed class CreationEffects : IUnitCreationEffects
    {
        public void RevealSurroundings(int slot, bool allowContact) { }
        public void Notice(UnitCreationNotice notice) { }
        public void SynchronizeCreation() { }
    }
}
