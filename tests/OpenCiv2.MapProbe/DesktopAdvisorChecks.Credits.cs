using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int CreditsActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        string root = Path.Combine(Path.GetTempPath(), "oc2-credits-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        ClassicGameplayResources resources;
        try
        {
            foreach (string name in new[] { "CREDITS", "MPCREDITS", "FCREDITS" })
                File.WriteAllText(Path.Combine(root, name + ".FRE"), "@CREDITS\n^Café authors\n\nLiteral ^ %STRING0\nrepeat\nrepeat\n", Encoding.Latin1);
            resources = ClassicGameplayResources.Capture(new(root), new(root, root, root, "FRE"), "GAME", new(), root, root);
            resources = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(resources));
        }
        finally { Directory.Delete(root, true); }
        FoundationSuite.WithOrdinaryOwner((game, runtime) => Check(game, runtime, false));
        FoundationSuite.WithNativeCreditsOwner((game, runtime) => Check(game, runtime, true));
        Hotseat();
        return checks;

        void Check(SinglePlayerGame game, SessionRuntime runtime, bool native)
        {
            using var painter = new MapPainter(atlas, fonts); var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
            DesktopEncyclopedia.Attach(owner, () => native ? throw new InvalidOperationException("Native credits must not read classic resources") : resources);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate();
            var credits = view.GetLogicalDescendants().OfType<CreditsView>().Single();
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var gameplay = runtime.GameplayRandom.Capture(); var random = runtime.PresentationRandom.Capture();
            ulong cursor = owner.Player.SubmissionCursor;
            Click(Find(view, "single-player.credits"));
            Require(credits.IsVisible && credits.Document?.Id == "base" && credits.Diagnostic is null, "About opens selected base credits");
            Require(credits.Document!.Blocks[0].Text == (native ? "Independent authors" : "Café authors"), "authored source is retained after source removal");
            Require(credits.Document.Blocks[2].Text.Contains("%STRING0", StringComparison.Ordinal), "credit text remains literal");
            for (int i = 0; i < 5; ++i) { view.Tick(); view.Activate(); }
            Require(credits.Document is not null && owner.Player.SubmissionCursor == cursor, "credits polling does not submit an advance or game action");
            foreach (string id in credits.Pages!.Ids)
            {
                Click(Find(view, "credits.select." + id));
                Require(credits.Document?.Id == id || !native && id == "scenarios" && credits.Document is null && credits.Diagnostic is not null,
                    "each identity uses its selected document or explicit absence");
            }
            Click(Find(view, "credits.select.base"));
            window.Width = view.Width = 1000; window.Height = view.Height = 800;
            view.Measure(new(1000, 800)); view.Arrange(new(0, 0, 1000, 800)); view.UpdateLayout(); Dispatcher.UIThread.RunJobs();
            using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, native ? "credits-native.png" : "credits-classic.png"), PngBitmapEncoderOptions.Default); }
            Click(Find(view, "credits.close")); Require(!credits.IsVisible && credits.Pages is null && credits.Document is null, "Close releases selected credit content");
            Click(Find(view, "single-player.credits"));
            credits.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
            Require(!credits.IsVisible && credits.Pages is null, "Escape completes credits without a command");
            Require(before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                && gameplay == runtime.GameplayRandom.Capture() && random == runtime.PresentationRandom.Capture()
                && owner.Player.SubmissionCursor == cursor, "browsing, repaint and both completion paths preserve world, RNG and command cursor");
            if (!native)
            {
                string saves = Path.Combine(Path.GetTempPath(), "oc2-credits-save-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(saves);
                try
                {
                    byte[] image = DesktopSinglePlayerSaveCodec.Encode(new(game.CaptureNativeOwner(), presentation.Capture(), resources, false, new([])));
                    using var restored = DesktopSinglePlayerPersistence.Load(image, saves, new(), null, null, default, null, null)!;
                    Require(restored.PrepareCreditsPages()!.Read("base")!.Blocks[0].Text == "Café authors",
                        "cold desktop save restoration binds captured credits after source removal");
                    Require(restored.CanSaveNative && restored.SaveNative() == CoreSaveStatus.Success, "restored credits resource envelope can be saved again");
                }
                finally { Directory.Delete(saves, true); }
            }
            credits.Open(new(owner.Player.Identity, new(["base", "failed"]), id => id == "base" ? new(id, new([])) : throw new IOException("fixture failure")));
            Require(credits.Document is { Blocks.Count: 0 } && credits.Diagnostic is null, "empty selected document is distinct from failure");
            Click(Find(view, "credits.select.failed"));
            Require(credits.Document is null && credits.Diagnostic!.Contains("fixture failure", StringComparison.Ordinal), "failed selection clears earlier document and reports its cause");
            Click(Find(view, "credits.close"));
            Click(Find(view, "single-player.credits")); window.Close();
            Require(!credits.IsVisible && credits.Pages is null, "detaching releases About content");
            owner.Dispose(); Require(owner.PrepareCreditsPages() is null, "disposed owner exposes no credits source");
        }
        void Hotseat()
        {
            using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
            using var painter = new MapPainter(atlas, fonts); var presentation = new SinglePlayerDesktopPresentation();
            var state = new HotseatDesktopState(fixture.Saved, new(fixture.Saved.View.Cursor, null, null, null, null, false, null, false, false),
                new(2, 0, 30, true, true, true, 100));
            using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = presentation.Create }, presentation,
                "unused", _ => CoreSaveStatus.Success, () => { });
            int reads = 0; DesktopEncyclopedia.Attach(owner, () => { ++reads; return resources; });
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            var credits = view.GetLogicalDescendants().OfType<CreditsView>().Single();
            Require(owner.PrepareCreditsPages() is null && reads == 0, "authentication gate does not invoke credits provider");
            owner.Answer(owner.Access!, true, "Secret"); view.Activate(); owner.MarkInstalled();
            var about = OpenClassicMenu(view, "PEDIA", 0x9f0);
            Require(!about.IsEnabled, "P05 disables About in hotseat");
            var localCredits = OpenMenuAction(view, "credits");
            Require(localCredits.IsEnabled, "authenticated seat retains supplemental access to credits");
            ClickMenuItem(localCredits);
            Require(credits.IsVisible && credits.Pages?.Observer.Observer.Value == 1, "authenticated seat can open credits");
            ulong cursor = owner.Player!.SubmissionCursor;
            for (int i = 0; i < 5; ++i) view.Tick(false);
            Require(credits.IsVisible && owner.Player.SubmissionCursor == cursor, "credits hold the hotseat input boundary");
            using (var stop = new CancellationTokenSource(1800)) Dispatcher.UIThread.MainLoop(stop.Token);
            Require(!credits.IsVisible && credits.Pages is null && !fixture.TargetRuntime.World.PlayerPhaseActive,
                "native deadline closes credits without a gameplay pump");
            window.Close();
        }
    }
}
