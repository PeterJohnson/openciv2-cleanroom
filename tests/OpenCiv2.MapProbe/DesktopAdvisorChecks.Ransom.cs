using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int NativeRansomActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (bool pay in new[] { false, true })
            FoundationSuite.WithNativeRansomOwner((game, runtime) =>
            {
                NativeScenarioOwnerState? saved = null;
                var live = Run(game, runtime, "live");
                FoundationSuite.WithRestoredNativeOwnerState(saved!, (restored, state) =>
                {
                    var resumed = Run(restored.Game, state, "restored");
                    Require(live.Prompt == resumed.Prompt && live.World.SequenceEqual(resumed.World)
                        && live.Gameplay == resumed.Gameplay && live.Presentation == resumed.Presentation,
                        "native ransom desktop Save before the encounter restores identical completion and both random streams");
                });

                (string Prompt, byte[] World, RandomCheckpoint Gameplay, RandomCheckpoint Presentation) Run(
                    SinglePlayerGame current, SessionRuntime state, string profile)
                {
                    string file = Path.Combine(output, $"native-ransom-{pay}-{profile}.oc2owner");
                    int saves = 0;
                    var presentation = new SinglePlayerDesktopPresentation();
                    using var owner = new SinglePlayerDesktopGame(current, () =>
                    {
                        File.WriteAllBytes(file, NativeScenarioOwnerStateCodec.Encode(current.CaptureNativeScenarioOwner()));
                        if (profile == "live" && saves == 0)
                            saved = NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(file));
                        ++saves; return CoreSaveStatus.Success;
                    }, file, presentation);
                    using var painter = new MapPainter(atlas, fonts);
                    var view = new SinglePlayerView(owner, presentation, painter, false);
                    var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
                    Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(Find(view, "single-player.save").IsEnabled, "settled native ransom owner exposes Save");
                    Click(Find(view, "single-player.save"));
                    Require(saves == 1 && NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(file)).PendingPlayerCommand is null,
                        "actual desktop Save writes a settled native owner with its archived ransom catalog");
                    Click(Find(view, "single-player.end"));
                    for (int i = 0; i < 2000; ++i)
                    {
                        view.Tick();
                        if (!dialog.IsVisible) continue;
                        if (dialog.Prompt.StartsWith("Native ransom ", StringComparison.Ordinal)) break;
                        ReplyOther();
                    }
                    Require(dialog.IsVisible && dialog.Prompt.Contains("%STRING0\n\nPay ", StringComparison.Ordinal)
                        && dialog.Prompt.Contains("Ransom Harbor", StringComparison.Ordinal), "actual barbarian turn displays literal native ransom prose and live demand");
                    string prompt = dialog.Prompt;
                    int actor = current.Player.Identity.Observer.Value;
                    Require(dialog.Model!.Spec.Recipient == current.Player.Identity.Participant, "ransom is private to the human victim");
                    Require(!Find(view, "single-player.save").IsEnabled && !current.CanCaptureNativeScenarioOwner,
                        "unsupported pending barbarian turn remains unsavable");
                    byte[] world = NativeWorldCodec.Encode(state.World, state.Process);
                    var gameplay = state.GameplayRandom.Capture(); var cosmetic = state.PresentationRandom.Capture();
                    for (int i = 0; i < 3; ++i) view.Tick(false);
                    Require(world.SequenceEqual(NativeWorldCodec.Encode(state.World, state.Process))
                        && gameplay == state.GameplayRandom.Capture() && cosmetic == state.PresentationRandom.Capture(), "ransom repaint preserves world and both random streams");
                    view.Width = 1000; view.Height = 800; view.Measure(new(1000, 800)); view.Arrange(new(0, 0, 1000, 800));
                    view.UpdateLayout(); Dispatcher.UIThread.RunJobs();
                    using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                    { bitmap.Render(view); bitmap.Save(Path.Combine(output, $"native-ransom-{pay}-{profile}.png"), PngBitmapEncoderOptions.Default); }
                    Click(dialog.Choices[pay ? 1 : 0]);
                    for (int i = 0; i < 2000; ++i)
                    {
                        view.Tick();
                        if (dialog.IsVisible) ReplyOther();
                        if (!current.Busy && current.Player.ObserveSinglePlayer()!.CanAct) break;
                    }
                    Require(!current.Busy && current.Player.ObserveSinglePlayer()!.CanAct, "ransom round returns to human input");
                    Require(state.World.Entities.Cities.Storage[1].Owner.Value == (pay ? actor : 0),
                        "Pay preserves the city; Refuse follows actual barbarian conquest");
                    if (pay) Require(!state.World.Entities.Units.Storage[0].Token.Occupied, "payment removes the nearby barbarian actor once");
                    Require(Find(view, "single-player.save").IsEnabled, "finished ransom round restores Save");
                    Click(Find(view, "single-player.save"));
                    Require(saves == 2 && NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(file)).PendingPlayerCommand is null,
                        "post-ransom desktop Save retains the settled result");
                    window.Close();
                    return (prompt, NativeWorldCodec.Encode(state.World, state.Process), state.GameplayRandom.Capture(), state.PresentationRandom.Capture());

                    void ReplyOther()
                    {
                        var spec = dialog.Model!.Spec;
                        int value = spec.Options?.FirstOrDefault(o => o.Label == "Close council")?.Value ?? spec.DefaultChoice ?? spec.Choices[0];
                        Click(dialog.Choices[value]);
                    }
                }
            });
        return checks;
    }
}
