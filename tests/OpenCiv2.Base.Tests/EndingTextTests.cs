using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.FoundationCases;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Arrival_notice_uses_p04_slots_and_captured_language_sources()
    {
        var missing = Capture();
        Put("scenario/OPTIONS.FRE", "@CENTAURI\n@TITLE=Arrival %STRING4\nLaunched %STRING0; %STRING1; %STRING2; year %NUMBER3.\nRetained %STRING3 / %NUMBER0.\n@BUTTON=Continue\n@END\n");
        Put("home/OPTIONS.FRE", "@CENTAURI\nWrong home text\n@END\n");
        var saved = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(Capture()));
        Directory.Delete(root, true);
        var parameters = new TextParameters();
        parameters.Strings[0] = "1970 CE"; parameters.Strings[1] = "40,000";
        parameters.Strings[2] = "Cedar"; parameters.Strings[3] = "prior slot"; parameters.Strings[4] = "Ruler";
        parameters.Numbers[3] = -13; parameters.Numbers[0] = 123;
        using var reader = new OpenCiv2.Formats.Classic.TextReader(new(), saved.Context.Directories(), new(saved.Open), TextCase.Ascii);
        Assert.Equal("Arrival Ruler\nLaunched 1970 CE; 40,000; Cedar; year -13.\nRetained prior slot / 123.",
            ClassicEndingText.ReadArrivalNotice(reader, saved.Context.MissionFilename, parameters));
        Assert.Equal("prior slot", parameters.Strings[3]); Assert.Equal(-13, parameters.Numbers[3]);
        using var absent = Reader(missing);
        Assert.Null(ClassicEndingText.ReadArrivalNotice(absent, missing.Context.MissionFilename, parameters));
        var process = new ProcessContext(); var world = new GameState(process); world.Map.Allocate(new(8, 8));
        var content = new ClassicGameplayContent(new(), saved.Context.Directories(), new(saved.Open), TextCase.Ascii)
            .Load(process.Rules, new(), new(), GameplayContent.Builtin.Values, new(world.Map), new Media(saved), lines => lines, "Food", "Spy", saved.Context.MissionFilename);
        Assert.Equal(ClassicEndingText.ReadArrivalNotice(reader, saved.Context.MissionFilename, parameters), content.ArrivalText!(parameters));
    }

    [Fact]
    public void Arrival_notice_distinguishes_home_fallback_empty_override_and_invalid_text()
    {
        Put("home/OPTIONS.FRE", "@CENTAURI\nHome arrival\n@END\n");
        var parameters = new TextParameters();
        using (var reader = Reader(Capture()))
        { Assert.Equal("Home arrival", ClassicEndingText.ReadArrivalNotice(reader, "OPTIONS", parameters)); }
        Put("scenario/OPTIONS.FRE", "@CENTAURI\n@END\n");
        using (var reader = Reader(Capture()))
        { Assert.Equal("", ClassicEndingText.ReadArrivalNotice(reader, "OPTIONS", parameters)); }
        Put("scenario/OPTIONS.FRE", "@CENTAURI\nInvalid %NUMBER9\n@END\n");
        using (var reader = Reader(Capture()))
        { Assert.Throws<InvalidDataException>(() => ClassicEndingText.ReadArrivalNotice(reader, "OPTIONS", parameters)); }
        Put("scenario/OPTIONS.FRE", "@CENTAURI\n" + string.Concat(Enumerable.Repeat(new string('a', 200) + "\n", 400)) + "@END\n");
        using (var reader = Reader(Capture()))
        { Assert.Throws<InvalidDataException>(() => ClassicEndingText.ReadArrivalNotice(reader, "OPTIONS", parameters)); }
    }

    [Fact]
    public void Ending_captions_retain_language_fallback_line_modes_and_source_free_bytes()
    {
        Put("scenario/OPTIONS.FRE", "@CENTAURI0\nScenario %STRING0\nnext, line\n@END\n@CENTAURI3\nFirst %STRING3\nSecond %STRING4\n@END\n@ARCHAEOLOGISTS3\nFinal %STRING1\n@END\n");
        Put("home/OPTIONS.FRE", "@CENTAURI1\nHome caption\n@END\n@CENTAURI2\n@END\n@SLAM\nLiteral %STRING0\n@END\n");
        var saved = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(Capture()));
        Directory.Delete(root, true);
        var process = new ProcessContext(); var world = new GameState(process); world.Map.Allocate(new(8, 8));
        var content = new ClassicGameplayContent(new(), saved.Context.Directories(), new(saved.Open), TextCase.Ascii)
            .Load(process.Rules, new(), new(), GameplayContent.Builtin.Values, new(world.Map), new Media(saved), lines => lines, "Food", "Spy", saved.Context.MissionFilename);
        var text = content.EndingText!(EndingKind.Arrival);
        var strings = Enumerable.Repeat("", 11).ToArray(); strings[0] = "1970 CE"; strings[3] = "2001 CE"; strings[4] = "Ruler"; strings[1] = "Cedar";
        var parameters = new ClassicTextExpansion(new(new int[6]), new(strings));
        Assert.Equal(4, text.Count);
        Assert.Equal("Scenario 1970 CE next, line ", text[0].Expand(parameters));
        Assert.Equal("Home caption ", text[1].Expand(parameters)); Assert.Equal("", text[2].Expand(parameters));
        Assert.Equal("First 2001 CE\nSecond Ruler", text[3].Expand(parameters));
        Assert.Equal("FINAL CEDAR ", content.EndingText(EndingKind.Defeat).Single().Expand(parameters));
        Assert.Equal("Literal %STRING0 ", content.EndingText(EndingKind.Conquest).Single().Expand(parameters));
        Assert.Empty(content.EndingText(EndingKind.CompetingArrival));
    }

    [Fact]
    public void Ending_text_rejects_missing_terminators_and_excessive_content()
    {
        foreach (string text in new[] { "@CENTAURI0\nMissing terminator", "@CENTAURI0\n" + string.Concat(Enumerable.Repeat(new string('a', 200) + "\n", 400)) + "@END\n" })
        {
            Put("scenario/OPTIONS.FRE", text);
            var saved = Capture();
            using var reader = new OpenCiv2.Formats.Classic.TextReader(new(), saved.Context.Directories(), new(saved.Open), TextCase.Ascii);
            Assert.Throws<InvalidDataException>(() => ClassicEndingText.Read(reader, "OPTIONS", EndingKind.Arrival));
        }
    }
}

public sealed class EndingPresentationTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Arrival_parameters_are_captured_without_mutation_and_use_the_selected_ruler(bool competing, bool monthly)
        => FoundationSuite.WithEndingContext(context =>
        {
            var world = context.World; world.Civilizations[2].Tribe = 1;
            context.Process.Rules.Leaders[1].LeaderName = new("Other ruler"); context.Process.Rules.Leaders[1].Adjective = new("Other adjective");
            world.Civilizations[2].SpaceshipLaunchYear = (short)(monthly ? -13 : -120); world.Civilizations[2].SpaceshipArrivalYear = (short)(monthly ? 13 : 20); world.Civilizations[2].SpaceshipPopulation = 0;
            context.Process.Rules.Labels.Entries.Clear(); context.Process.Rules.Labels.Entries.AddRange(Enumerable.Range(0, 433).Select(i => "M" + i));
            context.Process.Rules.Labels.Entries[0] = "BCE"; context.Process.Rules.Labels.Entries[1] = "CE";
            world.Globals.Status.Scenario = monthly; world.Scenario.YearIncrement = (short)(monthly ? -1 : 1);
            context.Process.TextParameters.Strings[5] = "retained";
            int reads = 0;
            using var operation = new OutcomePresentationOperation(competing ? EndReason.OtherSpace : EndReason.LocalSpace, 2, competing,
                endingText: kind => { ++reads; Assert.Equal(competing ? EndingKind.CompetingArrival : EndingKind.Arrival, kind); return new([new(new(["%STRING0|%STRING1|%STRING2|%STRING3|%STRING4|%STRING5"]))]); });
            byte[] before = NativeWorldCodec.Encode(world, context.Process);
            var first = operation.Resume(context, new());
            Assert.Contains((monthly ? "M430 1|00,000|Other adjective|M421 1|" : "120 BCE|00,000|Other adjective|20 CE|") + (competing ? "Cedar" : "Other ruler") + "|retained", first.Interaction!.Prompt);
            Assert.Contains("Launched " + (monthly ? "M430 1" : "120 BCE"), first.Interaction!.Prompt);
            Assert.Equal(before, NativeWorldCodec.Encode(world, context.Process));
            world.Civilizations[2].SpaceshipPopulation = 99;
            Assert.Equal(first.Interaction, operation.Resume(context, new()).Interaction); Assert.Equal(1, reads);
            Assert.Equal(CommandStatus.Completed, operation.Resume(context, new(OperationInputKind.Choice, 0)).Status);
            Assert.Equal(CommandStatus.Completed, operation.Resume(context, new()).Status);
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Native_arrival_uses_semantic_values_and_selected_dates(bool competing, bool monthly)
        => FoundationSuite.WithEndingContext(context =>
        {
            var world = context.World; world.Civilizations[2].Tribe = 1;
            context.Process.Rules.Leaders[1].LeaderName = new("Other ruler"); context.Process.Rules.Leaders[1].Adjective = new("Other adjective");
            world.Globals.Status.Scenario = monthly; world.Scenario.YearIncrement = (short)(monthly ? -1 : 1);
            world.Civilizations[2].SpaceshipLaunchYear = -13; world.Civilizations[2].SpaceshipArrivalYear = 13;
            world.Civilizations[2].SpaceshipPopulation = 0;
            int reads = 0;
            using var operation = new OutcomePresentationOperation(competing ? EndReason.OtherSpace : EndReason.LocalSpace, 2, competing,
                endingText: _ => throw new InvalidOperationException("Native outcomes cannot read classic captions"),
                nativeEndingText: (kind, values) =>
                {
                    ++reads;
                    Assert.Equal(competing ? EndingKind.CompetingArrival : EndingKind.Arrival, kind);
                    Assert.Equal(new EndingTextValues(competing ? "Cedar" : "Other ruler", LaunchDate: "native -13", ArrivalDate: "native 13",
                        Population: "00,000", Civilization: "Other adjective"), values);
                    return "Unicode 終 %STRING0";
                }, formatCalendar: (year, isMonthly) => { Assert.Equal(monthly, isMonthly); return "native " + year; });
            byte[] before = NativeWorldCodec.Encode(world, context.Process);
            var gameplay = context.Gameplay.Capture(); var presentation = context.Presentation.Capture();
            var first = operation.Resume(context, new());
            Assert.Contains("Launched native -13", first.Interaction!.Prompt); Assert.Contains("Unicode 終 %STRING0", first.Interaction.Prompt);
            world.Civilizations[2].SpaceshipPopulation = 99;
            Assert.Equal(first.Interaction, operation.Resume(context, new()).Interaction); Assert.Equal(1, reads);
            world.Civilizations[2].SpaceshipPopulation = 0;
            Assert.Equal(before, NativeWorldCodec.Encode(world, context.Process));
            Assert.Equal(gameplay, context.Gameplay.Capture()); Assert.Equal(presentation, context.Presentation.Capture());
            Assert.Equal(CommandStatus.Completed, operation.Resume(context, new(OperationInputKind.Choice, 0)).Status);
        });

    [Fact]
    public void Defeat_and_conquest_keep_defined_content_boundaries()
        => FoundationSuite.WithEndingContext(context =>
        {
            var world = context.World;
            world.Civilizations[1].Advances = default;
            using var missing = new OutcomePresentationOperation(EndReason.Defeat, 1, endingText: _ => new([new(new(["%STRING0"]))]));
            Assert.Equal("ending_text_unavailable", missing.Resume(context, new()).Code);
            world.Civilizations[1].Advances = default(AdvanceSet).With(3).With(7);
            var rules = context.Process.Rules.Definitions;
            rules.Advances[3] = rules.Advances[3] with { Identity = rules.Advances[3].Identity with { Name = "EARLY Knowledge" } };
            using var defeat = new OutcomePresentationOperation(EndReason.Defeat, 1, endingText: _ => new([new(new(["%STRING0 / %STRING1"]))]));
            Assert.Contains("early knowledge / Cedar", defeat.Resume(context, new()).Interaction!.Prompt);
            world.Eliminations.Count = 1; world.Eliminations.Killers[11] = 1;
            var names = world.Eliminations.Names.ToArray(); names[11] = "Last history row"; world.Eliminations.Names = new(names);
            using var conquest = new OutcomePresentationOperation(EndReason.Conquest, 1, endingText: _ => new([new(new(["Authored conclusion"]), Substitute: false)]));
            string prompt = conquest.Resume(context, new()).Interaction!.Prompt;
            Assert.Contains("Last history row", prompt); Assert.Contains("Authored conclusion", prompt);
        });
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Malformed_narrative_keeps_the_real_v08_history_and_continuation_tail(bool native)
        => FoundationSuite.WithEndingContext(context =>
        {
            var world = context.World; var rules = context.Process.Rules; var values = GameplayContent.Builtin.Values;
            world.PendingEndReason = EndReason.Conquest; world.Globals.Status.Scored = true;
            var score = new CivilizationScore(world, values.Scoring, new(world, rules.Definitions, values.Spaceship, values.Calendar),
                new(world, rules, new OpenCiv2.Core.Units.StackOperations(world, new(5_000_000, 64))));
            int reads = 0;
            var services = new GameReportServices(score, values.Calendar)
            {
                EndingText = _ => { ++reads; throw new InvalidDataException("Unterminated authored caption"); },
                NativeEndingText = native ? (_, _) => { ++reads; throw new ContentException("invalid-content", "ending.conquest", "Missing message"); } : null
            };
            using var operation = new PendingOutcomeOperation(new(new BufferedHallStorage()), services);
            Assert.StartsWith("Power history", operation.Resume(context, new()).Interaction!.Prompt);
            Assert.Equal(EndReason.Conquest, world.PendingEndReason);
            Assert.Equal("Keep playing?", operation.Resume(context, new(OperationInputKind.Choice, 0)).Interaction!.Prompt);
            var done = operation.Resume(context, new(OperationInputKind.Choice, 1));
            Assert.Equal(CommandStatus.Failed, done.Status); Assert.Equal("ending_text_unavailable", done.Code);
            Assert.False(operation.Quit); Assert.Equal(EndReason.None, world.PendingEndReason); Assert.Equal(1, reads);
        });

}
