using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void EventEditing(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        string home = Path.GetFullPath(Path.Combine(output, "events-home")); Directory.CreateDirectory(home);
        File.WriteAllText(Path.Combine(home, "CITY.TXT"), "@Romans\r\nRome\r\nAntium\r\n");
        byte[] prior = "; keep preamble\r\n@BEGINEVENTS\r\nold\r\n@ENDEVENTS\r\ntrailer"u8.ToArray();
        File.WriteAllBytes(Path.Combine(home, "EVENTS.TXT"), prior);
        FoundationSuite.WithScenarioModeOwner(home, (game, runtime) =>
        {
            var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation);
            var port = DesktopEventEditor.Bind(game);
            var view = new SinglePlayerView(owner, presentation, painter, false, eventEditor: port) { Background = Brushes.White };
            var window = new Window { Width = 1100, Height = 950, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(presentation.Cursor);
            ClickControl((Button)editor.Controls["mode"]); ClickControl((Button)editor.Controls["confirm"]);
            ((ComboBox)editor.Controls["scope"]).SelectedIndex = 8; Dispatcher.UIThread.RunJobs();
            var panel = view.GetLogicalDescendants().OfType<EventEditorPanel>().Single();
            Require(port.KnownCityName("rome") && !port.KnownCityName("Rom") && !port.KnownCityName("Unknown"), "CITY uses full trimmed lines, not prefix/live-city lookup: " + port.Inspect()!.Files);
            int original = runtime.World.Events.Collection.Count; string cwd = Directory.GetCurrentDirectory();
            Click("begin"); Require(!game.Editor.Status.Available && !editor.Controls["scope"].IsEnabled, "event session holds gameplay and scope switching");
            Require(!DesktopMenuInput.Require(view, "single-player.save").IsEnabled, "save command disabled during event session");
            Select("trigger-kind", 2); Click("add-trigger"); Set("turn", "19"); Click("discard");
            Require(runtime.World.Events.Collection.Count == original, "cancelled unsubmitted trigger does not change events");
            // All nine trigger forms submit real drafts, with unknown-city acceptance explicit.
            for (int kind = 0; kind < 9; ++kind)
            {
                Select("trigger-kind", kind); Click("add-trigger");
                Click("draft-help");
                Require(!string.IsNullOrWhiteSpace(((TextBlock)panel.Controls["help"]).Text), $"trigger {kind} help");
                if (kind == 2)
                {
                    Set("turn", "not a turn"); Click("apply");
                    Require(panel.Controls["apply"].IsVisible && runtime.World.Events.Collection.Count == original + kind, "invalid turn retains draft");
                    Set("turn", "-1");
                }
                if (kind == 1)
                {
                    Set("city", "Unknown"); Click("apply"); Require(runtime.World.Events.Collection.Count == original + kind, "unknown city rejected until confirmed");
                    Check("city-unknown", true);
                }
                Click("apply"); Require(runtime.World.Events.Collection.Count == original + kind + 1, "trigger form applied: " + kind);
            }
            Select("events", 4); Require(!panel.Controls["add-action"].IsEnabled, "negotiation disables action additions");
            Select("events", 7); Require(!panel.Controls["add-action"].IsEnabled, "no schism disables action additions");
            Select("events", 5); Require(!panel.Controls["add-action"].IsEnabled, "scenario loaded rejects text additions");
            Select("action-kind", 4); Require(panel.Controls["add-action"].IsEnabled, "scenario loaded offers wave action");
            Capture("events-triggers.png");
            Click("cancel"); Require(runtime.World.Events.Collection.Count == original && File.ReadAllBytes(Path.Combine(home, "EVENTS.TXT")).AsSpan().SequenceEqual(prior), "whole-session cancellation retains old file");
            Click("begin"); Select("trigger-kind", 2); Click("add-trigger"); Set("turn", "-1"); Click("apply");
            var entry = runtime.World.Events.Collection.At(original);
            for (int kind = 0; kind < 12; ++kind)
            {
                Select("action-kind", kind); Click("add-action");
                Click("draft-help");
                Require(!string.IsNullOrWhiteSpace(((TextBlock)panel.Controls["help"]).Text), $"action {kind} help");
                if (kind == 0)
                {
                    var storage = port.Inspect()!;
                    Require(storage.Limits is not null && ((TextBlock)panel.Controls["state"]).Text!.Contains("text units", StringComparison.Ordinal), "storage budget displayed");
                    ((TextBox)panel.Controls["text"]).Text = new string('a', storage.Limits!.TextUnits + 1);
                    ((Button)panel.Controls["apply"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Require(((TextBlock)panel.Controls["feedback"]).Text!.Contains("storage limit", StringComparison.Ordinal)
                        && port.Inspect()!.TextUnits == storage.TextUnits && panel.Controls["apply"].IsVisible, "oversize text retains draft and accepted storage");
                    Set("text", "First\n\nAfter hole");
                }
                if (kind == 1)
                {
                    Set("destination", "4,6");
                    Click("destination-pick");
                    Require(!panel.Controls["pick-use"].IsEnabled && !panel.Controls["apply"].IsEffectivelyVisible, "map owns the draft until accepted or cancelled");
                    Click("pick-cancel");
                    Require(((TextBox)panel.Controls["destination"]).Text == "4,6", "cancel preserves typed destination");
                }
                if (kind == 2) { Set("home", "Rome"); Set("locations", string.Join(";", Enumerable.Range(0, 10).Select(i => i + "," + i))); }
                if (kind == 3) { Set("amount", "999999"); }
                if (kind == 4) { Set("wave", "alert"); }
                Click("apply"); Require(port.Inspect()!.Events.Single(e => e.Identity == entry.Identity).Actions.Any(a => a.Kind == (EventActionKind)kind), "action form accepted: " + kind);
                Require(!panel.Controls["apply"].IsVisible, "action draft closed after acceptance: " + kind);
            }
            Require(entry.Values.CreateLocationCount == 9 && entry.Values.CreateLocations[9].X == 9, "creation form retains tenth pair and count nine");
            var applied = port.Inspect()!;
            Require(applied.Events.Single(e => e.Identity == entry.Identity).Actions.Select(a => (int)a.Kind).SequenceEqual(Enumerable.Range(0, 12))
                && applied.TextUnits > 0, "all twelve actions retain execution order and consume storage");
            Require(entry.Strings[4].Value == "First" && !entry.Strings[5].Present && entry.Strings[6].Value == "After hole", "multiline form retains a post-hole line");
            Select("actions", 2); Click("edit-action");
            Capture("events-create-draft.png");
            window.Width = 800; window.Height = 600; Dispatcher.UIThread.RunJobs();
            view.Measure(new(800, 600)); view.Arrange(new(0, 0, 800, 600)); Dispatcher.UIThread.RunJobs();
            editor.EditorScroll.ScrollToEnd(); Dispatcher.UIThread.RunJobs();
            Capture("events-create-small.png", 800, 600);
            var applyPoint = panel.Controls["apply"].TranslatePoint(new(0, 0), view);
            Require(applyPoint is { Y: >= 0 and < 560 }, "compact creation form can scroll to Apply");
            window.Width = 1100; window.Height = 950; editor.EditorScroll.Offset = default; Dispatcher.UIThread.RunJobs();
            Click("discard");
            Select("actions", 3); Click("edit-action"); Set("amount", "17"); Click("discard"); Require(entry.Values.MoneyAmount == 30000, "discarded action edit retains accepted clamp");
            Click("edit-action"); Set("amount", "17");
            var current = port.Inspect()!;
            port.Apply(new(EventWorldEditKind.EditAction, current.Revision, current.Session, entry.Identity, Action: new EventActionEdit.ChangeMoney(-3, 23)));
            Click("apply"); Require(entry.Values.MoneyAmount == 23 && ((TextBlock)panel.Controls["feedback"]).Text!.Contains("changed", StringComparison.Ordinal), "stale desktop draft cannot overwrite a newer edit");
            Click("reload");
            Click("finish"); Require(port.Inspect()!.Open && ((TextBlock)panel.Controls["feedback"]).Text!.Contains("limited", StringComparison.Ordinal), "first Finish reports clamping without file output");
            Capture("events-clamp.png"); Click("finish");
            Require(!port.Inspect()!.Open && Directory.GetCurrentDirectory() == cwd, "Finish releases session without changing cwd");
            Require(File.ReadAllBytes(Path.Combine(home, "EVENTS.BAK")).AsSpan().SequenceEqual(prior), "native export retains exact backup");
            string written = File.ReadAllText(Path.Combine(home, "EVENTS.TXT")); Require(written.Contains("CHANGE MONEY", StringComparison.Ordinal) || written.Contains("CHANGEMONEY", StringComparison.Ordinal), "accepted graph is exported");
            Require(written.StartsWith("; keep preamble", StringComparison.Ordinal) && written.EndsWith("trailer", StringComparison.Ordinal), "export preserves preamble/trailer");
            Click("begin"); Select("events", original); Click("delete-trigger"); Click("discard"); Require(runtime.World.Events.Collection.Find(entry.Identity) is not null, "deletion confirmation can be discarded");
            Click("delete-trigger"); Click("apply"); Require(runtime.World.Events.Collection.Find(entry.Identity) is null, "confirmed deletion applies");
            ClickControl((Button)editor.Controls["close"]); Require(ReferenceEquals(entry, runtime.World.Events.Collection.Find(entry.Identity)), "closing editor cancels whole event session");
            editor.Open(presentation.Cursor); SelectScope(); Click("begin"); Select("events", original); Select("actions", 0); Click("edit-action"); Set("text", "世界"); Click("apply"); Click("finish");
            Require(!port.Inspect()!.Open && ((TextBlock)panel.Controls["feedback"]).Text!.Contains("could not", StringComparison.Ordinal), "classic encoding failure is visible and ends session");
            Require(entry.Strings[4].Value == "世界", "failed classic export retains native text edit"); Capture("events-output-failure.png");
            window.Close(); checks.Add("events-desktop-forms-files-cancel-failure");
            void SelectScope() { ((ComboBox)editor.Controls["scope"]).SelectedIndex = 8; Dispatcher.UIThread.RunJobs(); }
            void Click(string id) => ClickControl((Button)panel.Controls[id]);
            void Select(string id, int index) { ((ComboBox)panel.Controls[id]).SelectedIndex = index; Dispatcher.UIThread.RunJobs(); }
            void Set(string id, string value) { ((TextBox)panel.Controls[id]).Text = value; Dispatcher.UIThread.RunJobs(); }
            void Check(string id, bool value) { ((CheckBox)panel.Controls[id]).IsChecked = value; Dispatcher.UIThread.RunJobs(); }
            void Capture(string name, int width = 1100, int height = 950)
            {
                view.Measure(new(width, height)); view.Arrange(new(0, 0, width, height)); Dispatcher.UIThread.RunJobs();
                using var bitmap = new RenderTargetBitmap(new(width, height), new(96, 96)); bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
            }
        });
        FoundationSuite.WithScenarioCreationOwner((game, runtime, _) =>
        {
            var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation);
            var port = game.EventEditor(new(_ => true, new EventUiStorage()));
            var view = new SinglePlayerView(owner, presentation, painter, false, eventEditor: port);
            var window = new Window { Width = 1100, Height = 950, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(presentation.Cursor);
            ((ComboBox)editor.Controls["scope"]).SelectedIndex = 8; Dispatcher.UIThread.RunJobs();
            var panel = view.GetLogicalDescendants().OfType<EventEditorPanel>().Single();
            void Click(string id) => ClickControl((Button)panel.Controls[id]);
            Click("begin"); ((ComboBox)panel.Controls["trigger-kind"]).SelectedIndex = 8; Click("add-trigger"); Click("apply");
            ((ComboBox)panel.Controls["action-kind"]).SelectedIndex = 3; Click("add-action"); Click("apply");
            var entry = runtime.World.Events.Collection.At(runtime.World.Events.Collection.Count - 1);
            Require(entry.Values.MoneyReceiverCiv == -4, "received-technology owner defaults to trigger receiver");
            ((ComboBox)panel.Controls["action-kind"]).SelectedIndex = 13; Click("add-action"); Click("apply");
            var sound = port.Inspect()!.Audio[0]; Require(entry.Strings[34].Value == sound.Path, "native sound path bypasses classic filename normalization");
            ((ComboBox)panel.Controls["actions"]).SelectedIndex = 1; Click("edit-action"); Require(((ComboBox)panel.Controls["sound"]).SelectedIndex == 0, "native sound selection survives inspection");
            Click("discard"); Click("cancel"); window.Close(); checks.Add("events-desktop-native-audio-receiver");
        });
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        static void ClickControl(Button button)
        {
            Require(button.IsEffectivelyEnabled, "enabled control: " + button.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        }
    }
    private sealed class EventUiStorage : IBackupFileStorage
    {
        public byte[]? ReadAll(string path) => null;
        public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes) { }
    }
}
