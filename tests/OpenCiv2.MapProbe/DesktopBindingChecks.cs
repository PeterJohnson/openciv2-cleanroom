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
using OpenCiv2.App.Map;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

/// <summary>Architecture/N04 privacy: real Avalonia controls over actual runtime leases.
/// The authored host deliberately supplies no N04 scheduler, startup or persistence claim.</summary>
internal static class DesktopBindingChecks
{
    private sealed class Host : IDesktopGame
    {
        internal readonly SessionRuntime Runtime = new(new(), new(971));
        internal readonly Dictionary<int, ParticipantId> Seats = [];
        public IPlayerClient? Player { get; set; }
        public bool Ready => true;
        public bool Busy => Runtime.HasPendingCommands;
        public bool Stopped => false;
        public bool CanSave => false;
        public GameRuleIdentity RuleIdentity { get; } = new("test", "test", "test", "1", false, "", "", "", "");
        public string ModeName => "Hotseat";
        public string SavePath => "";
        public int ScenarioScriptCount => 0;
        public bool ScenarioScriptsEnabled => false;
        internal IDesktopAutomation? Automation;
        public bool AdvanceOne() => Runtime.AdvanceOne();
        public bool RetireCommand(CommandId command) => Runtime.RetireCommand(command);
        public CoreSaveStatus Save() => throw new InvalidOperationException();
        public void NotifyExecutionBoundary() { }
        public void MarkInstalled() { }
        public IDesktopAutomation? AttachAutomation(SessionPanel panel, Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? fallback) => Automation;
        public void Dispose() => Runtime.Dispose();
        internal Host()
        {
            Runtime.RegisterCommand(new(new(1, "private.prompt", "Private decision", AccessClass.Player, new([]), new([])),
                (_, _, _) => new(), _ => new Decision()));
            Runtime.BeginClientSession(new(17, 23));
            var world = Runtime.World;
            world.Globals.Multiplayer = GameMode.Hotseat;
            world.Map.Allocate(new(16, 10));
            for (int i = 0; i < world.Map.Geometry.Area; ++i)
            {
                int civ = world.Map.Geometry.Coordinates(i).X < 8 ? 1 : 2;
                world.Map.Tiles[i] = new() { Terrain = Terrain.Grassland, RevealedTo = CivilizationSet.Only(civ) };
            }
            world.Entities.Cities.SetEnd(2);
            world.Entities.Units.SetEnd(2);
            for (int civ = 1; civ <= 2; ++civ)
            {
                var point = new MapPoint(civ == 1 ? 2 : 12, 2);
                world.Entities.Cities.Storage[civ - 1] = new()
                {
                    Token = new((uint)(100 + civ)),
                    Owner = new((byte)civ),
                    Name = "Seat " + civ + " secret city",
                    Size = 3,
                    Position = point
                };
                world.Entities.Units.Storage[civ - 1] = new() { Token = new((uint)(200 + civ)), Owner = new((byte)civ), Position = point };
                world.Map.TileAt(point).Features = MapFeatures.CitySite | MapFeatures.Unit;
                world.Map.TileAt(point).Owner = (byte)civ;
                Seats.Add(civ, Runtime.AddParticipant(new((byte)civ)));
            }
            Runtime.Publish();
            Player = Runtime.Bind(Seats[1], ControllerKind.Frontend);
        }
    }
    private sealed class TaskAdapter(string detail) : IDesktopAutomation
    {
        public int Ticks;
        public DesktopAutomationState State => new("Running", detail);
        public void Start() { }
        public void TogglePause() { }
        public void Cancel() { }
        public void Tick() => ++Ticks;
        public bool Retains(CommandId command) => false;
        public void Dispose() { }
    }
    private sealed class Decision : IContinuation
    {
        private bool started;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (started) { return new(input.Kind == OperationInputKind.Cancel ? CommandStatus.Cancelled : CommandStatus.Completed); }
            started = true;
            return new(CommandStatus.AwaitingInteraction, Interaction: new("Private prompt for seat " + context.Actor.Civilization.Value,
                null, null, new([1]), Cancellable: true)
            { Options = new([new(1, "Private choice")]), TextInput = new("Private text", "Secret initial text", 40, 1) });
        }
        public void Dispose() { }
    }

    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Directory.CreateDirectory(output);
        using var host = new Host();
        using var painter = new MapPainter(atlas, fonts);
        var presentation = new SinglePlayerDesktopPresentation();
        var view = new SinglePlayerView(host, presentation, painter, pinnedFonts: false) { Background = Brushes.White };
        var window = new Window { Width = 1200, Height = 850, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        view.Measure(new(1200, 850)); view.Arrange(new(0, 0, 1200, 850));
        var console = Find<TextBox>(view, "single-player.command");
        var city = view.GetLogicalDescendants().OfType<CityManagementView>().Single();
        var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
        var map = view.GetLogicalDescendants().OfType<MapControl>().Single();
        CheckCityTerrainScaling(map);
        var rows = new List<object>();
        for (int outgoing = 1; outgoing <= 2; ++outgoing)
        {
            int incoming = outgoing == 1 ? 2 : 1;
            string secret = "Seat " + outgoing + " secret";
            var workControl = DesktopMenuInput.Require(view, "single-player.work." + LocalPlayCommands.WorkJobs[0].Id);
            var task = new TaskAdapter(secret + " task detail");
            host.Automation = task;
            Require(ReferenceEquals(task, view.AttachAutomation(null)), "task attached through owner");
            Require(view.Snapshot().Contains(secret + " city", StringComparison.Ordinal), "bound owner's city visible");
            using (var bitmap = new RenderTargetBitmap(new(1200, 850), new(96, 96)))
            {
                bitmap.Render(view);
                bitmap.Save(Path.Combine(output, "seat-" + outgoing + ".png"), PngBitmapEncoderOptions.Default);
            }
            Require(map.LastDraw is not null, "outgoing map was rendered before concealment");
            console.Text = "private.prom";
            Click(Find<Button>(view, "single-player.console.complete"));
            Require(console.Text == "private.prompt", "descriptor completion is scoped to the bound controller");
            Click(Find<Button>(view, "single-player.submit"));
            view.Tick(resume: false);
            Require(dialog.Model?.Spec.Prompt == "Private prompt for seat " + outgoing, "private decision visible");
            var staleDialog = dialog.Model!.Identity;
            var staleChoice = dialog.Choices[1];
            dialog.TextEditor.Text = secret + " text";
            var body = (StackPanel)dialog.Cancel.Parent!;
            var tools = body.Children.OfType<Expander>().Single(e => e.Content == dialog.ReplyInput);
            Require(body.Children.Last() == tools && !tools.IsExpanded, "reply console follows all actions and opens collapsed");
            tools.IsExpanded = true;
            dialog.ReplyInput!.Text = secret + " reply";
            Click(dialog.Cancel);
            view.Tick(resume: false);
            Require(dialog.Model is null && dialog.ReplyInput.Text == "" && !tools.IsExpanded, "withdrawn reply console cleared");
            console.Text = secret + " console draft";
            Click(Find<Button>(view, "single-player.console.previous"));
            Require(console.Text == "private.prompt", "previous retrieves the submitted command");
            Click(Find<Button>(view, "single-player.console.next"));
            Require(console.Text == secret + " console draft", "next restores the current private draft");
            var target = new CityTarget(new((ushort)(outgoing - 1)), new((uint)(100 + outgoing)));
            presentation.SelectedCity = target;
            presentation.PendingCity = target;
            presentation.PendingShip = outgoing;
            presentation.ParadropUnit = new((ushort)(outgoing - 1));
            presentation.SelectedUnit = new(new((ushort)(outgoing - 1)), new((uint)(200 + outgoing)));
            presentation.CityOpen = presentation.CityDirty = true;
            city.Show(Report(target, outgoing, secret), true, true, secret + " feedback", null);
            var name = (TextBox)city.Controls["name"];
            name.Text = secret + " rename draft";
            var staleRename = (Button)city.Controls["rename"];
            var old = host.Player!;
            Throws(() => view.BindPlayer());
            host.Player = null;
            var strip = Find<TextBlock>(view, "single-player.turn-message");
            strip.Text = secret + " city recommendation";
            ToolTip.SetTip(strip, strip.Text);
            ToolTip.SetTip(workControl, secret + " terrain work reason");
            Throws(() => view.Conceal()); // Hiding is not revocation.
            host.Runtime.PrepareHotseatHandoff(old.Identity.Participant);
            Throws(() => view.Conceal()); // Detachment is distinct from authority revocation.
            Require(ReferenceEquals(task, view.DetachAutomation()), "host receives the retained task adapter");
            int ticks = task.Ticks;
            view.Conceal();
            view.Tick(resume: false);
            Require(task.Ticks == ticks, "detached outgoing task is not ticked");
            Require(map.Scene is null && map.LastDraw is null && map.LastChangedDraw is null && map.FirstDraw is null, "map and retained receipts cleared");
            Require(dialog.Model is null && dialog.Choices.Count == 0 && dialog.Prompt == "" && dialog.Target == "", "dialog caches cleared");
            Require(dialog.TextEditor.Text == "" && dialog.ReplyInput.Text == "", "private input fields cleared");
            Require(AutomationProperties.GetName(dialog.TextEditor) == "Text reply", "private input accessibility label cleared");
            Require(!city.IsVisible && city.Controls.Count == 1 && name.Text == "", "city controls and draft cleared");
            Require(string.IsNullOrEmpty(strip.Text) && ToolTip.GetTip(strip) is null && !ToolTip.GetIsOpen(strip),
                "private turn result and tooltip cleared");
            Require(ToolTip.GetTip(workControl) is null && !ToolTip.GetIsOpen(workControl), "private work tooltip cleared");
            Require(console.Text == "" && !console.IsUndoEnabled && !name.IsUndoEnabled && !dialog.TextEditor.IsUndoEnabled, "undo cannot restore private drafts");
            Require(!view.Snapshot().Contains(secret, StringComparison.Ordinal), "concealed observation excludes outgoing information");
            Require(!Text(view).Contains(secret, StringComparison.Ordinal), "detached visual content excludes outgoing information");
            Require(presentation.Capture() == new SinglePlayerDesktopState(default, null, null, null, null, false, null, false, false), "private host view state cleared");
            using (var concealed = new RenderTargetBitmap(new(1200, 850), new(96, 96)))
            {
                concealed.Render(view);
                concealed.Save(Path.Combine(output, "concealed-" + outgoing + ".png"), PngBitmapEncoderOptions.Default);
            }
            Require(map.LastDraw is null, "concealed render cannot redraw the outgoing map");
            host.Player = host.Runtime.Bind(host.Seats[incoming], ControllerKind.Frontend);
            view.BindPlayer();
            Click(staleRename);
            Click(staleChoice);
            Require(!host.Runtime.HasPendingCommands, "detached controls cannot act as the incoming player");
            Require(!view.Snapshot().Contains(secret + " city", StringComparison.Ordinal), "incoming view cannot see outgoing city");
            Require(view.Snapshot().Contains("Seat " + incoming + " secret city", StringComparison.Ordinal), "incoming observer receives its own city");
            Click(Find<Button>(view, "single-player.console.previous"));
            Click(Find<Button>(view, "single-player.console.next"));
            Require(console.Text == "", "incoming console cannot retrieve the outgoing history or draft");
            rows.Add(new { outgoing, incoming, concealed = true, staleInteraction = staleDialog.Interaction.Value });
        }
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "desktop-bindings.json"), JsonSerializer.Serialize(new { passed = true, handoffs = rows }));
        File.WriteAllText(Path.Combine(output, "desktop-bindings.identity.json"), ApplicationIdentity.Read(typeof(DesktopBindingChecks).Assembly));
        window.Close();
    }

    private static void CheckCityTerrainScaling(MapControl map)
    {
        var city = map.Scene!.Map.Cities[0].Position;
        var size = new Size(320, 200);
        double zoom = MapCamera.Initial.Zoom;
        var camera = new MapCamera(size.Width / 2 - city.X * MapCamera.HalfWidth * zoom,
            size.Height / 2 - city.Y * MapCamera.HalfHeight * zoom, zoom);
        foreach (double scale in new[] { 1, 1.25, 1.5, 2 })
        {
            using var terrain = map.CityTerrain(camera, size, scale);
            using var displayed = new RenderTargetBitmap(terrain.PixelSize, new(96 * scale, 96 * scale));
            using (var context = displayed.CreateDrawingContext())
            {
                context.DrawImage(terrain, new Rect(size));
            }
            Require(Pixels(terrain).SequenceEqual(Pixels(displayed)),
                $"the labor map displays the full terrain capture at {scale}x without shifting the city");
        }

        static SkiaSharp.SKColor[] Pixels(Bitmap image)
        {
            using var encoded = new MemoryStream();
            image.Save(encoded, PngBitmapEncoderOptions.Default);
            using var bitmap = SkiaSharp.SKBitmap.Decode(encoded.ToArray());
            return bitmap.Pixels;
        }
    }

    private static CityManagementReport Report(CityTarget city, int owner, string text) => new(city, new((byte)owner), text,
        new(2, 2), 3, 4, false, false, false, new(6, 6, 20, 6, 6, 3, 0, 0, 4, 0, 0, 2, 2, 0),
        new(50, 50, 0, 100), new(1, 0, 0, new([0, 0, 0])), new(1, "Production", 3, 40, 13, false, false, false),
        new([]), new([]), new([]), new([]), new([]), new([]), new([]));
    private static T Find<T>(Control root, string id) where T : Control => root.GetLogicalDescendants().OfType<T>()
        .Single(control => AutomationProperties.GetAutomationId(control) == id);
    private static string Text(Control root) => string.Join('\n', root.GetLogicalDescendants().OfType<TextBlock>().Select(c => c.Text))
        + string.Join('\n', root.GetLogicalDescendants().OfType<TextBox>().Select(c => c.Text));
    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }
    private static void Throws(Action action)
    {
        try { action(); } catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("Expected binding barrier rejection");
    }
}
