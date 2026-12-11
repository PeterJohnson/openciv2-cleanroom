using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    // P05 Appendix B identities; these expectations do not use the production mapping.
    private static readonly (string Group, int Command, AdvisorKind Kind)[] ClassicReportRoutes =
    [
        ("ADVISORS", 0x501, AdvisorKind.CityStatus), ("ADVISORS", 0x502, AdvisorKind.Military),
        ("ADVISORS", 0x504, AdvisorKind.Attitudes), ("ADVISORS", 0x505, AdvisorKind.Trade),
        ("ADVISORS", 0x506, AdvisorKind.Science), ("ADVISORS", 0x508, AdvisorKind.Casualties),
        ("WORLD", 0x601, AdvisorKind.Wonders), ("WORLD", 0x602, AdvisorKind.TopCities),
        ("WORLD", 0x605, AdvisorKind.Demographics)
    ];
    private static readonly (int Command, EncyclopediaKind Kind)[] ClassicPediaRoutes =
    [
        (0x901, EncyclopediaKind.Advance), (0x903, EncyclopediaKind.Improvement),
        (0x905, EncyclopediaKind.Wonder), (0x907, EncyclopediaKind.Unit),
        (0x909, EncyclopediaKind.Government), (0x90b, EncyclopediaKind.Terrain),
        (0x90d, EncyclopediaKind.Concept)
    ];
    private static string ClassicInformationDescribe => string.Concat(new[]
        { "ADVANCE", "IMPROVEMENT", "WONDER", "UNIT", "GOVERNMENT", "TERRAIN" }
        .Select(section => "@@" + section + "_INDEX\n" + (section == "IMPROVEMENT" ? "-1\n" : "") + "0\n-2\n@@Authored\nOwned " + section + " article.\n@END\n"))
        + "@CONCEPT_DESCRIPTIONS\n@@Independent concept\nOwned concept article.\n@END\n";

    private static int ClassicInformationMenus(SinglePlayerView view, SinglePlayerDesktopGame owner,
        SessionRuntime runtime, SinglePlayerDesktopPresentation presentationState, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        // The ordinary gameplay fixture disables building production. This
        // reference fixture deliberately offers one building and one wonder.
        foreach (int item in new[] { 1, 39 })
        { runtime.Process.Rules.Definitions.Improvements[item] = runtime.Process.Rules.Definitions.Improvements[item] with { Prerequisite = AdvanceReference.None }; }
        var history = runtime.World.Casualties[owner.Player.Identity.Observer.Value];
        history.First = 299; history.Next = 1; history.Count = 2;
        history.At(299) = new() { Type = 4, Year = -100, Position = new(4, 4), OpponentColor = 3, OpponentName = "Earlier opponent" };
        history.At(0) = new() { Type = 5, Year = 20, Position = new(6, 6), OpponentColor = 4, OpponentName = "Recorded opponent" };
        var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
        var book = view.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
        foreach (var (group, command, kind) in ClassicReportRoutes)
        {
            var saved = owner.Game.CaptureNativeOwner();
            ulong cursor = owner.Player.SubmissionCursor;
            var item = OpenClassicMenu(view, group, command);
            Require(item.IsEnabled, "classic report route available: " + command.ToString("x"));
            ClickMenuItem(item); ClickMenuItem(item);
            for (int i = 0; i < 1000 && report.Report is null; ++i) { view.Tick(false); Dispatcher.UIThread.RunJobs(); }
            Require(report.Report?.Kind == kind && owner.Player.SubmissionCursor == cursor + 1,
                "classic report prepares its exact category once: " + command.ToString("x"));
            FoundationSuite.WithRestoredOrdinaryOwner(saved, (expected, target) =>
            {
                var result = expected.Game.Player.Submit(new(SinglePlayerSession.PrepareAdvisor,
                    new([new("kind", new CommandValue.Integer((int)kind))])));
                for (int i = 0; i < 10000 && !result.Status.Terminal(); ++i)
                { expected.Game.AdvanceOne(); result = expected.Game.Player.Result(result.Correlation.Command)!; }
                Require(result.Status == CommandStatus.Completed, "direct comparison report completed");
                var direct = expected.Game.Player.ObserveAdvisor(kind)!.Report;
                Require(JsonSerializer.Serialize(report.Report, report.Report!.GetType()) == JsonSerializer.Serialize(direct, direct.GetType()),
                    "classic menu report equals the semantic preparation result");
                Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                    && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture()
                    && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(),
                    "classic report route preserves direct-command world and RNG effects");
            });
            if (kind == AdvisorKind.Casualties)
            {
                Require(report.Report is CasualtyReport { Records.Count: 2 } casualties
                    && casualties.Records[0].Record == 0 && casualties.Records[1].Record == 299
                    && report.VisibleRows[0].Detail.Contains("Recorded opponent", StringComparison.Ordinal),
                    "classic Casualty shows owned history records in reverse chronological ring order");
                view.Measure(new(1100, 850)); view.Arrange(new(0, 0, 1100, 850)); view.UpdateLayout();
                using var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)); bitmap.Render(view);
                bitmap.Save(Path.Combine(output, "classic-menu-casualties.png"), PngBitmapEncoderOptions.Default);
            }
            byte[] world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            ((TextBox)report.Controls["search"]).Text = "no matching row";
            ((ComboBox)report.Controls["sort"]).SelectedIndex = 2;
            for (int i = 0; i < 5; ++i) view.Tick(false);
            Require(owner.Player.SubmissionCursor == cursor + 1 && world.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                && random == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(),
                "classic report filter/repaint does not repeat preparation");
            if (kind == AdvisorKind.Casualties)
            {
                ((TextBox)report.Controls["search"]).Clear();
                ((ComboBox)report.Controls["sort"]).SelectedIndex = 1;
                var row = report.VisibleRows.First();
                var location = report.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "advisors.location." + row.Key);
                Click(location);
                Require(!report.IsVisible && presentationState.Cursor == row.Location,
                    "sorted casualty row centers its captured historical location");
                Click(location);
                Require(owner.Player.SubmissionCursor == cursor + 1 && world.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)),
                    "location navigation and a stale row never repeat commands or mutate world state");
            }
            else { Click((Button)report.Controls["close"]); }
            view.Tick(false);
        }
        byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
        var gameplay = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
        ulong submission = owner.Player.SubmissionCursor;
        foreach (var (command, kind) in ClassicPediaRoutes)
        {
            var item = OpenClassicMenu(view, "PEDIA", command);
            Require(item.IsEnabled, "classic Civilopedia category available");
            ClickMenuItem(item); ClickMenuItem(item); view.Tick(false);
            Require(book.IsVisible && book.HasBook && book.SelectedCategory == kind && book.VisibleTopics.Count > 0
                && book.VisibleTopics.All(t => t.Kind == kind) && book.Page?.Topic.Kind == kind,
                $"classic Civilopedia {command:x}: visible={book.IsVisible}, book={book.HasBook}, category={book.SelectedCategory}, topics={book.VisibleTopics.Count}, page={book.Page?.Topic.Kind}, error={((TextBlock)book.Controls["error"]).Text}");
            Click((Button)book.Controls["refresh"]); view.Tick(false);
            Require(book.SelectedCategory == kind && book.Page?.Topic.Kind == kind, "refresh retains the selected category");
            if (kind == EncyclopediaKind.Government)
            {
                view.Measure(new(1100, 850)); view.Arrange(new(0, 0, 1100, 850)); view.UpdateLayout();
                using var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)); bitmap.Render(view);
                bitmap.Save(Path.Combine(output, "classic-menu-government.png"), PngBitmapEncoderOptions.Default);
            }
            Click((Button)book.Controls["close"]); view.Tick(false);
        }
        Require(submission == owner.Player.SubmissionCursor && before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
            && gameplay == runtime.GameplayRandom.Capture() && presentation == runtime.PresentationRandom.Capture(),
            "classic category navigation and refresh do not submit commands or change gameplay");
        return checks;
    }

    private static int ClassicInformationHotseat(AssetAtlas atlas, PinnedFonts fonts, ClassicGameplayResources resources)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
        using var painter = new MapPainter(atlas, fonts);
        var presentation = new SinglePlayerDesktopPresentation();
        var state = new HotseatDesktopState(fixture.Saved,
            new(fixture.Saved.View.Cursor, null, null, null, null, false, null, false, false),
            new(2, 0, 30, true, true, true, 100));
        using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = presentation.Create }, presentation,
            "unused", _ => throw new InvalidOperationException("No classic save"), () => { });
        DesktopEncyclopedia.Attach(owner, () => resources);
        var view = new SinglePlayerView(owner, presentation, painter, false);
        var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
            var book = view.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
            var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
            Require(!menu.IsEffectivelyVisible && owner.Player is null, "classic information commands remain concealed before authentication");
            owner.Answer(owner.Access!, true, "Secret"); view.Activate(); view.AttachAutomation(null); owner.MarkInstalled();
            var outgoingReport = OpenClassicMenu(view, "ADVISORS", 0x502);
            ClickMenuItem(OpenClassicMenu(view, "PEDIA", 0x901)); view.Tick(false);
            Require(book.HasBook && book.IsVisible && book.SelectedCategory == EncyclopediaKind.Advance,
                "authenticated classic menu opens the private category");
            using (var stop = new CancellationTokenSource(1800)) Dispatcher.UIThread.MainLoop(stop.Token);
            Require(!book.IsVisible && !book.HasBook && book.VisibleTopics.Count == 0 && menu.Items.Count == 0,
                "native hotseat deadline destroys private category content and menu routes");
            for (int i = 0; i < 100000 && !(owner.CanSave && owner.Player!.Identity.Observer.Value == 2); ++i)
            {
                if (owner.Handoff is { ReadyForReply: true } handoff) owner.Answer(handoff, true, "");
                else if (owner.Access is { } access) owner.Answer(access, true, "");
                else if (!owner.AdvanceOne()) throw new InvalidOperationException("Hotseat did not advance to the incoming player");
            }
            view.Activate();
            Require(owner.Player?.Identity.Observer.Value == 2, "incoming hotseat player authenticated");
            ulong cursor = owner.Player!.SubmissionCursor;
            menu.Open(); ClickMenuItem(outgoingReport); menu.Close();
            Require(owner.Player.SubmissionCursor == cursor && !report.IsVisible, "stale targeted report route cannot act as the incoming player");
            ClickMenuItem(OpenClassicMenu(view, "ADVISORS", 0x502));
            for (int i = 0; i < 1000 && report.Report is null; ++i) view.Tick(false);
            Require(report.Report is MilitaryReport { Heading.Actor.Value: 2 }, "fresh classic report belongs to the incoming player");
        }
        finally { window.Close(); }
        return checks;
    }
}
