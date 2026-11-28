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
}
