using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Native package contract and N04: task authority belongs to the session, while
    // every displayed private choice still requires the intended player's authentication.
    public static void WithDeclaredHotseatScenario(string source, Action<HotseatGame, SessionRuntime> run,
        bool enabled = true, uint? stateVersion = null, byte[]? wave = null)
    {
        using var f = new HotseatScenarioFixture(protect: false);
        var selection = NativeHotseatSelection(f, [], configure: pack =>
        {
            if (wave is not null)
            {
                var audio = pack.Source("native.wav", wave); audio["id"] = "sound.native"; audio["kind"] = "audio";
                pack.Manifest["resources"] = new System.Text.Json.Nodes.JsonArray(audio);
            }
            var task = ScenarioTaskInput(pack, source);
            if (stateVersion is { } version)
            { task["execution"] = "steps"; task["stateVersion"] = version; }
            DeclareScenarioTask(pack, task);
        }) with
        { EnableScripts = enabled };
        var game = StartNativeHotseat(f, selection).Game!;
        Throws<InvalidOperationException>(() => game.BindDeclaredScenarioScript("task.main"));
        PumpHotseatOwner(game, () => game.CanSave);
        run(game, f.Runtime);
        if (enabled)
        { Equal(false, f.Load.Input.Source.Files.Keys.Any(k => k.EndsWith("_Auto.oc2save", StringComparison.Ordinal))); }
    }

    private static void HotseatScenarioAuthorityActivation()
    {
        WithDeclaredHotseatScenario("scenario.wait()", (game, _) =>
        {
            Equal(false, game.ScenarioScriptsEnabled); Equal(1, game.DeclaredScenarioScriptCount);
            Throws<InvalidOperationException>(() => game.BindDeclaredScenarioScript("task.main"));
            Equal(true, game.CanCaptureNativeOwner);
        }, enabled: false);
        WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
        {
            Equal(true, game.ScenarioScriptsEnabled); Equal(false, game.CanCaptureNativeOwner);
            Throws<InvalidOperationException>(() => game.CaptureNativeOwner());
            Throws<ArgumentException>(() => game.BindDeclaredScenarioScript("task.absent"));
            var task = game.BindDeclaredScenarioScript("task.main");
            Equal(game.NativeScenarioId, task.Identity.ScenarioId);
            Equal(game.DeclaredScenarioScripts[0].File.Receipt.Sha256, task.Identity.ScriptSha256);
            Sequence(new[] { 1, 2 }, task.Grant.Recipients.Select(r => (int)r.Civilization.Value));
            Equal(ScenarioReadScope.All, task.Grant.Read);
            Equal(true, task.Units().Items.Any(u => u.Owner != game.Player!.Identity.Observer));
            Sequence(new[] { "task.main" }, game.ActivatedScenarioScripts);
            Throws<InvalidOperationException>(() => game.BindDeclaredScenarioScript("task.main"));
            Equal("command_not_available", game.Player!.Submit(ScenarioMoneyRequest(1)).Code);
            var identity = task.Identity;
            game.Revoke(identity with { ScriptSha256 = new string('0', 64) });
            Equal(identity, task.Identity);
            game.Revoke(identity); Throws<AccessException>(() => task.Civilizations());
            Throws<InvalidOperationException>(() => game.BindDeclaredScenarioScript("task.main"));
            Equal(false, game.CanCaptureNativeOwner);
            Equal(true, runtime.Active);
        });
    }

    private static void HotseatScenarioAuthorityPrivateChoice()
    {
        WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
        {
            var original = game.Player!; var originalIdentity = original.Identity; var automation = game.Bind(ControllerKind.Automation);
            var task = game.BindDeclaredScenarioScript("task.main"); var identity = task.Identity;
            var foreign = task.Grant.Recipients.Single(r => r.Participant != original.Identity.Participant);
            var world = runtime.World;
            world.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == foreign.Civilization.Value ? "Secret" : ""));
            world.Multiplayer.Passwords.Pending[foreign.Civilization.Value] = true;
            var actors = (world.Globals.PlayerCiv, world.Globals.TurnCiv, world.Multiplayer.LocalHuman, world.Globals.HumanPlayers, world.TurnLoopActive);
            int gold = world.Civilizations[foreign.Civilization.Value].Gold;
            var money = task.Submit(ScenarioMoneyRequest(23, foreign.Civilization.Value));
            Equal(true, game.AdvanceOne()); Equal(gold + 23, world.Civilizations[foreign.Civilization.Value].Gold);
            Equal(null, original.Result(money.Correlation.Command)); Equal(null, automation.Result(money.Correlation.Command));
            var choice = task.Submit(ScenarioChoiceRequest(foreign.Participant));
            Equal(true, game.AdvanceOne()); Equal(null, original.Result(choice.Correlation.Command));
            PumpHotseatOwner(game, () => game.PendingAccess is not null);
            CheckRevoked(original, AccessFailure.Revoked); CheckRevoked(automation, AccessFailure.Revoked);
            Equal(null, game.Player); Equal(null, game.Decision); Equal(identity, task.Identity);
            Equal(false, game.AnswerAccess(game.PendingAccess!, true, "secret"));
            Equal(true, game.AnswerAccess(game.PendingAccess!, true, "Secret"));
            Equal(actors, (world.Globals.PlayerCiv, world.Globals.TurnCiv, world.Multiplayer.LocalHuman, world.Globals.HumanPlayers, world.TurnLoopActive));
            var recipient = game.Player!; var decision = game.Decision!;
            Equal(foreign.Civilization, recipient.Identity.Observer);
            Equal("Private 世界 branch", decision.Interaction!.Spec.Prompt);
            Equal(0, decision.Committed.Count); Equal(0, decision.Result.Count);
            Throws<InvalidOperationException>(() => game.Bind(ControllerKind.Automation));
            Equal(CommandStatus.Rejected, recipient.Submit(new(LocalGameplaySession.EndTurn, new([]))).Status);
            Equal(true, recipient.Reply(decision.Interaction.Id, 0).Accepted);
            Equal(false, recipient.Reply(decision.Interaction.Id, 0).Accepted);
            PumpHotseatOwner(game, () => game.PendingAccess is not null);
            CheckRevoked(recipient, AccessFailure.Revoked);
            Equal(new CommandValue.Text("Accepted"), CommandDescriptor.Value(task.Result(choice.Correlation.Command)!.Result, "outcome"));
            Equal(true, game.AnswerAccess(game.PendingAccess!, true));
            Equal(originalIdentity.Observer, game.Player!.Identity.Observer);
            Equal(null, game.Player.Result(choice.Correlation.Command));
            Equal(identity, task.Identity);
            for (int i = 0; i < 2; ++i)
            {
                var previous = game.Player!.Identity;
                _ = game.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
                PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer != previous.Observer);
                Equal(identity, task.Identity);
                var later = task.Submit(ScenarioMoneyRequest(1, game.Player!.Identity.Observer.Value));
                Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, task.Result(later.Correlation.Command)!.Status);
            }
            Equal(false, game.CanCaptureNativeOwner);
            game.RequestStop(); Throws<AccessException>(() => task.Civilizations());
        });
    }

    private static void HotseatScenarioAuthorityWithdrawal()
    {
        foreach (int mode in new[] { 0, 1, 2 })
        {
            WithDeclaredHotseatScenario("scenario.wait()", (game, _) =>
            {
                var original = game.Player!.Identity;
                var task = game.BindDeclaredScenarioScript("task.main"); var identity = task.Identity;
                var recipient = task.Grant.Recipients.Single(r => r.Participant != original.Participant);
                var command = task.Submit(ScenarioChoiceRequest(recipient.Participant, timeout: mode == 0)).Correlation.Command;
                Equal(true, game.AdvanceOne());
                var pending = task.Result(command)!;
                PumpHotseatOwner(game, () => game.PendingAccess is not null);
                if (mode == 0)
                { Equal(1, game.ExpireInteractions(pending.Interaction!.Spec.Deadline!.Value)); }
                else
                {
                    if (mode == 2)
                    {
                        Equal(true, game.AnswerAccess(game.PendingAccess!, true));
                        Equal(true, game.Player!.Reply(game.Decision!.Interaction!.Id, 0).Accepted);
                    }
                    game.Revoke(identity); Throws<AccessException>(() => task.Civilizations());
                }
                if (game.PendingAccess is { } stale)
                {
                    Throws<InvalidOperationException>(() => game.AnswerAccess(stale, true));
                    Equal(true, game.AdvanceOne());
                }
                PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Participant == original.Participant);
                Equal(null, game.Decision); Equal(false, game.Busy);
                if (mode == 0)
                { Equal(new CommandValue.Text("TimedOut"), CommandDescriptor.Value(task.Result(command)!.Result, "outcome")); }
                Equal(false, game.CanCaptureNativeOwner);
            });
        }
    }
}
