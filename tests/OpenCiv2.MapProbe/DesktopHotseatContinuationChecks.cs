using System.Runtime.ExceptionServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;

/// <summary>Exercise a generated graphical regression's captured native input
/// through its next real handoff, with test-only exception diagnostics.</summary>
internal static class DesktopHotseatContinuationChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output, string path)
    {
        string password = Environment.GetEnvironmentVariable("OC2_HOTSEAT_TEST_PASSWORD")
            ?? throw new ArgumentException("Supply the fixture password with OC2_HOTSEAT_TEST_PASSWORD");
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Directory.CreateDirectory(output);
        string storage = Path.Combine(Path.GetTempPath(), "oc2-hotseat-continuation-" + Guid.NewGuid().ToString("N"));
        var errors = new List<string>();
        void Observe(object? sender, FirstChanceExceptionEventArgs args)
        {
            if (errors.Count < 32 && args.Exception.StackTrace?.Contains("OpenCiv2", StringComparison.Ordinal) == true)
            { errors.Add(args.Exception.ToString()); }
        }
        try
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = DesktopHotseatPersistence.Load(path, storage, presentation, null, null, CancellationToken.None) ?? throw new Exception("Expected native hotseat candidate");
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, pinnedFonts: false, cancelLoad: () => { });
            var window = new Window { Width = 1200, Height = 850, Content = view };
            window.Show(); Dispatcher.UIThread.RunJobs();
            owner.Answer(owner.Access!, true, password);
            if (!owner.Ready) { throw new InvalidOperationException("Fixture authentication failed"); }
            owner.MarkInstalled();
            AppDomain.CurrentDomain.FirstChanceException += Observe;
            view.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "single-player.end")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (int i = 0; i < 100000 && !owner.Stopped && owner.Handoff is not { ReadyForReply: true, Human: true }; ++i)
            {
                if (owner.Handoff is { ReadyForReply: true } handoff) { owner.Answer(handoff, true, ""); }
                else if (!owner.AdvanceOne()) { break; }
            }
            AppDomain.CurrentDomain.FirstChanceException -= Observe;
            using var snapshot = JsonDocument.Parse(view.Snapshot());
            File.WriteAllText(Path.Combine(output, "continuation.json"), JsonSerializer.Serialize(new
            { passed = !owner.Stopped && owner.Handoff is { ReadyForReply: true, Human: true }, failure = owner.Failure, errors, state = snapshot.RootElement }));
            if (owner.Stopped || owner.Handoff is not { ReadyForReply: true, Human: true })
            { throw new InvalidOperationException(owner.Failure + "\n" + string.Join('\n', errors)); }
            File.WriteAllText(Path.Combine(output, "continuation.identity.json"), ApplicationIdentity.Read(typeof(DesktopHotseatContinuationChecks).Assembly,
                typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly, typeof(ClassicStorage).Assembly, typeof(ClassicGameplayResources).Assembly));
            window.Close();
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= Observe;
            if (Directory.Exists(storage)) { Directory.Delete(storage, true); }
        }
    }

    // Opt-in exchange with an external installation. Keep its files outside the tree.
    internal static void Exchange(AssetAtlas atlas, PinnedFonts fonts, string output, string path)
    {
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(output);
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        var presentation = new SinglePlayerDesktopPresentation();
        int prompts = 0;
        Task<SetupReply> Choose(SetupPrompt prompt)
        {
            if (++prompts > 50) throw new InvalidOperationException("Repeated setup prompt " + prompt.Id);
            int choice = prompt.Id == "hotseat-count" ? prompt.Options.Single(o => o.Label == "2").Id
                : prompt.Options.FirstOrDefault()?.Id ?? 0;
            return Task.FromResult(new SetupReply(choice, (prompt.Fields ?? []).ToDictionary(f => f.Id, f => f.Value),
                (prompt.Checks ?? []).ToDictionary(c => c.Id, c => c.Value)));
        }
        using var owner = (Directory.Exists(path)
            ? GeneratedHotseatGame.Start(new(path, 99, false, Hotseat: true), output, presentation, Choose, CancellationToken.None, GameplayContent.Builtin, null)
            : LoadedHotseatGame.Start(new(Path.GetDirectoryName(path)!, 99, false, LoadPath: path, Hotseat: true),
            output, presentation, CancellationToken.None, null, null, _ => throw new InvalidOperationException("Unexpected setup prompt")))
            ?? throw new InvalidOperationException("Classic hotseat load failed");
        using var painter = new MapPainter(atlas, fonts);
        var view = new SinglePlayerView(owner, presentation, painter, false, cancelLoad: () => { });
        var window = new Window { Width = 1200, Height = 850, Content = view };
        window.Show(); Dispatcher.UIThread.RunJobs();
        Control? Find(string id) => DesktopMenuInput.Find(view, id) ?? view.GetLogicalDescendants().OfType<Control>().SingleOrDefault(c => AutomationProperties.GetAutomationId(c) == id);
        void Tick() { for (int i = 0; i < 10; ++i) { view.Tick(); Dispatcher.UIThread.RunJobs(); } }
        void Click(string id)
        {
            if (Find(id) is MenuItem { IsEnabled: true, IsVisible: true } item) { DesktopMenuInput.Invoke(item); Tick(); return; }
            if (Find(id) is not Button { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } button)
                throw new InvalidOperationException("Unavailable control " + id);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Tick();
        }
        string? password = Environment.GetEnvironmentVariable("OC2_HOTSEAT_TEST_PASSWORD");
        void Answer(string? value)
        {
            if (Find("hotseat.password") is TextBox input) input.Text = value ?? throw new InvalidOperationException("Supply the fixture password");
            if (Find("hotseat.confirmation") is TextBox confirmation) confirmation.Text = value;
            Click("hotseat.continue");
        }
        bool installed = false;
        for (int i = 0; i < 100 && !owner.Stopped; ++i)
        {
            Tick();
            if (owner.Ready && !installed) { view.AttachAutomation(null); owner.MarkInstalled(); installed = true; }
            if (owner.CanSave && owner.Player?.ObserveSinglePlayer()?.CanAct == true) break;
            if (owner.Access?.IncorrectPassword == true || owner.Handoff?.Decision?.IncorrectPassword == true)
                throw new InvalidOperationException("Fixture password rejected");
            if (Find("hotseat.continue") is { IsEffectivelyVisible: true }) Answer(password);
            else if (view.GetLogicalDescendants().OfType<InteractionDialogView>().Single() is { IsVisible: true } dialog)
                dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        if (!owner.CanSave || owner.Player is not { } player) throw new InvalidOperationException("No playable input " + owner.Failure);
        var play = player.ObserveSinglePlayer()!;
        bool timer = Environment.GetEnvironmentVariable("OC2_HOTSEAT_TEST_TIMER") == "1";
        if (timer)
        {
            Click("single-player.timer");
            if (owner.CanSave) throw new InvalidOperationException("Timer chooser must suspend Save");
            ((ComboBox)Find("hotseat.timer")!).SelectedIndex = 6;
            Click("hotseat.continue");
            ((TextBox)Find("hotseat.timer")!).Text = "9";
            Click("hotseat.continue");
            ((TextBox)Find("hotseat.timer")!).Text = "113";
            Click("hotseat.continue");
            if (owner.ReplayTimerState is not { Seconds: 113, Registered: true, Shown: true })
                throw new InvalidOperationException("Accepted custom timer did not start");
            if (Find("single-player.toggle-mode")!.IsEnabled) throw new InvalidOperationException("No implicit host allowance");
            owner.MenuModeOverride = () => true;
            Tick();
            Click("single-player.toggle-mode");
            Click("hotseat.decline");
            if (!owner.ReplayTimerState.Registered) throw new InvalidOperationException("Decline stopped the timer");
            Click("single-player.toggle-mode");
            Click("hotseat.confirm");
            if (owner.ReplayTimerState.Registered || owner.Game.ModeStatus(player) is not { Enabled: true, EverCheated: true }
                || !owner.Profile()!.Contains("Unlimited", StringComparison.Ordinal))
                throw new InvalidOperationException("Mode did not suspend the timer");
            Click("single-player.toggle-mode");
            if (!owner.Profile()!.Contains("113 seconds", StringComparison.Ordinal) || !owner.ReplayTimerState.Registered)
                throw new InvalidOperationException("Mode did not restore the accepted limit");
            owner.MenuModeOverride = null;
            Click("single-player.timer");
            if (owner.ReplayTimerState.Registered) throw new InvalidOperationException("Chooser did not stop timer");
            Click("hotseat.cancel");
            if (owner.ReplayTimerState is not { Seconds: 113, Registered: true })
                throw new InvalidOperationException("Cancel did not resume timer");
            Click("single-player.timer");
            ((ComboBox)Find("hotseat.timer")!).SelectedIndex = 0;
            Click("hotseat.continue");
            if (!owner.CanSave || owner.ReplayTimerState.Shown || owner.ReplayTimerState.Registered)
                throw new InvalidOperationException("Disabling the timer must remove the caption and scheduler");
        }
        if (Environment.GetEnvironmentVariable("OC2_HOTSEAT_NEW_PASSWORD") is { } replacement)
        {
            Click("single-player.password"); Answer(password); Answer(replacement); Answer(null);
        }
        Click("single-player.save");
        if (!File.Exists(owner.SavePath)) throw new InvalidOperationException("HOT save failed");
        Click("single-player.end");
        for (int i = 0; i < 200 && !owner.Stopped && owner.Handoff is not { ReadyForReply: true }; ++i) Tick();
        if (owner.Player is not null || owner.Handoff is not { ReadyForReply: true })
            throw new InvalidOperationException("Did not reach the next handoff " + owner.Failure);
        File.WriteAllText(Path.Combine(output, "exchange.json"), JsonSerializer.Serialize(new
        { passed = true, timer, play.Turn, play.Ruler, play.Gold, handoff = owner.Handoff.Civilization }));
        File.WriteAllText(Path.Combine(output, "exchange.identity.json"), ApplicationIdentity.Read(typeof(DesktopHotseatContinuationChecks).Assembly,
            typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
        window.Close();
    }
}
