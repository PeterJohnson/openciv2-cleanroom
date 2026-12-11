using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopSinglePlayerFileChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Directory.CreateDirectory(output);
        string root = Path.Combine(Path.GetTempPath(), "oc2-single-file-" + Guid.NewGuid().ToString("N"));
        string source = Path.Combine(root, "content"), storage = Path.Combine(root, "storage");
        Directory.CreateDirectory(source); Directory.CreateDirectory(storage);
        try
        {
            NativeContentFiles(storage);
            FoundationSuite.WithOrdinaryOwner((game, _) =>
            {
                var resources = ClassicGameplayResources.Capture(new(source), new(source, source, source), "GAME", new(), source, source);
                ScenarioResources(resources);
                var selected = game.Player.OwnUnits().Records[0];
                var view = new SinglePlayerDesktopState(new(10, 11), null, null, null, 3, true,
                    new(selected.Slot, selected.Token), false, true);
                var saved = new DesktopSinglePlayerSave(game.CaptureNativeOwner(), view, resources, false, OwnedList<byte>.Empty);
                byte[] image = DesktopSinglePlayerSaveCodec.Encode(saved);
                var decoded = DesktopSinglePlayerSaveCodec.Decode(image);
                Require(image.AsSpan().SequenceEqual(DesktopSinglePlayerSaveCodec.Encode(decoded)), "canonical owned round trip");
                var faults = new FaultStorage();
                foreach (int failure in new[] { 1, 2, 3 })
                {
                    faults.Failure = failure;
                    Require(DesktopSinglePlayerPersistence.Write(saved, "test", faults) == CoreSaveStatus.Output, "replacement failure reported");
                }
                Require(faults.Opens == 3 && faults.Closes == 2, "replacement closes its opened handles");
                Reject(() => DesktopSinglePlayerPersistence.Write(saved with { PlayerTask = new(new byte[DesktopSinglePlayerSaveCodec.MaximumTaskBytes + 1]) }, "test", faults));
                Require(faults.Opens == 3, "invalid image rejected before replacement");
                Malformed(image);
                Directory.Delete(source, true);
                var presentation = new SinglePlayerDesktopPresentation();
                using var owner = DesktopSinglePlayerPersistence.Load(image, storage, presentation, null, null, CancellationToken.None, null, null)!;
                Require(owner.Ready && owner.CanSaveNative && owner.CanSave, "native candidate restores human input");
                Require(owner.Player.Identity == game.Player.Identity && owner.Player.ObserveSinglePlayer() == game.Player.ObserveSinglePlayer(), "restored player observation");
                Require(presentation.Capture() == view, "desktop inputs restored");
                Require(owner.Save() == CoreSaveStatus.Success, "native resave");
                var again = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
                Require(NativeSinglePlayerOwnerStateCodec.Encode(again.Engine).SequenceEqual(NativeSinglePlayerOwnerStateCodec.Encode(saved.Engine)), "native saving has no engine effects");
                Require(again.View == view && again.PlayerTask.Count == 0, "native resave inputs");
                Require(Directory.GetFiles(storage).All(p => Path.GetExtension(p) == ".oc2save"), "no F06 intermediary");
                using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
                try { DesktopSinglePlayerPersistence.Load(image, storage, new(), null, null, cancelled.Token, null, null); throw new Exception("Cancelled load ran"); }
                catch (OperationCanceledException) { }
                Require(game.Ready, "failed candidate leaves source live");
            });
            Directory.CreateDirectory(source);
            var rateResources = ClassicGameplayResources.Capture(new(source), new(source, source, source), "GAME", new(), source, source);
            Directory.Delete(source, true);
            foreach (var kind in new[] { OpenCiv2.Contracts.ControlWorldEditKind.SetHuman, OpenCiv2.Contracts.ControlWorldEditKind.CivilizationView, OpenCiv2.Contracts.ControlWorldEditKind.NoHuman })
                FoundationSuite.WithDesktopUnitCreation(true, false, (game, runtime, point) =>
                {
                    Require(game.Editor.Apply(new(OpenCiv2.Contracts.WorldEditKind.ToggleMode, 1)).Accepted, "control file enables editor");
                    var control = game.Editor.InspectControl()!;
                    OpenCiv2.Contracts.CivilizationSlot? selected = kind == OpenCiv2.Contracts.ControlWorldEditKind.CivilizationView ? new(0)
                        : kind == OpenCiv2.Contracts.ControlWorldEditKind.SetHuman
                        ? control.Civilizations.First(c => c.Alive && c.Slot.Value != 0 && c.Slot != game.Player.Identity.Observer).Slot : null;
                    Require(game.Editor.ApplyControl(new(kind, control.Revision, selected)).Accepted, "control file accepts selected control");
                    Require(game.Editor.ApplyControl(new(OpenCiv2.Contracts.ControlWorldEditKind.RevealAll, game.Editor.InspectControl()!.Revision)).Accepted,
                        "control file enables authorized reveal");
                    var engine = game.CaptureNativeOwner();
                    var view = new SinglePlayerDesktopPresentation { Cursor = point }.Capture();
                    var saved = new DesktopSinglePlayerSave(engine, view, rateResources, false, OwnedList<byte>.Empty);
                    string path = Path.Combine(storage, $"control-{kind}.oc2save");
                    Require(DesktopSinglePlayerPersistence.Write(saved, path, new ClassicStorage(storage)) == CoreSaveStatus.Success, "changed control writes a native desktop file");
                    var presentation = new SinglePlayerDesktopPresentation();
                    using var owner = DesktopSinglePlayerPersistence.Load(File.ReadAllBytes(path), storage, presentation, null, null, CancellationToken.None, null, null)!;
                    using var painter = new MapPainter(atlas, fonts);
                    var screen = new SinglePlayerView(owner, presentation, painter, pinnedFonts: false); screen.AttachAutomation(null);
                    var map = screen.GetLogicalDescendants().OfType<OpenCiv2.App.Map.MapControl>().Single();
                    Require(owner.Player.Identity == game.Player.Identity && presentation.Cursor == point
                        && map.Scene!.Map.Tiles.All(t => t.Terrain is not null), "control file reattaches the saved player, cursor and revealed map");
                    Require(owner.CanSaveNative && owner.Save() == CoreSaveStatus.Success, "changed control resaves through the native primary path");
                    var copy = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
                    Require(NativeSinglePlayerOwnerStateCodec.Encode(copy.Engine).SequenceEqual(NativeSinglePlayerOwnerStateCodec.Encode(engine)),
                        "control file attachment and resave preserve the engine and accepted input");
                    if (kind == OpenCiv2.Contracts.ControlWorldEditKind.NoHuman)
                    {
                        for (int i = 0; i < 8 && owner.Game.NeedsInput; ++i) { screen.Tick(); }
                        Require(!owner.Game.NeedsInput, "restored No Human resumes through the ordinary desktop pump");
                    }
                });
            foreach (int boundary in new[] { 0, 1, 3, 5, 7 })
                foreach (bool accepted in new[] { false, true })
                    FoundationSuite.WithSinglePlayerRateDialog(boundary, accepted, engine =>
                    {
                        var view = new SinglePlayerDesktopPresentation().Capture();
                        var saved = new DesktopSinglePlayerSave(engine, view, rateResources, false, OwnedList<byte>.Empty);
                        string path = Path.Combine(storage, $"rates-{boundary}-{accepted}.oc2save");
                        Require(DesktopSinglePlayerPersistence.Write(saved, path, new ClassicStorage(storage)) == CoreSaveStatus.Success,
                            "pending rate edit writes without a task archive");
                        var presentation = new SinglePlayerDesktopPresentation();
                        using var owner = DesktopSinglePlayerPersistence.Load(File.ReadAllBytes(path), storage, presentation, null, null, CancellationToken.None, null, null)
                            ?? throw new Exception("Expected pending rate candidate");
                        Require(owner.Ready && owner.CanSaveNative, "pending rate decision admits native resave");
                        Require(owner.Save() == CoreSaveStatus.Success, "pending rate resaves through native primary path");
                        var copy = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
                        Require(NativeSinglePlayerOwnerStateCodec.Encode(copy.Engine).AsSpan().SequenceEqual(NativeSinglePlayerOwnerStateCodec.Encode(engine)),
                            "rate file resave preserves engine and accepted input");
                        using var painter = new MapPainter(atlas, fonts);
                        var screen = new SinglePlayerView(owner, presentation, painter, pinnedFonts: false, cancelLoad: () => { });
                        screen.AttachAutomation(null);
                        var window = new Window { Width = 900, Height = 650, Content = screen };
                        window.Show(); Dispatcher.UIThread.RunJobs();
                        if (accepted) Require(owner.AdvanceOne(), "accepted rate choice resumes once");
                        screen.Tick(resume: false);
                        screen.Measure(new(900, 650)); screen.Arrange(new(0, 0, 900, 650)); Dispatcher.UIThread.RunJobs();
                        var dialog = screen.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(dialog.IsVisible && dialog.Cancel.IsEnabled, "restored rate prompt exposes desktop controls");
                        if (!accepted && boundary is 0 or 5)
                        {
                            using var bitmap = new RenderTargetBitmap(new(900, 650), new(96, 96));
                            bitmap.Render(screen); bitmap.Save(Path.Combine(output, $"rates-{boundary}.png"), PngBitmapEncoderOptions.Default);
                        }
                        dialog.Cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Require(owner.AdvanceOne(), "restored rate cancellation completes");
                        Require(owner.Player.Result(engine.PendingPlayerCommand!.Value)!.Status == OpenCiv2.Contracts.CommandStatus.Cancelled,
                            "desktop cancellation discards the restored draft");
                        window.Close();
                    });
            for (int boundary = 0; boundary < 4; ++boundary)
                FoundationSuite.WithUnitCreationFileCheckpoint(boundary, engine =>
                {
                    var saved = new DesktopSinglePlayerSave(engine, new SinglePlayerDesktopPresentation().Capture(), rateResources, false, OwnedList<byte>.Empty);
                    string path = Path.Combine(storage, $"creation-{boundary}.oc2save");
                    Require(DesktopSinglePlayerPersistence.Write(saved, path, new ClassicStorage(storage)) == CoreSaveStatus.Success, "unit creation native file write");
                    var presentation = new SinglePlayerDesktopPresentation();
                    using var owner = DesktopSinglePlayerPersistence.Load(File.ReadAllBytes(path), storage, presentation, null, null, CancellationToken.None, null, null)
                        ?? throw new Exception("Expected pending unit creation candidate");
                    Require(owner.CanSaveNative && owner.Save() == CoreSaveStatus.Success, "unit creation native resave before execution");
                    var copy = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
                    Require(NativeSinglePlayerOwnerStateCodec.Encode(copy.Engine).AsSpan().SequenceEqual(NativeSinglePlayerOwnerStateCodec.Encode(engine)),
                        "unit creation file preserves queued and accepted inputs exactly");
                    using var painter = new MapPainter(atlas, fonts);
                    var screen = new SinglePlayerView(owner, presentation, painter, pinnedFonts: false, cancelLoad: () => { }); screen.AttachAutomation(null);
                    var window = new Window { Width = 900, Height = 650, Content = screen }; window.Show(); Dispatcher.UIThread.RunJobs();
                    if (boundary == 0) Require(owner.AdvanceOne(), "queued creation resumes after file load");
                    if (boundary < 2)
                    {
                        screen.Tick(false); var dialog = screen.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(dialog.IsVisible && dialog.Choices.ContainsKey(1), "creation file restores usable private contact controls");
                        dialog.Choices[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    Require(owner.AdvanceOne(), "creation file consumes one accepted reply");
                    var result = owner.Player.Result(engine.PendingPlayerCommand!.Value)!;
                    Require(result.Status == OpenCiv2.Contracts.CommandStatus.Completed, "creation file completes retained operation");
                    Require(result.Committed.Count(e => e.Name == "editor.unit_creation.completed") == 1, "creation file publishes one terminal effect");
                    Require(!owner.AdvanceOne(), "creation file does not consume the same reply again");
                    Require(owner.Save() == CoreSaveStatus.Success, "completed unit creation native save");
                    screen.Tick(false); screen.Measure(new(900, 650)); screen.Arrange(new(0, 0, 900, 650)); Dispatcher.UIThread.RunJobs();
                    if (boundary == 1)
                    {
                        using var bitmap = new RenderTargetBitmap(new(900, 650), new(96, 96)); bitmap.Render(screen);
                        bitmap.Save(Path.Combine(output, "unit-creation-file.png"), PngBitmapEncoderOptions.Default);
                    }
                    window.Close();
                });
            for (int boundary = 0; boundary < 4; ++boundary)
                FoundationSuite.WithDestructionFileCheckpoint(boundary, engine =>
                {
                    var saved = new DesktopSinglePlayerSave(engine, new SinglePlayerDesktopPresentation().Capture(), rateResources, false, OwnedList<byte>.Empty);
                    string path = Path.Combine(storage, $"destruction-{boundary}.oc2save");
                    Require(DesktopSinglePlayerPersistence.Write(saved, path, new ClassicStorage(storage)) == CoreSaveStatus.Success, "destruction native file write");
                    var presentation = new SinglePlayerDesktopPresentation();
                    using var owner = DesktopSinglePlayerPersistence.Load(File.ReadAllBytes(path), storage, presentation, null, null, CancellationToken.None, null, null)
                        ?? throw new Exception("Expected pending destruction candidate");
                    Require(owner.CanSaveNative && owner.Save() == CoreSaveStatus.Success, "destruction native resave before execution");
                    var copy = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
                    Require(NativeSinglePlayerOwnerStateCodec.Encode(copy.Engine).AsSpan().SequenceEqual(NativeSinglePlayerOwnerStateCodec.Encode(engine)),
                        "destruction file preserves queued and accepted inputs exactly");
                    using var painter = new MapPainter(atlas, fonts);
                    var screen = new SinglePlayerView(owner, presentation, painter, pinnedFonts: false, cancelLoad: () => { }); screen.AttachAutomation(null);
                    var window = new Window { Width = 900, Height = 650, Content = screen }; window.Show(); Dispatcher.UIThread.RunJobs();
                    if (boundary == 0) Require(owner.AdvanceOne(), "queued destruction resumes after file load");
                    if (boundary < 2)
                    {
                        screen.Tick(false); var dialog = screen.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(dialog.IsVisible && dialog.Choices.ContainsKey(1), "destruction file restores usable private contact controls");
                        dialog.Choices[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    Require(owner.AdvanceOne(), "destruction file consumes one accepted reply");
                    var result = owner.Player.Result(engine.PendingPlayerCommand!.Value)!;
                    Require(result.Status == OpenCiv2.Contracts.CommandStatus.Completed, "destruction file completes retained operation");
                    Require(result.Committed.Count(e => e.Name == "editor.destruction.completed") == 1, "destruction file publishes one terminal effect");
                    Require(!owner.AdvanceOne(), "destruction file does not consume the same reply again");
                    Require(owner.Save() == CoreSaveStatus.Success, "completed destruction native save");
                    screen.Tick(false); screen.Measure(new(900, 650)); screen.Arrange(new(0, 0, 900, 650)); Dispatcher.UIThread.RunJobs();
                    if (boundary == 1)
                    {
                        using var bitmap = new RenderTargetBitmap(new(900, 650), new(96, 96)); bitmap.Render(screen);
                        bitmap.Save(Path.Combine(output, "destruction-file.png"), PngBitmapEncoderOptions.Default);
                    }
                    window.Close();
                });
            File.WriteAllText(Path.Combine(output, "desktop-single-player-file.json"), JsonSerializer.Serialize(new
            { passed = true, sourceRemoved = true, nativeResave = true, controlFiles = 3, inactiveControlResume = true, malformedAdmission = true, replacementFailures = true, scenarioResourceEnvelope = true, pendingRateFiles = 10, acceptedRateInput = true, pendingUnitCreationFiles = 4, acceptedCreationInput = true, pendingDestructionFiles = 4, acceptedDestructionInput = true }));
            File.WriteAllText(Path.Combine(output, "desktop-single-player-file.identity.json"), ApplicationIdentity.Read(typeof(DesktopSinglePlayerFileChecks).Assembly,
                typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly, typeof(ClassicStorage).Assembly, typeof(ClassicGameplayResources).Assembly));
        }
        finally { Directory.Delete(root, true); }
    }
    private static void ScenarioResources(ClassicGameplayResources resources)
    {
        // The optional automation provider validates the opaque inner checkpoint. The
        // desktop boundary owns resource integrity, bounded components and format routing.
        foreach (byte[] checkpoint in new[] { "OC2DSK01"u8.ToArray(), "OC2DSK02"u8.ToArray() })
        {
            const int limit = 128;
            byte[] image = DesktopScenarioResourcesCodec.Encode(checkpoint, resources, limit);
            var decoded = DesktopScenarioResourcesCodec.Decode(image, limit);
            Require(decoded.Checkpoint.SequenceEqual(checkpoint)
                && image.SequenceEqual(DesktopScenarioResourcesCodec.Encode(decoded.Checkpoint, decoded.Resources, limit)), "scenario resources round trip");
            foreach (int length in new[] { 0, 7, 48, image.Length - 1 })
            { Reject(() => DesktopScenarioResourcesCodec.Decode(image.AsSpan(0, length), limit)); }
            var corrupt = (byte[])image.Clone(); corrupt[^1] ^= 1;
            Reject(() => DesktopScenarioResourcesCodec.Decode(corrupt, limit));
            Bad(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8), limit + 1));
            Bad(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(12 + checkpoint.Length), -1));
            Bad(b => b[12] = 0);
            Bad(b => b[16 + checkpoint.Length] ^= 1);
            Reject(() => DesktopScenarioResourcesCodec.Decode(image, checkpoint.Length - 1));
            Reject(() => DesktopScenarioResourcesCodec.Encode(checkpoint, resources, checkpoint.Length - 1));
            Reject(() => DesktopScenarioResourcesCodec.Encode(image, resources, image.Length));
            void Bad(Action<byte[]> change)
            {
                var bad = (byte[])image.Clone(); change(bad);
                SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
                Reject(() => DesktopScenarioResourcesCodec.Decode(bad, limit));
            }
        }
    }
    private static void Malformed(byte[] bytes)
    {
        var corrupt = (byte[])bytes.Clone(); corrupt[^1] ^= 1; Reject(() => DesktopSinglePlayerSaveCodec.Decode(corrupt));
        foreach (int length in new[] { 0, 7, 40, bytes.Length - 1 }) { Reject(() => DesktopSinglePlayerSaveCodec.Decode(bytes.AsSpan(0, length))); }
        Bad(b => b[7] = (byte)'2');
        Bad(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8), int.MaxValue));
        int resources = 12 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8));
        int tasks = resources + 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(resources));
        Bad(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(tasks), -1));
        Bad(b => b[tasks + 4] = 2);
        void Bad(Action<byte[]> change)
        {
            var bad = (byte[])bytes.Clone(); change(bad); SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Reject(() => DesktopSinglePlayerSaveCodec.Decode(bad));
        }
    }
    private sealed class FaultStorage : IFileStorage
    {
        public int Failure, Opens, Closes;
        public CoreInput? Read(string path) => throw new InvalidOperationException();
        public bool Remove(string path) => throw new InvalidOperationException();
        public CoreOutput? Replace(string path) { ++Opens; return Failure == 1 ? null : new Output(this); }
        private sealed class Output(FaultStorage storage) : CoreOutput
        {
            protected override bool WriteItem(ReadOnlySpan<byte> bytes) => storage.Failure != 2;
            protected override bool Finish() { ++storage.Closes; return storage.Failure != 3; }
        }
    }
    private static void Reject(Action action)
    {
        try { action(); throw new Exception("Malformed native save was accepted"); }
        catch (InvalidDataException) { }
        catch (ArgumentException) { }
    }
    private static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }
}
