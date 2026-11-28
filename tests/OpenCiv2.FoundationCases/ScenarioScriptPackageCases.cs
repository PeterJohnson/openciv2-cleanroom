using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static JsonObject ScenarioTaskInput(PackInput input, string script = "scenario.wait()") => new()
    {
        ["id"] = "task.main",
        ["api"] = 1,
        ["source"] = input.Source("tasks/main.lua", script),
        ["read"] = new JsonArray("units", "cities", "civilizations", "map", "variables"),
        ["operations"] = new JsonArray("scenario.change-money", "scenario.dialog"),
        ["recipients"] = new JsonArray(1, 2, 3, 4, 5, 6, 7)
    };
    private static void DeclareScenarioTask(PackInput input, JsonObject task)
    {
        if (input.Manifest["scenarios"]!.AsArray().Count == 0)
        { input.Manifest["scenarios"] = new JsonArray(new JsonObject { ["id"] = "scenario.authored", ["world"] = null }); }
        input.Manifest["scenarios"]![0]!["scripts"] = input.Source("tasks/catalog.json", new JsonObject
        { ["format"] = "openciv2-scenario-scripts/1", ["tasks"] = new JsonArray(task) }.ToJsonString());
    }
    public static void WithDeclaredScenarioOwner(string source, Action<SinglePlayerGame, SessionRuntime> run, bool enabled = true, uint? stateVersion = null, int taskCount = 1, bool scenarioVariables = false)
    {
        using var fixture = new LoadedOwnerFixture();
        var selection = NativeOwnerSelection(fixture, [], configure: pack =>
        {
            var tasks = new JsonArray();
            for (int i = 0; i < taskCount; ++i)
            {
                var task = ScenarioTaskInput(pack, source); task["id"] = i == 0 ? "task.main" : "task.extra" + i;
                if (scenarioVariables) { task["operations"] = new JsonArray(SessionRuntime.ScenarioSetBoolean, SessionRuntime.ScenarioSetInteger, SessionRuntime.ScenarioSetText, SessionRuntime.ScenarioDialog); }
                if (stateVersion is { } version) { task["execution"] = "steps"; task["stateVersion"] = version; }
                tasks.Add((JsonNode)task);
            }
            pack.Manifest["scenarios"]![0]!["scripts"] = pack.Source("tasks/catalog.json", new JsonObject
            { ["format"] = "openciv2-scenario-scripts/1", ["tasks"] = tasks }.ToJsonString());
        }, selectedBundle: scenarioVariables ? ScenarioVariableBundle() : null)
            with
        { EnableScripts = enabled };
        using var game = StartNativeOwner(fixture, selection);
        run(game, fixture.Candidate!);
    }
    private static void ScenarioScriptPackageSources()
    {
        var parent = new PackInput(); DeclareScenarioTask(parent, ScenarioTaskInput(parent, "scenario.log('世界')"));
        var leaf = new PackInput("script.overlay", false); leaf.Parent(parent);
        var archive = ContentArchive.Capture(leaf.Mount(), [parent.Mount()]); parent.Files.Clear(); leaf.Files.Clear();
        var pack = archive.Load(); var script = pack.Scenarios.Single().Scripts.Single();
        Equal("task.main", script.Id); Equal("authored.root", script.File.Owner.Id);
        Equal("scenario.log('世界')", script.Source); Equal(ScenarioReadScope.All, script.Read);
        Equal(7, script.RecipientCivilizations.Count); Equal(2, script.Operations.Count);
        Equal(script.File.Receipt.Sha256, ContentIdentity.Sha256(System.Text.Encoding.UTF8.GetBytes(script.Source)));
        Equal(ScenarioScriptExecution.Coroutine, script.Execution); Equal(0U, script.StateVersion);
        var steps = new PackInput(); var step = ScenarioTaskInput(steps); step["execution"] = "steps"; step["stateVersion"] = 7;
        DeclareScenarioTask(steps, step); var declared = ContentArchive.Capture(steps.Mount()).Load().Scenarios.Single().Scripts.Single();
        Equal(ScenarioScriptExecution.Steps, declared.Execution); Equal(7U, declared.StateVersion);
        var orders = new PackInput(); var order = ScenarioTaskInput(orders);
        order["operations"] = new JsonArray(SessionRuntime.ScenarioOrderUnit);
        DeclareScenarioTask(orders, order);
        Sequence(new[] { SessionRuntime.ScenarioOrderUnit }, ContentArchive.Capture(orders.Mount()).Load().Scenarios.Single().Scripts.Single().Operations);
        Equal(2, archive.Packs.Count); Equal(true, archive.Packs[0].Files.Any(f => f.Path == "tasks/main.lua"));
    }
    private static void ScenarioScriptPackageAdmission()
    {
        foreach (var change in new Action<JsonObject>[] {
            task => task["api"] = 2, task => task["read"] = new JsonArray("private-memory"),
            task => task["read"] = new JsonArray("units", "units"), task => task["operations"] = new JsonArray("unit.move"),
            task => task["operations"] = new JsonArray("scenario.dialog", "scenario.dialog"),
            task => task["recipients"] = new JsonArray(0), task => task["recipients"] = new JsonArray(4, 4),
            task => task["source"]!["path"] = "../escape.lua", task => task["source"]!["sha256"] = new string('0',64),
            task => task["extra"] = true, task => task["execution"] = "unknown",
            task => task["execution"] = "steps", task => task["stateVersion"] = 1,
            task => { task["execution"] = "steps"; task["stateVersion"] = 0; },
            task => { task["execution"] = "coroutine"; task["stateVersion"] = 1; } })
        {
            var pack = new PackInput(); var task = ScenarioTaskInput(pack); change(task); DeclareScenarioTask(pack, task);
            Throws<ContentException>(() => ContentArchive.Capture(pack.Mount()));
        }
        foreach (byte[] bytes in new byte[][] { [0xff], [0xef, 0xbb, 0xbf, 0x20], new byte[65537] })
        {
            var pack = new PackInput(); var task = ScenarioTaskInput(pack); task["source"] = pack.Source("tasks/main.lua", bytes);
            DeclareScenarioTask(pack, task); Throws<ContentException>(() => ContentArchive.Capture(pack.Mount()));
        }
        foreach (int count in new[] { 0, 2, 33 })
        {
            var pack = new PackInput(); var task = ScenarioTaskInput(pack); DeclareScenarioTask(pack, task);
            var tasks = new JsonArray(Enumerable.Range(0, count).Select(_ => task.DeepClone()).ToArray());
            pack.Manifest["scenarios"]![0]!["scripts"] = pack.Source("tasks/catalog.json", new JsonObject
            { ["format"] = "openciv2-scenario-scripts/1", ["tasks"] = tasks }.ToJsonString());
            Throws<ContentException>(() => ContentArchive.Capture(pack.Mount()));
        }
        var changed = new PackInput(); DeclareScenarioTask(changed, ScenarioTaskInput(changed));
        changed.Files["tasks/main.lua"] = [32]; Throws<ContentException>(() => ContentArchive.Capture(changed.Mount()));
    }
    private static void ScenarioScriptOwnerActivation()
    {
        WithDeclaredScenarioOwner("scenario.wait()", (game, runtime) =>
        {
            Equal(false, game.ScenarioScriptsEnabled); Equal(true, game.CanSaveContinuation);
            Throws<InvalidOperationException>(() => game.BindDeclaredScenarioScript("task.main"));
            Equal(1, game.DeclaredScenarioScripts.Count);
        }, enabled: false);
        WithDeclaredScenarioOwner("scenario.wait()", (game, runtime) =>
        {
            Equal(true, game.ScenarioScriptsEnabled); Equal(false, game.CanSaveContinuation);
            Throws<ArgumentException>(() => game.BindDeclaredScenarioScript("task.absent"));
            var client = game.BindDeclaredScenarioScript("task.main");
            Equal(1, client.Grant.Recipients.Count); Equal(game.Player.Identity.Participant, client.Grant.Recipients[0].Participant);
            Equal(ScenarioReadScope.All, client.Grant.Read);
            var money = client.Submit(ScenarioMoneyRequest(7)); int before = runtime.World.Civilizations[4].Gold;
            Equal(true, game.AdvanceOne()); Equal(before + 7, runtime.World.Civilizations[4].Gold);
            Equal(CommandStatus.Completed, client.Result(money.Correlation.Command)!.Status);
            var panel = new SessionPanel(); panel.Bind(game.Player);
            var dialog = new InteractionDialogModel();
            var choice = client.Submit(ScenarioChoiceRequest(game.Player.Identity.Participant));
            Equal(true, game.AdvanceOne()); panel.Follow(choice.Correlation.Command); dialog.Refresh(panel.View);
            var identity = dialog.View!.Identity;
            Equal(true, dialog.Respond(panel, identity, 0));
            Equal<CommandUpdate?>(null, panel.View.Command); Equal<DialogView?>(null, dialog.View);
            Equal(false, dialog.Respond(panel, identity, 0));
            Equal(true, game.AdvanceOne()); panel.Refresh(); dialog.Refresh(panel.View);
            Equal<CommandUpdate?>(null, panel.View.Command); Equal<DialogView?>(null, dialog.View);
            Equal(CommandStatus.Completed, client.Result(choice.Correlation.Command)!.Status);
            var next = client.Submit(ScenarioChoiceRequest(game.Player.Identity.Participant));
            Equal(true, game.AdvanceOne()); panel.Follow(next.Correlation.Command); dialog.Refresh(panel.View);
            Equal(true, dialog.View is not null); Equal(false, dialog.Respond(panel, identity, 0));
            Equal(true, dialog.Respond(panel, dialog.View!.Identity, 1)); Equal(true, game.AdvanceOne());
            game.Revoke(client.Identity);
            Throws<InvalidOperationException>(() => game.BindDeclaredScenarioScript("task.main"));
            Equal(false, game.CanSaveContinuation);
        });
    }
}
