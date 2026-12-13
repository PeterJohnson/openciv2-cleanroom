using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    // P07 §§7–8: report actions resolve stable identities through existing P08/V03/C07 owners.
    private static int ReportActions(AssetAtlas atlas, PinnedFonts fonts, ClassicGameplayResources resources)
    {
        int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        FoundationSuite.WithOrdinaryOwner((game, runtime) => Single(game, runtime, false));
        FoundationSuite.WithNativeEncyclopediaOwner((game, runtime) => Single(game, runtime, true));
        using (var fixture = new FoundationSuite.DesktopHotseatOwnerFixture())
        {
            var presentation = new SinglePlayerDesktopPresentation();
            var saved = fixture.Saved;
            var state = new HotseatDesktopState(saved, new(saved.View.Cursor, null, null, null, null, false, null, false, false),
                new(0, 0, 0, false, false, false, 0));
            using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = presentation.Create }, presentation,
                "unused", _ => CoreSaveStatus.Success, () => { });
            DesktopEncyclopedia.Attach(owner, () => resources);
            Check(owner, fixture.TargetRuntime, presentation);
        }
        TimedHelp();
        return checks;

        void TimedHelp()
        {
            using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
            using var painter = new MapPainter(atlas, fonts); var presentation = new SinglePlayerDesktopPresentation();
            var saved = fixture.Saved;
            var state = new HotseatDesktopState(saved, new(saved.View.Cursor, null, null, null, null, false, null, false, false),
                new(2, 0, 30, true, true, true, 100));
            using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = presentation.Create }, presentation,
                "unused", _ => CoreSaveStatus.Success, () => { });
            DesktopEncyclopedia.Attach(owner, () => resources);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            owner.Answer(owner.Access!, true, "Secret"); view.Activate(); owner.MarkInstalled();
            int actor = owner.Player!.Identity.Observer.Value;
            fixture.TargetRuntime.World.Civilizations[actor].Advances = default(AdvanceSet).With(0);
            var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
            var book = view.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
            Click(Find(view, "single-player.advisors"));
            for (int i = 0; i < 100 && report.Report is null; ++i) view.Tick(false);
            ((ComboBox)report.Controls["category"]).SelectedIndex = (int)AdvisorKind.Science;
            for (int i = 0; i < 100 && report.Report?.Kind != AdvisorKind.Science; ++i) view.Tick(false);
            var link = Find(report, "advisors.reference.advance.0");
            Click(link); Require(book.IsVisible && book.Page?.Topic.RuleSlot == 0, "timed hotseat opens report Help before its deadline");
            using (var stop = new CancellationTokenSource(1800)) Dispatcher.UIThread.MainLoop(stop.Token);
            Require(!book.IsVisible && book.Page is null && !report.IsVisible, "native timer conceals advisor Help without a game pump");
            Click(link); Require(!book.IsVisible, "an expired report link cannot reopen private Help");
            window.Close();
        }

        void Single(SinglePlayerGame game, SessionRuntime runtime, bool native)
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
            DesktopEncyclopedia.Attach(owner, () => native ? throw new InvalidOperationException("Native science requested classic text") : resources);
            Check(owner, runtime, presentation);
        }
        void Check(IDesktopGame owner, SessionRuntime runtime, SinglePlayerDesktopPresentation presentation)
        {
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false, iconAtlas: atlas);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            if (owner is HotseatDesktopGame restored)
            { restored.Answer(restored.Access!, true, "Secret"); view.Activate(); restored.MarkInstalled(); }
            else view.Activate();
            int actor = owner.Player!.Identity.Observer.Value;
            ref var civilization = ref runtime.World.Civilizations[actor];
            civilization.Advances = default(AdvanceSet).With(0).With(1).With(AdvanceIds.Trade);
            civilization.Researching = 2; civilization.ResearchProgress = 37;
            foreach (int advance in new[] { 0, 1 })
            {
                var rule = runtime.Process.Rules.Definitions.Advances[advance];
                runtime.Process.Rules.Definitions.Advances[advance] = rule with { Identity = rule.Identity with { Name = "Shared advance name" } };
            }
            var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
            var book = view.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            var category = (ComboBox)report.Controls["category"];
            Open(AdvisorKind.Science);
            Require(report.VisibleRows.Count(r => r.Name == "Shared advance name") == 2, "science keeps distinct same-name advances");
            ((ComboBox)report.Controls["sort"]).SelectedIndex = 2;
            ((TextBox)report.Controls["search"]).Text = "Shared advance";
            var staleLink = Find(report, "advisors.reference.advance.0");
            var staleGoal = Find(report, "advisors.research-goals");
            ulong cursor = owner.Player!.SubmissionCursor;
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var rng = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            Click(Find(report, "advisors.reference.advance.1"));
            Require(book.Page?.Topic.Kind == EncyclopediaKind.Advance && book.Page.Topic.RuleSlot == 1 && !report.IsVisible,
                "sorted science link opens the identified advance through the content owner");
            for (int i = 0; i < 5; ++i) view.Tick(false);
            Require(book.IsVisible && book.Page?.Topic.RuleSlot == 1 && owner.Player?.SubmissionCursor == cursor
                && before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                && rng == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(),
                "report help remains readable without advancing input, recalculating or drawing RNG");
            Click(staleLink); Click(staleGoal);
            Require(book.Page?.Topic.RuleSlot == 1 && owner.Player!.SubmissionCursor == cursor, "detached report actions cannot replace Help or submit work");
            Click((Button)book.Controls["close"]);

            Open(AdvisorKind.Science);
            staleLink = Find(report, "advisors.reference.advance.0"); staleGoal = Find(report, "advisors.research-goals");
            var external = owner.Player!.Submit(new(LocalGameplaySession.PrepareAdvisor, new([new("kind", new CommandValue.Integer((int)AdvisorKind.Military))])));
            for (int i = 0; i < 100 && owner.Player.Result(external.Correlation.Command)?.Status.Terminal() != true; ++i) owner.AdvanceOne();
            Require(owner.Player.Result(external.Correlation.Command)?.Status == CommandStatus.Completed, "external report preparation changes the revision");
            owner.RetireCommand(external.Correlation.Command);
            cursor = owner.Player.SubmissionCursor; Click(staleLink); Click(staleGoal);
            Require(report.Report is null && !book.IsVisible && owner.Player.SubmissionCursor == cursor, "revision checks reject stale report links and commands");

            Open(AdvisorKind.Science); cursor = owner.Player!.SubmissionCursor;
            var known = civilization.Advances;
            Click(Find(report, "advisors.research-goals")); view.Tick(false);
            Require(!report.IsVisible && dialog.IsVisible && dialog.Prompt.StartsWith("Choose a research goal")
                && owner.Player.SubmissionCursor == cursor + 1, "science opens the actual V03 goal command once");
            Click(dialog.Cancel); view.Tick(false);
            Require(!dialog.IsVisible && report.IsVisible && report.Report is ScienceAdvisorReport && owner.Player.SubmissionCursor == cursor + 1 && civilization.Researching == 2 && civilization.ResearchProgress == 37 && civilization.Advances == known,
                "informational goal cancellation preserves research and knowledge");

            Open(AdvisorKind.Trade); cursor = owner.Player!.SubmissionCursor;
            var totals = (TradeAdvisorReport)report.Report!;
            Require(totals.Tax == totals.Cities.Sum(c => c.Tax ?? 0) && totals.Science == totals.Cities.Sum(c => c.Science ?? 0)
                && totals.Upkeep == totals.Buildings.Sum(b => b.Upkeep), "tax, science and maintenance match the published rows");
            var originalSearch = Find(report, "advisors.supply-search");
            Click(originalSearch); view.Tick(false);
            Require(!report.IsVisible && dialog.Prompt == "Search commodities" && dialog.Choices.Count == 17
                && owner.Player.SubmissionCursor == cursor + 1, "trade opens the existing private commodity chooser once");
            Click(dialog.Choices[0]); view.Tick(false);
            Require(dialog.IsVisible && dialog.Prompt.Contains("supply and demand"), "supply selection runs the actual C07 report");
            Click(dialog.Choices.First(p => p.Key != -1).Value); view.Tick(false);
            Require(dialog.Prompt == "Search commodities", "commodity report returns to the retained chooser");
            Click(dialog.Choices[-1]); view.Tick(false);
            Require(report.IsVisible && report.Report is TradeAdvisorReport && owner.Player.SubmissionCursor == cursor + 1, "search returns to trade without a second preparation");
            Click(originalSearch);
            Require(owner.Player.SubmissionCursor == cursor + 1, "retired search button cannot submit against the restored report");
            civilization.Advances = civilization.Advances.With(AdvanceIds.Trade, false);
            Open(AdvisorKind.Trade); cursor = owner.Player!.SubmissionCursor;
            Click(Find(report, "advisors.supply-search")); view.Tick(false);
            Require(!dialog.IsVisible && report.IsVisible && report.Report is TradeAdvisorReport && owner.Player.SubmissionCursor == cursor + 1,
                $"missing Trade follows the unavailable path without a chooser. Owner={owner.GetType().Name} Dialog={dialog.IsVisible} visible={report.IsVisible} kind={report.Report?.Kind} before={cursor} after={owner.Player.SubmissionCursor}");

            if (owner is HotseatDesktopGame hotseat)
            {
                Open(AdvisorKind.Science); Click(Find(report, "advisors.reference.advance.0"));
                owner.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
                for (int i = 0; i < 100 && hotseat.Player is not null; ++i) view.Tick(false);
                Require(!book.IsVisible && book.Page is null && hotseat.Player is null, "a pending handoff runs and conceals advisor Help");
                Click(staleLink); Click(staleGoal);
                Require(!book.IsVisible && !report.IsVisible, "old advisor callbacks cannot reopen private content after handoff");
            }
            window.Close();
            void Open(AdvisorKind kind)
            {
                if (!report.IsVisible) Click(Find(view, "single-player.advisors"));
                else if (report.Report is null && report.Controls["refresh"].IsEnabled) Click((Button)report.Controls["refresh"]);
                for (int i = 0; i < 100 && report.Report is null; ++i) view.Tick(false);
                category.SelectedIndex = (int)kind;
                for (int i = 0; i < 100 && report.Report?.Kind != kind; ++i) view.Tick(false);
                Require(report.Report?.Kind == kind, "prepare action report " + kind);
            }
        }
    }
}
