using System.Text.Json;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void PlayerStepOwnerFlow()
    {
        foreach (bool accepted in new[] { false, true })
        {
            FoundationSuite.WithNativeScenarioOwner((game, runtime) =>
            {
                var opening = game.Player.Submit(new(SinglePlayerSession.Advance, new([])));
                for (int i = 0; i < 1000 && !game.Player.Result(opening.Correlation.Command)!.Status.Terminal(); ++i)
                { Check(game.AdvanceOne()); }
                Check(game.NeedsInput);
                var player = game.Bind(ControllerKind.Automation);
                var settler = player.OwnUnits().Records.First(u => u.Type.Value == 0);
                string command = SinglePlayerSession.Found + " unit=" + settler.Slot.Value + ":" + settler.Token.Value;
                string source = "return function(s) if s.phase=='start' then return {next='dialog',data={},command="
                    + System.Text.Json.Nodes.JsonValue.Create(command)!.ToJsonString() + "} elseif s.phase=='dialog' then assert(s.previous.status=='Completed'); return {next='done',data={},command="
                    + System.Text.Json.Nodes.JsonValue.Create(PlayerStepDialog)!.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "} else assert(s.previous.result.choice=='go'); return {done=true,data={accepted=true}} end end";
                using var task = new PlayerStepTask(player, source, 1);
                for (int i = 0; i < 1000 && !(task.SubmittedCommands.Count == 2 && player.Result(task.SubmittedCommands[1])?.Interaction is not null); ++i)
                {
                    Check(task.Status == ScriptStatus.Running, task.Error);
                    if (task.SubmittedCommands.Count == 1 && player.Result(task.SubmittedCommands[0])?.Interaction is { } name)
                    {
                        int choice = name.Spec.TextInput?.SubmitChoice ?? name.Spec.DefaultChoice ?? name.Spec.Choices[0];
                        Check(name.Spec.TextInput is { } text ? game.Player.Reply(name.Id, choice, text.InitialText).Accepted
                            : game.Player.Reply(name.Id, choice).Accepted);
                    }
                    game.AdvanceOne(); task.Tick();
                }
                Check(task.SubmittedCommands.Count == 2 && player.OwnCities().Records.Count == 1, task.Error);
                var prompt = player.Result(task.SubmittedCommands[1])!.Interaction!;
                if (accepted) { Check(game.Player.Reply(prompt.Id, 0).Accepted); }
                task.Pause();
                var checkpoint = PlayerStepCheckpointCodec.Decode(PlayerStepCheckpointCodec.Encode(task.Detach()));
                var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(
                    game.CaptureNativeScenarioOwner(new OwnedList<ClientIdentity>([player.Identity]))));
                var world = OpenCiv2.Formats.NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var gameplay = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
                FoundationSuite.WithRestoredNativeOwnerState(saved, (restoration, target) =>
                {
                    var resumedPlayer = restoration.Players.Single();
                    Check(world.SequenceEqual(OpenCiv2.Formats.NativeWorldCodec.Encode(target.World, target.Process)));
                    Check(gameplay == target.GameplayRandom.Capture() && presentation == target.PresentationRandom.Capture());
                    using var resumed = PlayerStepTask.Restore(resumedPlayer, source, 1, checkpoint);
                    resumed.Tick(); Check(resumed.Status == ScriptStatus.Paused);
                    if (!accepted) { Check(restoration.Game.Player.Reply(prompt.Id, 0).Accepted); }
                    resumed.Resume();
                    for (int i = 0; i < 1000 && resumed.Status == ScriptStatus.Running; ++i)
                    { restoration.Game.AdvanceOne(); resumed.Tick(); }
                    Check(resumed.Status == ScriptStatus.Completed, resumed.Error);
                    Check(resumed.Capture().Data == "{\"accepted\":true}");
                    Check(resumed.SubmittedCommands.Equals(checkpoint.Commands));
                    Check(world.SequenceEqual(OpenCiv2.Formats.NativeWorldCodec.Encode(target.World, target.Process)));
                    Check(gameplay == target.GameplayRandom.Capture() && presentation == target.PresentationRandom.Capture());
                }, saved.PlayerAuthorizations);
            });
        }
    }
    private static void PlayerStepOwnerRates()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
                FoundationSuite.WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                {
                    const string source = "return function(s) if s.phase=='start' then return {next='finish',data={},command='civilization.rates.edit'} end assert(s.previous.status=='Completed'); return {done=true,data={finished=true}} end";
                    var player = game.Bind(ControllerKind.Automation);
                    using var task = new PlayerStepTask(player, source, 1);
                    for (int i = 0; i < 100 && !task.SubmittedCommands.Any(id => player.Result(id)?.Interaction is not null); ++i)
                    { task.Tick(); game.AdvanceOne(); }
                    var command = task.SubmittedCommands.Single();
                    foreach (int choice in new[] { 5, 2 })
                    {
                        Check(game.Player.Reply(player.Result(command)!.Interaction!.Id, choice).Accepted);
                        Check(game.AdvanceOne());
                    }
                    var prompt = player.Result(command)!.Interaction!;
                    Check(prompt.Spec.Prompt.Contains("Hold: Science", StringComparison.Ordinal));
                    if (accepted) Check(game.Player.Reply(prompt.Id, 1).Accepted);
                    task.Pause();
                    var checkpoint = PlayerStepCheckpointCodec.Decode(PlayerStepCheckpointCodec.Encode(task.Detach()));
                    if (ordinary)
                    {
                        var saved = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner(new OwnedList<ClientIdentity>([player.Identity]))));
                        FoundationSuite.WithRestoredOrdinaryOwner(saved, (restored, target) => Run(restored.Game, target, restored.Players.Single()));
                    }
                    else
                    {
                        var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner(new OwnedList<ClientIdentity>([player.Identity]))));
                        FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) => Run(restored.Game, target, restored.Players.Single()), saved.PlayerAuthorizations);
                    }
                    void Run(SinglePlayerGame restored, SessionRuntime target, IPlayerClient returned)
                    {
                        using var resumed = PlayerStepTask.Restore(returned, source, 1, checkpoint);
                        resumed.Tick(); Check(resumed.Status == ScriptStatus.Paused);
                        Check(player.Result(command) == returned.Result(command));
                        if (!accepted)
                        { Check(game.Player.Reply(prompt.Id, 1).Accepted); Check(restored.Player.Reply(prompt.Id, 1).Accepted); }
                        Check(game.AdvanceOne());
                        resumed.Resume();
                        for (int i = 0; i < 100 && resumed.Status == ScriptStatus.Running; ++i)
                        { restored.AdvanceOne(); resumed.Tick(); }
                        Check(resumed.Status == ScriptStatus.Completed, resumed.Error);
                        Check(resumed.Capture().Data == "{\"finished\":true}");
                        Check(resumed.SubmittedCommands.Equals(checkpoint.Commands));
                        Check(player.Result(command) == returned.Result(command));
                        Check(OpenCiv2.Formats.NativeWorldCodec.Encode(runtime.World, runtime.Process)
                            .SequenceEqual(OpenCiv2.Formats.NativeWorldCodec.Encode(target.World, target.Process)));
                        Check(runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture()
                            && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture());
                    }
                });
    }

}
