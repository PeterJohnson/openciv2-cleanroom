using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // F03 resource directories, F05 generated entry and S03 retained scenario context.
    private static void GeneratedContentHome()
    {
        foreach (string? home in new string?[] { null, "content" })
        {
            using var source = new GeneratedOwnerFixture();
            source.Services = source.Services with { HomeDirectory = home };
            using var game = source.Start()!;
            var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            var mode = game.ScenarioModeEditor(NoScenarioFolders());
            Equal(home ?? "saves", mode.Inspect()!.Home); Equal(home ?? "saves", mode.Inspect()!.Directory);
            Equal("saves", source.Directories[^1]); Equal(true, source.Files.ContainsKey("Le_Auto.SAV"));
            var tape = RoundTripOwnerTape(recording.Capture());
            using var target = new GeneratedOwnerFixture(); target.Services = target.Services with { HomeDirectory = home };
            using var replayed = target.Start(999)!;
            SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => throw new InvalidOperationException("No manual save in replay"));
            Equal(mode.Inspect(), replayed.ScenarioModeEditor(NoScenarioFolders()).Inspect());
            SameNativeReplayWorld(source.Loaded!, target.Loaded!);
            // Playback journals its own inputs too; native capture uses a separate ordinary owner.
            using var saveSource = new GeneratedOwnerFixture(); saveSource.Services = saveSource.Services with { HomeDirectory = home };
            using var saveGame = saveSource.Start(998)!;
            Equal(CommandStatus.Completed, OwnedCommand(saveGame, SinglePlayerSession.Advance).Status);
            var saved = RoundTripSingleOwner(saveGame.CaptureNativeOwner());
            WithRestoredOrdinaryOwner(saved, (restored, restoredRuntime) =>
            {
                SameNativeReplayWorld(saveSource.Loaded!, restoredRuntime);
                Equal(mode.Inspect(), restored.Game.ScenarioModeEditor(NoScenarioFolders()).Inspect());
            });
        }
        foreach (string home in new[] { "", "bad\0home" })
        {
            using var fixture = new GeneratedOwnerFixture(); fixture.Services = fixture.Services with { HomeDirectory = home };
            Throws<ArgumentException>(() => fixture.Start()); Equal(0, fixture.ContentLoads); Equal(0, fixture.Entry.Trace.Count);
        }
    }
}
