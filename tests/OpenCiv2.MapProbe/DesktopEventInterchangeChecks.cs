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
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // S03 event authoring / S02 Turn, Text, ChangeMoney, JustOnce / F06 scenario export.
    // Independent original-program execution is recorded separately from this fixture.
    private static void EventInterchangeExport(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        string home = Path.GetFullPath(Path.Combine(output, "event-interchange"));
        Directory.CreateDirectory(home);
        string scenario = Path.Combine(home, "INTEROP.SCN");
        FoundationSuite.WithScenarioModeOwner(home, (game, runtime) =>
        {
            runtime.World.Globals.Turn = 12;
            var presentation = new SinglePlayerDesktopPresentation();
            using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation);
            var port = DesktopEventEditor.Bind(game);
            var view = new SinglePlayerView(owner, presentation, painter, false, eventEditor: port,
                chooseScenarioPath: () => Task.FromResult<string?>(scenario),
                exportScenario: path => game.ExportScenario(path, new ClassicStorage(home)))
            { Background = Brushes.White };
            var window = new Window { Width = 1100, Height = 950, Content = view };
            window.Show(); Dispatcher.UIThread.RunJobs();
            var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
            editor.Open(presentation.Cursor);
            Click((Button)editor.Controls["mode"]); Click((Button)editor.Controls["confirm"]);
            ((ComboBox)editor.Controls["scope"]).SelectedIndex = 8; Dispatcher.UIThread.RunJobs();
            var panel = view.GetLogicalDescendants().OfType<EventEditorPanel>().Single();
            Require(runtime.World.Events.Collection.Count == 0, "fixture starts with no events");
            Press("begin"); Select("trigger-kind", 2); Press("add-trigger"); Set("turn", "-1"); Press("apply");
            Select("action-kind", 0); Press("add-action");
            Set("text", "OpenCiv2 interchange: one-time 23 gold grant."); Press("apply");
            Select("action-kind", 3); Press("add-action");
            Select("receiver", game.Player.Identity.Observer.Value + 1); Set("amount", "23"); Press("apply");
            Select("action-kind", 6); Press("add-action"); Press("apply");
            var entry = runtime.World.Events.Collection.At(0);
            Require(entry.Values.MoneyReceiverCiv == game.Player.Identity.Observer.Value && entry.Values.MoneyAmount == 23,
                "actual recipient and reward forms applied");
            Require(entry.Values.Actions.JustOnce && !entry.Values.Actions.Consumed, "new one-time event is unconsumed");
            Press("finish");
            Require(!port.Inspect()!.Open && File.Exists(Path.Combine(home, "EVENTS.TXT")), "actual Finish exports events");
            view.Measure(new(1100, 950)); view.Arrange(new(0, 0, 1100, 950)); Dispatcher.UIThread.RunJobs();
            using (var bitmap = new RenderTargetBitmap(new(1100, 950), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(home, "event-export.png"), PngBitmapEncoderOptions.Default); }
            ((ComboBox)editor.Controls["scope"]).SelectedIndex = 3; Dispatcher.UIThread.RunJobs();
            Click((Button)editor.Controls["export-scenario"]);
            Require(File.Exists(scenario), "actual scenario export control writes matching world");
            var saved = ClassicFiles.DecodeStoredSave(File.ReadAllBytes(scenario));
            Require(saved.Events is null && saved.Globals.Turn == 12, "scenario will select separate exported events");
            Require(!runtime.World.Events.Collection.At(0).Values.Actions.Consumed, "export does not execute the authored event");
            window.Close(); checks.Add("event-interchange-export-controls");

            void Press(string name) => Click((Button)panel.Controls[name]);
            void Select(string name, int index) { ((ComboBox)panel.Controls[name]).SelectedIndex = index; Dispatcher.UIThread.RunJobs(); }
            void Set(string name, string value) { ((TextBox)panel.Controls[name]).Text = value; Dispatcher.UIThread.RunJobs(); }
        });
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        static void Click(Button button)
        {
            Require(button.IsEffectivelyEnabled, "enabled control: " + button.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        }
    }
}
