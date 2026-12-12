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

internal static class DesktopHotseatFileChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output, bool customRules = false)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Directory.CreateDirectory(output);
        string root = Path.Combine(Path.GetTempPath(), "oc2-hotseat-file-" + Guid.NewGuid().ToString("N"));
        string source = Path.Combine(root, "content"), storage = Path.Combine(root, "storage");
        Directory.CreateDirectory(source); Directory.CreateDirectory(storage);
        try
        {
            using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture(customRules);
            var resources = ClassicGameplayResources.Capture(new(source), new(source, source, source), "GAME", new(), source, source);
            var family = ClassicAssetFamily.Load(ClassicAssetKind.Unit,
                new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), new uint[256]));
            var graphics = new ClassicAssetArchive([new(family, new uint[256])]);
            resources = resources.WithGraphics(graphics);
            var selected = fixture.SourcePlayer.OwnUnits().Records[0];
            var view = new SinglePlayerDesktopState(fixture.Saved.View.Cursor, null, null, null, 3, true,
                new(selected.Slot, selected.Token), false, true);
            var state = new HotseatDesktopState(fixture.Saved, view, new(0, 0, 0, false, false, false, 0));
            var saved = new DesktopHotseatSave(state, resources, false);
            byte[] image = DesktopHotseatSaveCodec.Encode(saved);
            var decoded = DesktopHotseatSaveCodec.Decode(image);
            Require(image.AsSpan().SequenceEqual(DesktopHotseatSaveCodec.Encode(decoded)), "canonical owned round trip");
            Require(decoded.State.View == view && decoded.State.Timer == state.Timer, "view and timer round trip");
            var faults = new FaultStorage();
            foreach (int failure in new[] { 1, 2, 3 })
            {
                faults.Failure = failure;
                Require(DesktopHotseatPersistence.Write(saved, "saved", faults) == CoreSaveStatus.Output, "replacement failure is reported");
            }
            Require(faults.Opens == 3 && faults.Closes == 2, "failed writes still finalize once");
            int opens = faults.Opens;
            Reject(() => DesktopHotseatPersistence.Write(saved with { State = state with { Timer = state.Timer with { CallbackPending = true } } }, "saved", faults));
            Require(faults.Opens == opens, "invalid capture never opens replacement");
            Malformed(image);
            var taskOwner = fixture.CaptureWithPlayer();
            Reject(() => DesktopHotseatPersistence.Write(saved with { State = state with { Engine = taskOwner } }, "saved", faults));
            Require(faults.Opens == opens, "game-only files cannot omit approved task metadata");
            // Construct a valid outer checksum around an independently valid task engine.
            // Admission must reject the missing task join before restoring authority.
            var taskImage = new ByteWriter(); taskImage.Append("OC2DHT01"u8);
            byte[] taskEngine = NativeHotseatOwnerStateCodec.Encode(taskOwner);
            taskImage.I32(taskEngine.Length); taskImage.Append(taskEngine);
            int tail = 12 + BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(8));
            taskImage.Append(image.AsSpan(tail, image.Length - 32 - tail));
            taskImage.Append(SHA256.HashData(taskImage.ToArray()));
            Reject(() => DesktopHotseatSaveCodec.Decode(taskImage.ToArray()));
            // The outer envelope owns opaque task bytes; its optional provider validates
            // source/history and obtains approval before resources or authority are restored.
            var withTasks = saved with { State = state with { Engine = taskOwner }, Tasks = new([1, 2, 3]) };
            byte[] taskFile = DesktopHotseatSaveCodec.Encode(withTasks);
            Require(taskFile.AsSpan().StartsWith("OC2DHT02"u8), "task-bearing format is explicit");
            var taskCopy = DesktopHotseatSaveCodec.Decode(taskFile);
            Require(taskFile.AsSpan().SequenceEqual(DesktopHotseatSaveCodec.Encode(taskCopy)), "task envelope round trip");
            try
            {
                DesktopHotseatPersistence.Load("unused", storage, new(), null, null, CancellationToken.None, taskFile);
                throw new Exception("Unapproved task file loaded without its provider");
            }
            catch (NotSupportedException) { }
            byte[] emptyTasks = new byte[taskFile.Length - 3];
            taskFile.AsSpan(0, taskFile.Length - 39).CopyTo(emptyTasks);
            SHA256.HashData(emptyTasks.AsSpan(0, emptyTasks.Length - 32)).CopyTo(emptyTasks, emptyTasks.Length - 32);
            Reject(() => DesktopHotseatSaveCodec.Decode(emptyTasks));
            Reject(() => DesktopHotseatSaveCodec.Encode(saved with { Tasks = new(new byte[DesktopHotseatSaveCodec.MaximumTaskBytes + 1]) }));
            FoundationSuite.WithDeclaredHotseatScenario("scenario.wait()", (scenario, _) =>
            {
                var authority = scenario.CaptureNativeScenarioOwner();
                foreach (var tasks in new[] { OpenCiv2.Base.OwnedList<byte>.Empty, new OpenCiv2.Base.OwnedList<byte>([1, 2, 3]) })
                {
                    Reject(() => DesktopHotseatPersistence.Write(saved with { State = state with { Engine = authority }, Tasks = tasks }, "saved", faults));
                    Require(faults.Opens == opens, "incomplete scenario file cannot open a replacement");
                    var outer = new ByteWriter(); outer.Append(tasks.Count == 0 ? "OC2DHT01"u8 : "OC2DHT02"u8);
                    byte[] engine = NativeHotseatOwnerStateCodec.Encode(authority);
                    outer.I32(engine.Length); outer.Append(engine); outer.Append(image.AsSpan(tail, image.Length - 32 - tail));
                    if (tasks.Count != 0) { outer.I32(tasks.Count); outer.Append(tasks.ToArray()); }
                    outer.Append(SHA256.HashData(outer.ToArray()));
                    Reject(() => DesktopHotseatSaveCodec.Decode(outer.ToArray()));
                }
            });
            string path = Path.Combine(storage, "test.oc2save");
            Require(DesktopHotseatPersistence.Write(saved, path, new ClassicStorage(storage)) == CoreSaveStatus.Success, "native atomic file commit");
            Directory.Delete(source, true);
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = DesktopHotseatPersistence.Load(path, storage, presentation, null, null, CancellationToken.None) ?? throw new Exception("Expected native hotseat candidate");
            Require(owner.Graphics?.Identity == graphics.Identity, "hotseat restore supplies accepted graphics without source files");
            using var painter = new MapPainter(atlas, fonts);
            var screen = new SinglePlayerView(owner, presentation, painter, pinnedFonts: false, cancelLoad: () => { });
            var window = new Window { Width = 1200, Height = 850, Content = screen };
            window.Show(); Dispatcher.UIThread.RunJobs();
            Require(!owner.Ready && owner.Player is null && !owner.CanSaveNative, "file restores behind private access");
            owner.Answer(owner.Access!, true, "secret");
            Require(owner.Player is null && owner.Access!.IncorrectPassword, "wrong password stays private");
            owner.Answer(owner.Access!, true, "Secret");
            Require(owner.Ready && owner.CanSaveNative && owner.CanSave, "saved player authenticates");
            Require(owner.RuleIdentity.CustomMode == customRules && owner.RuleIdentity.BundleId == fixture.Saved.ReadGameplay().Id,
                "saved rule selection survives file admission and authentication");
            Require(presentation.Capture() == view, "file restores private desktop inputs");
            Require(owner.Player!.Identity == fixture.SourcePlayer.Identity, "file retains frontend identity");
            Require(World(state.Engine).AsSpan().SequenceEqual(World(owner.CaptureNative().Engine)), "file restores exact world/process state");
            Require(owner.Player.ObserveSinglePlayer() == fixture.SourcePlayer.ObserveSinglePlayer(), "actual gameplay observations match");
            owner.MarkInstalled();
            Require(owner.Save() == CoreSaveStatus.Success && owner.SavePath.EndsWith("Hotseat-Loaded.oc2save", StringComparison.Ordinal), "restored primary save remains native");
            var resaved = DesktopHotseatSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
            Require(resaved.Resources.Graphics.Identity == graphics.Identity, "hotseat resave retains presented accepted graphics");
            Require(resaved.State.View == view, "native resave retains private inputs");
            Require(World(state.Engine).AsSpan().SequenceEqual(World(resaved.State.Engine)), "saving has no world effects");
            Require(Directory.GetFiles(storage).All(p => Path.GetExtension(p) == ".oc2save"), "native save does not emit an F06 intermediary");
            window.Close(); owner.Dispose();
            foreach (bool accepted in new[] { false, true })
            {
                FoundationSuite.WithHotseatRoundEvent(accepted, engine =>
                {
                    var eventView = view with { Cursor = engine.View.Cursor, SelectedCity = null, SelectedUnit = null };
                    var pending = new DesktopHotseatSave(new(engine, eventView, new(0, 0, 0, false, false, false, 0)), resources, false);
                    string eventPath = Path.Combine(storage, accepted ? "accepted-event.oc2save" : "waiting-event.oc2save");
                    Require(DesktopHotseatPersistence.Write(pending, eventPath, new ClassicStorage(storage)) == CoreSaveStatus.Success,
                        "pending event writes atomically");
                    var eventPresentation = new SinglePlayerDesktopPresentation();
                    using var eventOwner = DesktopHotseatPersistence.Load(eventPath, storage, eventPresentation, null, null, CancellationToken.None)
                        ?? throw new Exception("Expected pending hotseat event candidate");
                    using var eventPainter = new MapPainter(atlas, fonts);
                    var eventScreen = new SinglePlayerView(eventOwner, eventPresentation, eventPainter, pinnedFonts: false, cancelLoad: () => { });
                    var eventWindow = new Window { Width = 1200, Height = 850, Content = eventScreen };
                    eventWindow.Show(); Dispatcher.UIThread.RunJobs();
                    Require(eventOwner.Player is null && !eventOwner.Ready && !eventOwner.CanSaveNative && eventOwner.Decision is null,
                        "pending host event remains concealed");
                    eventOwner.Answer(eventOwner.Access!, true, "");
                    Require(eventOwner.Ready && eventOwner.CanSaveNative, "authenticated host event admits native saving");
                    Require(accepted ? eventOwner.Decision is null : eventOwner.Decision?.Interaction?.Spec.Prompt == "Hotseat retained event",
                        "waiting prompt or accepted input survives the desktop file");
                    Require(World(engine).AsSpan().SequenceEqual(World(eventOwner.CaptureNative().Engine)), "event file has no world effects");
                    eventOwner.MarkInstalled();
                    Require(eventOwner.Save() == CoreSaveStatus.Success, "pending host event resaves through the native primary path");
                    var eventCopy = DesktopHotseatSaveCodec.Decode(File.ReadAllBytes(eventOwner.SavePath));
                    Require(NativeHotseatOwnerStateCodec.Encode(eventCopy.State.Engine).AsSpan().StartsWith("OC2HOT06"u8),
                        "pending event keeps its versioned continuation");
                    eventWindow.Close();
                });
            }
            foreach (int boundary in new[] { 0, 1, 3, 5, 7 })
                foreach (bool accepted in new[] { false, true })
                    FoundationSuite.WithHotseatRateDialog(boundary, accepted, engine =>
                    {
                        var rateView = view with { Cursor = engine.View.Cursor, SelectedCity = null, SelectedUnit = null };
                        var pending = new DesktopHotseatSave(new(engine, rateView, new(0, 0, 0, false, false, false, 0)), resources, false);
                        string ratePath = Path.Combine(storage, $"rates-{boundary}-{accepted}.oc2save");
                        Require(DesktopHotseatPersistence.Write(pending, ratePath, new ClassicStorage(storage)) == CoreSaveStatus.Success,
                            "pending rate edit writes without a task archive");
                        var ratePresentation = new SinglePlayerDesktopPresentation();
                        using var rateOwner = DesktopHotseatPersistence.Load(ratePath, storage, ratePresentation, null, null, CancellationToken.None)
                            ?? throw new Exception("Expected pending rate candidate");
                        using var ratePainter = new MapPainter(atlas, fonts);
                        var rateScreen = new SinglePlayerView(rateOwner, ratePresentation, ratePainter, pinnedFonts: false, cancelLoad: () => { });
                        var rateWindow = new Window { Width = 900, Height = 650, Content = rateScreen };
                        rateWindow.Show(); Dispatcher.UIThread.RunJobs();
                        Require(rateOwner.Player is null && rateOwner.Decision is null && !rateOwner.CanSaveNative, "rate decision is private before authentication");
                        rateOwner.Answer(rateOwner.Access!, true, "");
                        Require(rateOwner.Ready && rateOwner.CanSaveNative, "authenticated rate decision admits native saving");
                        Require(accepted ? rateOwner.Decision is null : rateOwner.Decision?.Interaction is not null, "rate choice boundary survives the file");
                        Require(World(engine).AsSpan().SequenceEqual(World(rateOwner.CaptureNative().Engine)), "rate file has no world effects");
                        rateOwner.MarkInstalled();
                        Require(rateOwner.Save() == CoreSaveStatus.Success, "pending rate resaves through native primary path");
                        if (accepted) Require(rateOwner.AdvanceOne(), "accepted rate choice resumes once");
                        rateScreen.Tick(resume: false);
                        rateScreen.Measure(new(900, 650)); rateScreen.Arrange(new(0, 0, 900, 650)); Dispatcher.UIThread.RunJobs();
                        var dialog = rateScreen.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(dialog.IsVisible && dialog.Cancel.IsEnabled, "restored rate prompt exposes real desktop controls");
                        if (!accepted && boundary is 0 or 5)
                        {
                            using var bitmap = new RenderTargetBitmap(new(900, 650), new(96, 96));
                            bitmap.Render(rateScreen); bitmap.Save(Path.Combine(output, $"rates-{boundary}.png"), PngBitmapEncoderOptions.Default);
                        }
                        dialog.Cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Require(rateOwner.AdvanceOne(), "restored rate cancellation completes");
                        Require(rateOwner.Player!.Result(engine.PendingPlayerCommand!.Value)!.Status == OpenCiv2.Contracts.CommandStatus.Cancelled,
                            "desktop cancellation discards the restored draft");
                        rateWindow.Close();
                    });
            using var cancelled = DesktopHotseatPersistence.Load(path, storage, new(), null, null, CancellationToken.None) ?? throw new Exception("Expected native hotseat candidate");
            cancelled.Dispose(); Require(fixture.SourceRuntime.Active, "cancelled candidate leaves source live");
            using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
            try { DesktopHotseatPersistence.Load(path, storage, new(), null, null, cancellation.Token); throw new Exception("Cancelled load ran"); }
            catch (OperationCanceledException) { }
            File.WriteAllText(Path.Combine(output, "desktop-hotseat-file.json"), JsonSerializer.Serialize(new
            {
                passed = true,
                customRules,
                sourceRemoved = true,
                privateAuthentication = true,
                nativeResave = true,
                malformedAdmission = true,
                replacementFailures = true,
                pendingEventFiles = true,
                acceptedEventInput = true,
                pendingRateFiles = true,
                acceptedRateInput = true
            }));
            File.WriteAllText(Path.Combine(output, "desktop-hotseat-file.identity.json"), ApplicationIdentity.Read(typeof(DesktopHotseatFileChecks).Assembly,
                typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly, typeof(ClassicStorage).Assembly, typeof(ClassicGameplayResources).Assembly));
        }
        finally { Directory.Delete(root, true); }
    }
    private static byte[] World(NativeHotseatOwnerState state)
    {
        byte[] bytes = NativeHotseatOwnerStateCodec.Encode(state);
        int offset = bytes.AsSpan().StartsWith("OC2HOT06"u8) ? 10
            : bytes.AsSpan().StartsWith("OC2HOT07"u8) || bytes.AsSpan().StartsWith("OC2HOT08"u8) ? 11 : 8;
        return bytes.AsSpan(offset + 4, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset))).ToArray();
    }
    private static void Malformed(byte[] bytes)
    {
        byte[] corrupt = (byte[])bytes.Clone(); corrupt[^1] ^= 1;
        Reject(() => DesktopHotseatSaveCodec.Decode(corrupt));
        foreach (int length in new[] { 0, 7, 40, bytes.Length - 1 })
        { Reject(() => DesktopHotseatSaveCodec.Decode(bytes.AsSpan(0, length))); }
        Bad(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8), int.MaxValue));
        int resource = 12 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8));
        Bad(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(resource), -1));
        int metadata = resource + 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(resource));
        Bad(b => b[metadata] = 2);
        Bad(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(metadata + 1), 1234));
        Bad(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(b.Length - 36), 501));
        byte[] extra = new byte[bytes.Length + 1]; bytes.AsSpan(0, bytes.Length - 32).CopyTo(extra);
        SHA256.HashData(extra.AsSpan(0, extra.Length - 32)).CopyTo(extra, extra.Length - 32);
        Reject(() => DesktopHotseatSaveCodec.Decode(extra));
        void Bad(Action<byte[]> change)
        {
            byte[] bad = (byte[])bytes.Clone(); change(bad);
            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Reject(() => DesktopHotseatSaveCodec.Decode(bad));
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
