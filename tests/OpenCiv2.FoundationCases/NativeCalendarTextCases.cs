using System.Text.Json.Nodes;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static JsonArray NativeCalendarLabels()
    {
        var labels = new JsonArray();
        foreach (string id in new[] { "before", "after", "january", "february", "march", "april", "may", "june",
            "july", "august", "september", "october", "november", "december" })
            labels.Add((JsonNode)new JsonObject { ["id"] = "calendar." + id, ["text"] = "Native " + id + " %STRING0" });
        return labels;
    }

    private static void NativeCalendarSelection()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var document = NativeThroneDocument();
            foreach (var label in document["labels"]!.AsArray()) label!["text"] = locale + " " + label["text"]!.GetValue<string>();
            var pack = NativeThronePack(document, locale);
            foreach (var (year, text) in new[] { (-4000, "4000 " + locale + " Native before %STRING0"),
                (0, "0 " + locale + " Native after %STRING0"), (2000, "2000 " + locale + " Native after %STRING0"),
                (int.MinValue, "2147483648 " + locale + " Native before %STRING0") })
                Equal(text, NativeCalendarText.Format(pack, year, false));
            foreach (var (year, month, number) in new[] { (0, "december", 0), (1, "february", 0), (12, "january", 1),
                (-1, "november", 0), (-11, "january", 0), (-12, "december", 1), (-13, "november", 1), (int.MinValue, "april", 178956970) })
                Equal(locale + " Native " + month + " %STRING0 " + number, NativeCalendarText.Format(pack, year, true));
        }
    }

    private static void NativeCalendarAdmission()
    {
        void Reject(Action<JsonArray> edit)
        {
            var document = NativeThroneDocument(); edit(document["labels"]!.AsArray());
            ContentError("invalid-content", () => NativeCalendarText.Format(NativeThronePack(document), 2000, false));
        }
        Reject(rows => rows.RemoveAt(0));
        Reject(rows => rows.Add(rows[0]!.DeepClone()));
        Reject(rows => rows[0]!["text"] = 7);
        Reject(rows => rows[0]!["parameters"] = new JsonObject());
        var text = NativeThroneDocument();
        text["labels"]!.AsArray().RemoveAt(2);
        text["labels"]!.AsArray().Add((JsonNode)new JsonObject { ["id"] = "unused" });
        var pack = NativeThronePack(text);
        Equal("2000 Native after %STRING0", NativeCalendarText.Format(pack, 2000, false));
        ContentError("invalid-content", () => NativeCalendarText.Format(pack, 12, true));
        text["labels"]![1]!["text"] = "";
        Equal("0 ", NativeCalendarText.Format(NativeThronePack(text), 0, false));
    }

    private static void NativeCalendarOwnerReport() => WithNativeEncyclopediaOwner((game, runtime) =>
    {
        runtime.Process.Rules.Labels.Entries.Clear(); // No installed classic labels can satisfy the request.
        runtime.World.Globals.Year = 1201; runtime.World.Scenario.YearIncrement = -1;
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        using var recording = BeginFixtureNativeReplay(game);
        void Prepare(SinglePlayerGame owner)
        {
            Equal(CommandStatus.Completed, DriveOwnedGame(owner, owner.Player, AdvisorRequest(AdvisorKind.TopCities)).Status);
            Equal("Native february %STRING0 100", owner.Player.ObserveAdvisor(AdvisorKind.TopCities)!.Report.Heading.DateText);
        }
        Prepare(game);
        WithRestoredNativeOwnerState(saved, (restored, target) => { Prepare(restored.Game); SameNativeReplayWorld(runtime, target); });
        WithReplayedNativeScenario(recording.Capture(), (restored, target) =>
        {
            SameNativeReplayWorld(runtime, target);
            Equal(game.Player.ObserveAdvisor(AdvisorKind.TopCities)!.Report, restored.Player.ObserveAdvisor(AdvisorKind.TopCities)!.Report);
        });
    });

    private static void NativeCalendarBriefing()
    {
        var (input, docs, text) = BriefingPack(); text["labels"] = NativeCalendarLabels();
        var pack = ResolveBriefing(input, docs, text); input.Files.Clear();
        foreach (string id in new[] { "scenario.test", "scenario.other" })
        {
            var briefing = new ScenarioBriefingContent(pack, id);
            Equal("2000 Native after %STRING0", briefing.FormatCalendar(2000, false));
            Equal("Native september %STRING0 166", briefing.FormatCalendar(2000, true));
            var rendered = briefing.Render(id, 10, briefing.FormatCalendar(-4000, false), briefing.FormatCalendar(2000, false));
            if (briefing.Authored) Equal("%STRING0 10/10\n4000 Native before %STRING0 to 2000 Native after %STRING0", rendered.Body);
            foreach (bool monthly in new[] { false, true })
                foreach (short maximum in new short[] { 0, 30 })
                {
                    using var fixture = new ScenarioSetupFixture();
                    fixture.Runtime.Process.Rules.Labels.Entries.Clear();
                    fixture.World.Scenario.MaximumTurns = maximum;
                    if (monthly)
                    {
                        fixture.World.Scenario.StartYear = -100;
                        fixture.World.Scenario.YearIncrement = -12;
                    }
                    fixture.Services = fixture.Services with
                    {
                        FormatCalendar = year => briefing.FormatCalendar(year, monthly),
                        LoadBriefing = (_, _) => briefing.Authored
                    };
                    Equal(true, fixture.Run());
                    var arguments = fixture.Briefing!.Arguments;
                    Equal(briefing.Authored, fixture.Briefing.Authored);
                    Equal(17, arguments.TechnologyParadigm);
                    Equal(monthly ? "Native august %STRING0 1" : "149 Native after %STRING0", arguments.Start);
                    Equal(monthly ? maximum == 0 ? "Native september %STRING0 166" : "Native august %STRING0 21"
                        : maximum == 0 ? "2000 Native after %STRING0" : "249 Native after %STRING0", arguments.End);
                }
        }
    }
}
