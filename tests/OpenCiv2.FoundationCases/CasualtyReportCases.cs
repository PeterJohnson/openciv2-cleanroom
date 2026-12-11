using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void AdvisorCasualtyHistory()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); NoAdvisorCalculation(f);
        Equal(0, PrepareAdvisor<CasualtyReport>(f, AdvisorKind.Casualties).Records.Count);
        f.Runtime.Process.Rules.Definitions.Units[4] = f.Runtime.Process.Rules.Definitions.Units[4] with { Identity = new("history.guard", "History Guard") };
        var log = f.World.Casualties[1];
        log.First = 299; log.Next = 1; log.Count = 2;
        log.At(299) = new() { Type = 4, Year = -100, Position = new(4, 6), OpponentColor = 3, OpponentName = "Earlier nation" };
        log.At(0) = new() { Type = 5, Year = 20, Position = new(6, 8), OpponentColor = 4, OpponentName = "Stored nation 世界" };
        f.World.Casualties[2].At(0) = new() { Type = 6, OpponentName = "Private other loss" };
        f.World.Casualties[2].Next = f.World.Casualties[2].Count = 1;
        var labels = f.Runtime.Process.Rules.Labels.Entries;
        while (labels.Count < 432) labels.Add(null);
        labels[0] = "Before"; labels[1] = "After"; labels[421] = "Month";
        byte[] before = NativeWorldCodec.Encode(f.World, f.Runtime.Process);
        var random = f.Runtime.GameplayRandom.Capture(); var cosmetic = f.Runtime.PresentationRandom.Capture();
        var report = PrepareAdvisor<CasualtyReport>(f, AdvisorKind.Casualties);
        Sequence(new[] { 0, 299 }, report.Records.Select(row => row.Record));
        Sequence(new[] { "20 After", "100 Before" }, report.Records.Select(row => row.DateText));
        Equal(new MapPoint(6, 8), report.Records[0].Position); Equal(4, report.Records[0].OpponentColor);
        Equal("Stored nation 世界", report.Records[0].OpponentName); Equal("History Guard", report.Records[1].Name);
        Equal(null, f.Other.ObserveAdvisor(AdvisorKind.Casualties));
        BytesEqual(before, NativeWorldCodec.Encode(f.World, f.Runtime.Process));
        Equal(random, f.Runtime.GameplayRandom.Capture()); Equal(cosmetic, f.Runtime.PresentationRandom.Capture());
        log.At(0).OpponentName = "Changed"; log.At(0).Position = new(10, 10);
        Equal("Stored nation 世界", report.Records[0].OpponentName); Equal(new MapPoint(6, 8), report.Records[0].Position);
        Equal("Changed", PrepareAdvisor<CasualtyReport>(f, AdvisorKind.Casualties).Records[0].OpponentName);
        // A fully occupied ordinary ring retains 299 entries, including across zero.
        log.First = 2; log.Next = 1; log.Count = 299;
        report = PrepareAdvisor<CasualtyReport>(f, AdvisorKind.Casualties);
        Equal(299, report.Records.Count); Equal(0, report.Records[0].Record); Equal(2, report.Records[^1].Record);
        log.First = 0; log.Next = log.Count = 1; log.At(0).Type = -1; log.At(0).Year = 1201;
        f.World.Globals.Status.Scenario = true; f.World.Scenario.YearIncrement = -1;
        report = PrepareAdvisor<CasualtyReport>(f, AdvisorKind.Casualties);
        Equal("Month 100", report.Records[0].DateText); Equal("Unit type -1", report.Records[0].Name);
        log.Count = 300;
        Equal(CommandStatus.Failed, f.Run(AdvisorRequest(AdvisorKind.Casualties)).Status);
        f.Done();
    }
    private static void AdvisorCasualtyNativeCodec()
    {
        WithOrdinaryOwner((game, runtime) =>
        {
            int actor = game.Player.Identity.Observer.Value;
            var log = runtime.World.Casualties[actor]; log.First = 299; log.Next = 1; log.Count = 2;
            log.At(299) = new() { Type = 4, Year = -40, Position = new(4, 4), OpponentColor = 3, OpponentName = "Past nation 世界" };
            log.At(0) = new() { Type = 5, Year = 20, Position = new(6, 6), OpponentColor = 4, OpponentName = "Other past nation" };
            Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, AdvisorRequest(AdvisorKind.Casualties)).Status);
            var report = game.Player.ObserveAdvisor(AdvisorKind.Casualties)!.Report;
            byte[] image = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner());
            var saved = NativeSinglePlayerOwnerStateCodec.Decode(image);
            BytesEqual(image, NativeSinglePlayerOwnerStateCodec.Encode(saved));
            WithRestoredOrdinaryOwner(saved, (restored, target) =>
            {
                Equal(report, restored.Game.Player.ObserveAdvisor(AdvisorKind.Casualties)!.Report);
                BytesEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process), NativeWorldCodec.Encode(target.World, target.Process));
                Equal(CommandStatus.Completed, DriveOwnedGame(restored.Game, restored.Game.Player, AdvisorRequest(AdvisorKind.Casualties)).Status);
                Equal(report, restored.Game.Player.ObserveAdvisor(AdvisorKind.Casualties)!.Report);
            });
        });
    }
}
