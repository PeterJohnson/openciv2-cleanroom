using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.App.Map;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;

/// <summary>Actual hotseat engine restoration behind Avalonia's private view barrier,
/// followed by native timer expiry and the next real N04 handoff.</summary>
internal static class DesktopHotseatOwnerChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        CheckUntimed(atlas, fonts, Path.Combine(output, "untimed"));
        Check(atlas, fonts, output, throneTimer: false);
        Check(atlas, fonts, Path.Combine(output, "throne-timer"), throneTimer: true);
    }

    private static void CheckUntimed(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        Directory.CreateDirectory(output);
        using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture(timerSeconds: 0);
        using var painter = new MapPainter(atlas, fonts);
        var presentation = new SinglePlayerDesktopPresentation();
        var saved = new HotseatDesktopState(fixture.Saved,
            new(fixture.Saved.View.Cursor, null, null, null, null, false, null, false, false),
            new(0, 0, 0, false, true, true, 100));
        using var owner = HotseatDesktopGame.RestoreNative(saved, fixture.Services with { Present = presentation.Create },
            presentation, "untimed.oc2save", _ => throw new InvalidOperationException("No file save in this probe"), () => { });
        var view = new SinglePlayerView(owner, presentation, painter, pinnedFonts: false, cancelLoad: () => { });
        var window = new Window { Width = 1200, Height = 850, Content = view };
        window.Show(); Dispatcher.UIThread.RunJobs();
        owner.Answer(owner.Access!, true, "Secret"); owner.MarkInstalled();
        var command = owner.Player!.Submit(new(OpenCiv2.Session.LocalGameplaySession.PrepareAdvisor,
            new([new("kind", new CommandValue.Integer((int)AdvisorKind.Military))])));
        for (int i = 0; i < 100 && !owner.Player.Result(command.Correlation.Command)!.Status.Terminal(); ++i)
        { Require(owner.AdvanceOne(), "military report preparation advances"); }
        var report = owner.Player.ObserveAdvisor(AdvisorKind.Military);
        Require(report is not null, "untimed game prepares a report");
        ulong revision = owner.Player.OwnUnits().Observation.Revision;
        byte[] world = OpenCiv2.Formats.NativeWorldCodec.Encode(fixture.TargetRuntime.World, fixture.TargetRuntime.Process);
        RunFor(700);
        Require(!owner.CaptureNative().Timer.CallbackPending, "disabled native timer callback actually ran");
        Require(owner.Player.OwnUnits().Observation.Revision == revision,
            "disabled timer must not publish an unrecorded world revision");
        Require(owner.Player.ObserveAdvisor(AdvisorKind.Military) == report,
            "disabled timer preserves the prepared private report");
        Require(world.AsSpan().SequenceEqual(OpenCiv2.Formats.NativeWorldCodec.Encode(fixture.TargetRuntime.World, fixture.TargetRuntime.Process)),
            "disabled timer preserves complete world/process state");
        File.WriteAllText(Path.Combine(output, "disabled-timer.json"), JsonSerializer.Serialize(new
        { passed = true, callbackConsumed = true, revisionPreserved = true, reportPreserved = true, worldPreserved = true }));
        var timedOwner = owner;
        var host = fixture.TargetRuntime.World;
        host.Multiplayer.NetworkHost = true;
        host.Multiplayer.PlayerCount = 1;
        fixture.TargetRuntime.Publish();
        void Tick() { view.Tick(false); Dispatcher.UIThread.RunJobs(); }
        view.Activate(); Tick();
        void MenuAction(string name) => DesktopMenuInput.Invoke(DesktopMenuInput.Require(view, "single-player." + name));
        var timerGate = view.GetLogicalDescendants().OfType<HotseatGate>().Single();
        MenuAction("timer"); Tick();
        Require(timerGate.Detail.Contains("Unlimited") && !owner.CanSave, "timer displays the live limit behind a privacy gate");
        ((ComboBox)timerGate.Controls["timer"]).SelectedIndex = 6;
        Click((Button)timerGate.Controls["continue"]); Tick();
        foreach (string rejected in new[] { "9", "3601" })
        {
            ((TextBox)timerGate.Controls["timer"]).Text = rejected;
            Click((Button)timerGate.Controls["continue"]); Tick();
            Require(timerGate.Detail.Contains("3600") && timedOwner.TurnLimitSeconds == 0, "custom timer outside bounds leaves the live timer unchanged");
        }
        ((TextBox)timerGate.Controls["timer"]).Text = "113";
        Click((Button)timerGate.Controls["continue"]); Tick();
        Require(timedOwner.ReplayTimerState is { Seconds: 113, Registered: true, Shown: true }, "custom timer starts");
        MenuAction("timer"); Tick();
        Require(timerGate.Detail.Contains("113 seconds") && !timedOwner.ReplayTimerState.Registered, "chooser displays the custom limit and suspends its deadline");
        using (var image = new RenderTargetBitmap(new(1200, 850), new(96, 96)))
        { image.Render(view); image.Save(Path.Combine(output, "timer.png"), PngBitmapEncoderOptions.Default); }
        Click((Button)timerGate.Controls["cancel"]); Tick();
        Require(timedOwner.ReplayTimerState is { Seconds: 113, Registered: true }, "timer cancellation resumes the accepted value");
        MenuAction("timer"); Tick();
        ((ComboBox)timerGate.Controls["timer"]).SelectedIndex = 0;
        Click((Button)timerGate.Controls["continue"]); Tick();
        Require(timedOwner.ReplayTimerState is { Shown: false, Registered: false } && timedOwner.TurnLimitSeconds == 0, "unlimited play removes the clock");
        File.WriteAllText(Path.Combine(output, "chooser.json"), JsonSerializer.Serialize(new { passed = true, hostFixture = true, invalid = new[] { 9, 3601 }, accepted = 113, cancelled = true, unlimited = true }));
        window.Close();
    }

    private static void Check(AssetAtlas atlas, PinnedFonts fonts, string output, bool throneTimer)
    {
        Directory.CreateDirectory(output);
        using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
        using var painter = new MapPainter(atlas, fonts);
        var presentation = new SinglePlayerDesktopPresentation();
        var selected = fixture.SourcePlayer.OwnUnits().Records[0];
        var state = new HotseatDesktopState(fixture.Saved,
            new(fixture.Saved.View.Cursor, null, null, selected.Slot, 2, true,
                new(selected.Slot, selected.Token), false, true),
            new(2, 0, 30, true, true, true, 100));
        int released = 0;
        using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = presentation.Create },
            presentation, "test.oc2save", _ => throw new InvalidOperationException("No file transaction in the owner probe"), () => ++released);
        owner.ConfigureNativeSave("test.oc2save", _ => throw new InvalidOperationException("No file transaction in the owner probe"), primary: true);
        int encyclopediaReads = 0;
        owner.ConfigureEncyclopedia(context =>
        {
            ++encyclopediaReads;
            return new(context, [new("topic", OpenCiv2.Formats.Content.EncyclopediaKind.Concept, null, "Reference")],
                _ => new(null, new([]), null, new([])));
        });
        var view = new SinglePlayerView(owner, presentation, painter, pinnedFonts: false, cancelLoad: () => { }) { Background = Brushes.White };
        var window = new Window { Width = 1200, Height = 850, Content = view };
        window.Show(); Dispatcher.UIThread.RunJobs(); Layout();
        var gate = view.GetLogicalDescendants().OfType<HotseatGate>().Single();
        var map = view.GetLogicalDescendants().OfType<MapControl>().Single();
        var throneView = view.GetLogicalDescendants().OfType<ThroneView>().Single();
        Require(owner.ReadThrone() is null, "throne is unavailable behind authentication");
        var encyclopediaView = view.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
        Require(!owner.Ready && owner.Player is null && !owner.CanCaptureNative, "candidate waits for authentication before installation");
        Require(owner.PrepareEncyclopedia() is null, "Civilopedia preparation is unavailable behind the saved-player gate");
        Require(owner.PrepareEncyclopediaPages() is null && encyclopediaReads == 0, "private gate never invokes the content provider");
        try { owner.MarkInstalled(); throw new Exception("Unauthenticated candidate was installed"); }
        catch (InvalidOperationException) { }
        Require(map.Scene is null && presentation.SelectedUnit is null && presentation.PendingShip is null
            && presentation.Cursor == default, "private saved view remains concealed");
        Snapshot("private-access.png");
        var stale = owner.Access!;
        ((TextBox)gate.Controls["password"]).Text = "secret";
        Click((Button)gate.Controls["continue"]);
        Require(owner.Access!.IncorrectPassword && !owner.Ready && owner.Player is null, "wrong password preserves the gate");
        Require(owner.PrepareEncyclopedia() is null, "incorrect authentication reveals no Civilopedia knowledge");
        Require(owner.PrepareEncyclopediaPages() is null && encyclopediaReads == 0, "wrong password cannot prepare pages");
        try { owner.Answer(stale, true, "Secret"); throw new Exception("Stale access was accepted"); }
        catch (InvalidOperationException) { }
        Require(!owner.Stopped && owner.Player is null, "stale access cannot terminate or authenticate the candidate");
        RunFor(700); fixture.CheckWorld();
        Require(!owner.Stopped && owner.Player is null && owner.TimerText == "", "authentication wait does not run the timer");
        ((TextBox)gate.Controls["password"]).Text = "Secret";
        Click((Button)gate.Controls["continue"]);
        Require(owner.Ready && owner.Player is not null && !gate.IsVisible && map.Scene is not null, "authenticated saved player receives the view");
        Require(presentation.Capture() == state.View, "all retained presentation inputs survive concealment");
        Require(owner.Player!.Identity == fixture.SourcePlayer.Identity, "frontend identity survives native restoration");
        Require(owner.PrepareEncyclopedia()?.Observer == owner.Player.Identity,
            "authenticated desktop Civilopedia preparation uses the restored player binding");
        var encyclopedia = owner.PrepareEncyclopediaPages()!;
        Require(encyclopedia.Observer == owner.Player.Identity && encyclopediaReads == 1, "page provider receives the authenticated context");
        fixture.CheckWorld();
        var captured = owner.CaptureNative();
        Require(captured.Timer.Seconds == 2 && captured.Timer.Blink == 0 && captured.Timer.Registered
            && captured.Timer.CallbackPending && captured.Timer.RemainingMilliseconds <= 100, "remaining timer deadline survives authentication");
        Snapshot("restored-player.png");
        Require(map.LastDraw is not null, "authenticated map is actually rendered");
        owner.MarkInstalled();
        DesktopMenuInput.Invoke(DesktopMenuInput.Require(view, "single-player.encyclopedia"));
        Require(encyclopediaView.IsVisible && encyclopediaView.HasBook && encyclopediaReads == 2,
            "authenticated hotseat opens Civilopedia while the native timer continues");
        if (throneTimer)
        {
            Click((Button)encyclopediaView.Controls["close"]);
            var throne = DesktopMenuInput.Require(view, "single-player.throne");
            Require(!throne.IsEnabled, "P05 excludes throne inspection in hotseat");
            DesktopMenuInput.Invoke(throne);
            Require(!throneView.IsVisible, "a stale invocation cannot bypass the hotseat command gate");
            // Keep testing disposal of already visible private art without
            // relying on the single-player inspection command to open it.
            throneView.Open(owner.ReadThrone()!);
            Require(throneView.IsVisible && throneView.Presentation?.Observer == owner.Player.Identity && !encyclopediaView.HasBook,
                "private throne fixture is visible before the native deadline");
        }
        // No game pump during this wait: only the actual native timer may end input.
        RunFor(1800);
        Require(!encyclopediaView.IsVisible && !encyclopediaView.HasBook && encyclopediaView.Page is null && encyclopediaView.VisibleTopics.Count == 0,
            "Civilopedia and navigation history are clear after timer expiry without a game pump");
        Require(!throneView.IsVisible && throneView.Presentation is null, "timer expiry discards private throne without a game pump");
        Require(!fixture.TargetRuntime.World.PlayerPhaseActive && fixture.SourceRuntime.World.PlayerPhaseActive,
            "restored native timer expires independently of the source game");
        var expired = owner.CaptureNative();
        Require(expired.Timer.Seconds == 0 && expired.Timer.Registered && !expired.Timer.CallbackPending,
            "expired registration is retained without scheduling another callback");
        view.Activate();
        using (var observed = JsonDocument.Parse(view.Snapshot()))
        {
            Require(owner.CanSave && !observed.RootElement.GetProperty("commandState").GetProperty("password").GetProperty("enabled").GetBoolean(),
                "native capture after expiry does not authorize a password change");
        }
        for (int i = 0; i < 100000 && !(owner.CanSave && owner.Player!.Identity.Observer.Value == 2); ++i)
        {
            if (owner.Handoff is { ReadyForReply: true } handoff) { owner.Answer(handoff, true, ""); }
            else if (owner.Access is { } access) { owner.Answer(access, true, ""); }
            else { Require(owner.AdvanceOne(), "restored round advances"); }
        }
        Require(owner.CanSave && owner.Player!.Identity.Observer.Value == 2, "actual next human handoff completes");
        Require(owner.PrepareEncyclopedia()?.Observer == owner.Player.Identity,
            "desktop Civilopedia preparation follows the newly authenticated seat");
        Require(owner.PrepareEncyclopediaPages()?.Observer == owner.Player.Identity && encyclopediaReads == 3,
            "new page preparation uses the incoming seat");
        Require(encyclopedia.Observer.Observer.Value == 1, "old owned pages are historical and never silently rebound");
        fixture.ExpireAndAdvanceSource(); fixture.CheckWorld();
        Require(owner.Player!.Identity == fixture.SourcePlayer.Identity, "future frontend allocation remains exact");
        Require(presentation.ParadropUnit is null && presentation.PendingShip is null && !presentation.CityDirty,
            "subsequent handoff clears the restored player's pending private actions");
        Snapshot("next-player.png");
        DesktopMenuInput.Invoke(DesktopMenuInput.Require(view, "single-player.encyclopedia"));
        Require(encyclopediaView.HasBook && encyclopediaReads == 4 && !encyclopediaView.Controls["back"].IsEnabled,
            "incoming seat opens its own book without outgoing history");
        owner.Dispose(); Require(released == 1 && !fixture.TargetRuntime.Active, "desktop owner releases the candidate once");
        Require(!encyclopediaView.HasBook && encyclopediaView.Page is null && !encyclopediaView.IsVisible,
            "disposing an owner with an open book clears private content");
        Require(owner.PrepareEncyclopedia() is null, "disposed desktop owner publishes no Civilopedia context");
        Require(owner.PrepareEncyclopediaPages() is null && encyclopediaReads == 4, "disposal never invokes page content");
        Require(fixture.SourceRuntime.Active, "source owner remains live");
        window.Close();
        var beforeCancel = fixture.SourcePlayer.ObserveSinglePlayer();
        var cancelledPresentation = new SinglePlayerDesktopPresentation();
        using var cancelled = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = cancelledPresentation.Create },
            cancelledPresentation, "cancelled.oc2save", _ => throw new InvalidOperationException(), () => ++released);
        Require(!cancelled.Ready && cancelled.Player is null, "cancelled candidate never became installable");
        cancelled.ConfigureEncyclopedia(_ => throw new InvalidOperationException("Stopped owner invoked content"));
        cancelled.Answer(cancelled.Access!, false, null);
        Require(!cancelled.Stopped && cancelled.Access is not null && cancelled.PrepareEncyclopedia() is null && cancelled.PrepareEncyclopediaPages() is null,
            "declining authentication keeps the gate closed without stopping the candidate");
        cancelled.Dispose();
        Require(released == 2 && fixture.SourcePlayer.ObserveSinglePlayer() == beforeCancel && !fixture.TargetRuntime.Active,
            "cancelling authentication preserves the running source and releases candidate resources");
        File.WriteAllText(Path.Combine(output, "desktop-hotseat-owner.json"),
            JsonSerializer.Serialize(new { passed = true, authentication = true, timerExpiry = true, throneTimer, nextSeat = 2, cancelledCandidate = true }));
        File.WriteAllText(Path.Combine(output, "desktop-hotseat-owner.identity.json"),
            ApplicationIdentity.Read(typeof(DesktopHotseatOwnerChecks).Assembly, typeof(FoundationSuite).Assembly));

        void Layout() { view.Measure(new(1200, 850)); view.Arrange(new(0, 0, 1200, 850)); }
        void Snapshot(string name)
        {
            view.InvalidateMeasure(); view.InvalidateArrange(); Layout();
            Dispatcher.UIThread.RunJobs(); view.Activate(); Layout();
            using var bitmap = new RenderTargetBitmap(new(1200, 850), new(96, 96));
            bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
        }
    }
    private static void RunFor(int milliseconds)
    { using var stop = new CancellationTokenSource(milliseconds); Dispatcher.UIThread.MainLoop(stop.Token); }
    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void Require(bool value, string message)
    { if (!value) { throw new InvalidOperationException(message); } }
}
