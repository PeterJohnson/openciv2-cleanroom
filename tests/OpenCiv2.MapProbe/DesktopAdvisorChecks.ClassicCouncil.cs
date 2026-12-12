using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int ClassicCouncilActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        byte[]? movie = Environment.GetEnvironmentVariable("OC2_TEST_COUNCIL_VIDEO") is { } videoPath ? File.ReadAllBytes(videoPath) : null;
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        string root = Path.Combine(Path.GetTempPath(), "oc2-classic-council-" + Guid.NewGuid().ToString("N"));
        string home = Path.Combine(root, "home"), scenario = Path.Combine(root, "scenario"), saves = Path.Combine(root, "saves");
        Directory.CreateDirectory(home); Directory.CreateDirectory(scenario); Directory.CreateDirectory(saves);
        try
        {
            for (int era = 0; era < 3; ++era)
            {
                string text = string.Concat(Enum.GetValues<CouncilAdvisor>().SelectMany(advisor =>
                    Enumerable.Range(1, CouncilContentNames.OpinionCount(advisor)).Select(opinion =>
                        $"@{"MSTFA"[(int)advisor]}{opinion.ToString(CultureInfo.InvariantCulture)}\n9,-2,Home {era} {advisor}: Caf\xe9 ^ %STRING0\nR5,S,10,11,Science response\nE\n")));
                if (movie is not null) text = text.Replace("9,-2,", "0,3,", StringComparison.Ordinal).Replace("10,11,", "0,3,", StringComparison.Ordinal);
                File.WriteAllText(Path.Combine(home, $"COUNCIL{era}.FRE"), text, Encoding.Latin1);
                if (movie is not null)
                { Directory.CreateDirectory(Path.Combine(home, "VIDEO")); File.WriteAllBytes(Path.Combine(home, "VIDEO", $"COUNCIL{era}.AVI"), movie); }
                string custom = string.Concat(Enumerable.Range(1, 7).Select(opinion =>
                    $"@M{opinion.ToString(CultureInfo.InvariantCulture)}\n1,2,Scenario military {era}\nE\n"));
                File.WriteAllText(Path.Combine(scenario, $"COUNCIL{era}.FRE"), custom, Encoding.Latin1);
            }
            var resources = ClassicGameplayResources.Capture(new(root), new(root, scenario, home, "FRE"), "GAME", new(), scenario, home);
            Directory.Delete(home, true); Directory.Delete(scenario, true);
            FoundationSuite.WithOrdinaryOwner((game, runtime) =>
            {
                runtime.World.Civilizations[game.Player.Identity.Observer.Value].Government = Government.Monarchy;
                var image = DesktopSinglePlayerSaveCodec.Encode(new(game.CaptureNativeOwner(), new SinglePlayerDesktopPresentation().Capture(), resources, false, new([])));
                Check(image, false);
            });
            using var hotseat = new FoundationSuite.DesktopHotseatOwnerFixture();
            var state = new HotseatDesktopState(hotseat.Saved, new SinglePlayerDesktopPresentation().Capture() with { Cursor = hotseat.Saved.View.Cursor }, new(0, 0, 0, false, false, false, 0));
            Check(DesktopHotseatSaveCodec.Encode(new(state, resources, false)), true);
        }
        finally { Directory.Delete(root, true); }
        return checks;

        IDesktopGame Load(byte[] image, bool hotseat, SinglePlayerDesktopPresentation presentation)
        {
            if (!hotseat)
                return DesktopSinglePlayerPersistence.Load(image, saves, presentation, null, null, default, null, null)!;
            var owner = DesktopHotseatPersistence.Load("unused", saves, presentation, null, null, default, image)!;
            Require(owner.Player is null && owner.Decision is null, "classic council archive remains concealed before authentication");
            return owner;
        }
        void Authenticate(IDesktopGame game)
        {
            if (game is not HotseatDesktopGame owner) return;
            owner.Answer(owner.Access!, true, "Secret"); owner.MarkInstalled();
            Require(owner.Player is not null, "classic council owner authenticates its original seat");
        }
        void Check(byte[] image, bool hotseat)
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = Load(image, hotseat, presentation);
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false, videoPlayer: movie is null ? null : new TrackedVideo());
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show();
            Dispatcher.UIThread.RunJobs(); Authenticate(owner); if (!hotseat) view.AttachAutomation(null); view.Activate();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Click(Find(view, "single-player." + LocalGameplaySession.Council));
            for (int i = 0; i < 100 && !dialog.IsVisible; ++i) view.Tick(false);
            Require(dialog.IsVisible && dialog.Prompt.Contains("Scenario military", StringComparison.Ordinal), "actual desktop owner binds captured scenario council text");
            if (movie is not null)
            {
                var video = view.GetLogicalDescendants().OfType<CouncilVideoView>().Single(); WaitVideo(() => video.Frames > 0);
                Require(video.HasImage, "captured classic AVI renders after original directories were removed"); Click(video.Skip);
            }
            foreach (int advisor in new[] { 1, 2, 3, 4 })
            {
                Click(dialog.Choices[advisor]); view.Tick(false);
                Require(dialog.Prompt.Contains("Café ^ %STRING0", StringComparison.Ordinal), "missing scenario sections use captured selected-language home captions literally");
            }
            var before = Snapshot(owner);
            Click(dialog.Choices[1]); view.Tick(false);
            Require(Same(before, Snapshot(owner)), "cached category navigation repeats neither appraisal nor random draws");
            if (movie is not null) WaitVideo(() => view.GetLogicalDescendants().OfType<CouncilVideoView>().Single().Frames > 0);
            Dispatcher.UIThread.RunJobs();
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, hotseat ? "classic-hotseat-council.png" : "classic-authored-council.png"), PngBitmapEncoderOptions.Default); }
            Require(owner is SinglePlayerDesktopGame single ? single.SaveNative() == CoreSaveStatus.Success : ((HotseatDesktopGame)owner).SaveNative() == CoreSaveStatus.Success,
                "pending classic council saves through the real desktop transaction");
            var resumedPresentation = new SinglePlayerDesktopPresentation();
            using var resumed = Load(File.ReadAllBytes(Path.Combine(saves, hotseat ? "Hotseat-Loaded.oc2save" : "Single-Loaded.oc2save")), hotseat, resumedPresentation);
            var resumedView = new SinglePlayerView(resumed, resumedPresentation, painter, false, videoPlayer: movie is null ? null : new TrackedVideo());
            var resumedWindow = new Window { Width = 1100, Height = 850, Content = resumedView }; resumedWindow.Show();
            Dispatcher.UIThread.RunJobs(); Authenticate(resumed); if (!hotseat) resumedView.AttachAutomation(null); resumedView.Activate();
            Require(Same(before, Snapshot(resumed)), "cold desktop restore retains world and both RNGs without the source directory");
            var restoredDialog = resumedView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            for (int i = 0; i < 100 && !restoredDialog.IsVisible; ++i) resumedView.Tick(false);
            Require(restoredDialog.IsVisible && restoredDialog.Prompt == dialog.Prompt, "cold desktop restore follows the retained classic council prompt");
            if (movie is not null)
            {
                var video = resumedView.GetLogicalDescendants().OfType<CouncilVideoView>().Single(); WaitVideo(() => video.Frames > 0);
                Require(video.HasImage, "cold-restored private classic council plays its retained AVI bytes"); Click(video.Skip);
            }
            Click(restoredDialog.Choices[0]); resumedView.Tick(false);
            Require(restoredDialog.Prompt.Contains("Scenario military", StringComparison.Ordinal) && Same(before, Snapshot(resumed)), "restored category cache preserves authored choices and prior effects");
            Click(restoredDialog.Choices[5]); resumedView.Tick(false);
            Require(!restoredDialog.IsVisible, "restored classic council closes through the actual view");
            resumedWindow.Close(); window.Close();
        }
        static (byte[] World, byte[] Gameplay, byte[] Presentation) Snapshot(IDesktopGame owner)
        {
            byte[] image = owner is SinglePlayerDesktopGame single
                ? NativeSinglePlayerOwnerStateCodec.Encode(single.Game.CaptureNativeOwner())
                : NativeHotseatOwnerStateCodec.Encode(((HotseatDesktopGame)owner).CaptureNative().Engine);
            int offset = image.AsSpan().StartsWith("OC2ONE12"u8) ? 8
                : image.AsSpan().StartsWith("OC2HOT11"u8) ? 11 : throw new InvalidOperationException("Expected pending council envelope");
            byte[] Block()
            {
                int length = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(offset)); offset += 4;
                byte[] value = image.AsSpan(offset, length).ToArray(); offset += length; return value;
            }
            return (Block(), Block(), Block());
        }
        static bool Same((byte[] World, byte[] Gameplay, byte[] Presentation) a, (byte[] World, byte[] Gameplay, byte[] Presentation) b)
            => a.World.SequenceEqual(b.World) && a.Gameplay.SequenceEqual(b.Gameplay) && a.Presentation.SequenceEqual(b.Presentation);
    }
}
