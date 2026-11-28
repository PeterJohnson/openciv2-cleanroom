using OpenCiv2.Automation;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void ScenarioLuaReplay()
    {
        FoundationSuite.NativeEventTextRestoration();
        foreach (bool fail in new[] { false, true })
        {
            string source = ScenarioPrefix + ScenarioChoice + (fail ? "error('after accepted branch')" : "money(13)");
            FoundationSuite.WithDeclaredScenarioOwner(source, (game, runtime) =>
            {
                using var recording = FoundationSuite.BeginFixtureNativeReplay(game);
                var client = game.BindDeclaredScenarioScript("task.main");
                using var task = new ScriptTask(client, source);
                int before = runtime.World.Civilizations[4].Gold;
                AwaitScenarioDialog(game, task);
                var pending = NativeScenarioReplayCodec.Decode(NativeScenarioReplayCodec.Encode(recording.Capture()));
                var prompt = game.Player.Result(task.SubmittedCommands[^1])!.Interaction!;
                FoundationSuite.WithReplayedNativeScenario(pending, (replayed, restored) =>
                {
                    Check(restored.World.Civilizations[4].Gold == before + 5);
                    Check(replayed.Player.Result(task.SubmittedCommands[^1])!.Interaction!.Id == prompt.Id);
                    Check(replayed.Busy); // No Lua machine is created to replay or resume this prefix.
                });
                Check(game.Player.Reply(prompt.Id, 0).Accepted); PumpScenario(game, task);
                Check(task.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), task.Error);
                byte[] world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var gameplay = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
                var final = recording.Capture();
                FoundationSuite.WithReplayedNativeScenario(final, (replayed, restored) =>
                {
                    Check(world.AsSpan().SequenceEqual(NativeWorldCodec.Encode(restored.World, restored.Process)));
                    Check(gameplay == restored.GameplayRandom.Capture() && presentation == restored.PresentationRandom.Capture());
                    Check(restored.World.Civilizations[4].Gold == before + (fail ? 5 : 18));
                    Check(!replayed.Busy);
                });
            });
        }
    }
}
