using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int AuthoredThroneActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        string root = Path.Combine(Path.GetTempPath(), "oc2-throne-text-" + Guid.NewGuid().ToString("N"));
        string home = Path.Combine(root, "home"), scenario = Path.Combine(root, "scenario"), saves = Path.Combine(root, "saves");
        Directory.CreateDirectory(home); Directory.CreateDirectory(scenario); Directory.CreateDirectory(saves);
        try
        {
            File.WriteAllText(Path.Combine(scenario, "GAME.FRE"), "@THRONE\nCafé, ^ %STRING0 from the selected source.\n@END\n", Encoding.Latin1);
            File.WriteAllText(Path.Combine(home, "GAME.FRE"), "@ADDTOTHRONE\nChoose an improvement for your throne room.\n@END\n", Encoding.Latin1);
            var resources = ClassicGameplayResources.Capture(new(root), new(root, scenario, home, "FRE"), "GAME", new(), scenario, home);
            Directory.Delete(home, true); Directory.Delete(scenario, true);
            FoundationSuite.WithThroneReadyOwner((game, _) =>
            {
                byte[] image = DesktopSinglePlayerSaveCodec.Encode(new(game.CaptureNativeOwner(), new SinglePlayerDesktopPresentation().Capture(), resources, false, new([])));
                foreach (bool cancel in new[] { false, true }) Check(image, cancel);
            });
        }
        finally { Directory.Delete(root, true); }
        return checks;

        void Check(byte[] image, bool cancel)
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = DesktopSinglePlayerPersistence.Load(image, saves, presentation, null, null, default, null, null)!;
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
            Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            var before = owner.ReadThrone()!.Room;
            Click(Find(view, "single-player.end"));
            for (int i = 0; i < 1000 && !dialog.Prompt.StartsWith("Throne room", StringComparison.Ordinal); ++i)
            {
                if (dialog.IsVisible) Click(dialog.Choices.TryGetValue(1, out var proceed) ? proceed : dialog.Choices.First().Value);
                view.Tick();
            }
            Require(dialog.IsVisible && dialog.Prompt.Contains("Café, ^ %STRING0 from the selected source. ", StringComparison.Ordinal)
                && dialog.Prompt.Contains("Choose an improvement for your throne room. ", StringComparison.Ordinal),
                "actual global turn displays captured scenario/home throne fragments after source removal: " + dialog.Prompt + " / " + view.Snapshot());
            var progress = owner.ReadThrone()!.Room;
            Require(progress.Progress == before.Progress + 1 && progress.Pieces.SequenceEqual(before.Pieces), "progress precedes selection without upgrading a piece");
            string prompt = dialog.Prompt;
            window.Width = view.Width = 1000; window.Height = view.Height = 800;
            view.InvalidateMeasure(); view.InvalidateArrange();
            Dispatcher.UIThread.RunJobs(); view.Activate();
            view.Measure(new(1000, 800)); view.Arrange(new(0, 0, 1000, 800));
            Dispatcher.UIThread.RunJobs();
            view.Measure(new(1000, 800)); view.Arrange(new(0, 0, 1000, 800));
            view.UpdateLayout(); Dispatcher.UIThread.RunJobs();
            Require(dialog.Bounds.Width > 0 && dialog.Bounds.Height > 0, "throne dialog has a rendered layout");
            using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, cancel ? "throne-cancel.png" : "throne-upgrade.png"), PngBitmapEncoderOptions.Default); }
            view.Tick(); view.Activate();
            Require(dialog.Prompt == prompt && owner.ReadThrone()!.Room.Progress == progress.Progress, "painting and polling do not reread text or award progress");
            int chosen = dialog.Choices.Keys.First();
            Require(chosen < 8, "initial room exposes piece identities");
            if (cancel) Click(dialog.Choices[-1]); else Click(dialog.Choices[chosen]);
            for (int i = 0; i < 1000 && !owner.CanSaveNative; ++i)
            {
                view.Tick();
                if (dialog.IsVisible && !dialog.Prompt.StartsWith("Throne room", StringComparison.Ordinal)) Click(dialog.Choices.First().Value);
            }
            Require(owner.ReadThrone() is not null, "upgrade completion retains a live player: " + view.Snapshot());
            var after = owner.ReadThrone()!.Room;
            Require(after.Progress == progress.Progress && after.Pieces[chosen] == before.Pieces[chosen] + (cancel ? 0 : 1),
                "accepted selection commits once and cancellation retains only earned progress");
            Require(owner.CanSaveNative && owner.SaveNative() == CoreSaveStatus.Success, "completed upgrade round saves through the real desktop transaction");
            using var restored = DesktopSinglePlayerPersistence.Load(File.ReadAllBytes(Path.Combine(saves, "Loaded.oc2save")), saves,
                new SinglePlayerDesktopPresentation(), null, null, default, null, null)!;
            var retained = restored.ReadThrone()!.Room;
            Require(retained.Progress == after.Progress && retained.Pieces.SequenceEqual(after.Pieces) && retained.Overlays.SequenceEqual(after.Overlays),
                "cold native restore retains accepted piece/progress state after original text removal");
            window.Close();
        }
    }
}
