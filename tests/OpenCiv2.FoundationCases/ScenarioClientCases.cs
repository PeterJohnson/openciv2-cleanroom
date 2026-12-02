using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Shared native/WASM Lua integration uses the actual packaged scenario owner.
    public static void WithNativeScenarioOwner(Action<SinglePlayerGame, SessionRuntime> run, string? home = null)
    {
        using var fixture = new LoadedOwnerFixture();
        if (home is not null) { fixture.Services = fixture.Services with { HomeDirectory = home }; }
        using var game = StartNativeOwner(fixture, NativeOwnerSelection(fixture, []));
        run(game, fixture.Candidate!);
    }

    private static ScenarioGrant ScenarioAccess(ScenarioReadScope read, string[] operations, params ScenarioRecipient[] recipients)
        => new(read, new(operations), new(recipients));
    private static CommandRequest ScenarioMoneyRequest(int amount, int civilization = 4) => new(SessionRuntime.ScenarioMoney,
        new([new("civilization", new CommandValue.Civilization(new((byte)civilization))), new("amount", new CommandValue.Integer(amount))]));
    private static CommandRequest ScenarioChoiceRequest(ParticipantId recipient, bool timeout = false) => new(SessionRuntime.ScenarioDialog,
        new([new("recipient", new CommandValue.Text(recipient.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))),
            new("spec", new CommandValue.Text(timeout ?
                """{"version":1,"kind":"choose","prompt":"Private 世界 branch","options":[{"id":"accept","label":"Accept"},{"id":"decline","label":"Decline"}],"timeout_ms":100,"default":"decline"}""" :
                """{"version":1,"kind":"choose","prompt":"Private 世界 branch","options":[{"id":"accept","label":"Accept"},{"id":"decline","label":"Decline"}]}"""))]));
    private static void ScenarioClientOwnedReads()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
        var runtime = f.Candidate!;
        var before = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, []));
        Equal(game.NativeScenarioId, client.Identity.ScenarioId); Equal(ReplayScript, client.Identity.ScriptSha256);
        var units = client.Units(); Equal(true, units.Total > game.Player.OwnUnits().Records.Count);
        Equal(true, units.Items.Any(u => u.Owner != game.Player.Identity.Observer)); Equal(false, units.Stale);
        Equal(0, client.Units(int.MaxValue).Items.Count); Throws<ArgumentOutOfRangeException>(() => client.Units(0, 33));
        var map = client.Map(); Equal(runtime.World.Map.Geometry.Width, map.Width);
        Equal(runtime.World.Map.Tiles.Length, map.Tiles.Total); Equal(32, map.Tiles.Items.Count);
        Equal(8, client.Civilizations().Total); Equal(runtime.World.Civilizations[4].Gold, client.Civilizations().Items[4].Gold);
        var cities = client.Cities(); Equal(runtime.World.Entities.Cities.Scanned.ToArray().Count(c => c.Token.Occupied), cities.Total);
        Equal(before, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
        var civilizations = client.Civilizations();
        runtime.World.Civilizations[4].Gold += 1; runtime.Publish();
        Equal(true, client.Units(revision: units.Revision).Stale);
        Equal(civilizations.Items[4].Gold + 1, client.Civilizations().Items[4].Gold);
        var restricted = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioMoney]));
        Throws<UnauthorizedAccessException>(() => restricted.Units()); Throws<UnauthorizedAccessException>(() => restricted.Map());
        var forged = restricted.Grant with { Read = ScenarioReadScope.All }; Equal(ScenarioReadScope.All, forged.Read);
        Throws<UnauthorizedAccessException>(() => restricted.Civilizations());
        Equal("command_not_available", restricted.Submit(ScenarioChoiceRequest(game.Player.Identity.Participant)).Code);
        Equal("command_not_available", client.Submit(ScenarioMoneyRequest(5)).Code);
        Equal("command_not_available", game.Player.Submit(ScenarioMoneyRequest(5)).Code);
        using var developer = new LeaseDisposal(runtime, runtime.Bind(game.Player.Identity.Participant, ControllerKind.Frontend, AccessClass.Developer));
        Equal(false, developer.Client.Commands().Any(d => d.Name.StartsWith("scenario.", StringComparison.Ordinal)));
        Equal("command_not_available", developer.Client.Submit(ScenarioMoneyRequest(5)).Code);
    }

    // Only disposes a test binding, never the game owner.
    private sealed class LeaseDisposal(SessionRuntime runtime, IPlayerClient client) : IDisposable
    {
        public IPlayerClient Client { get; } = client;
        public void Dispose() => runtime.Revoke(Client.Identity.Controller);
    }

    private static void ScenarioClientEffectsAndPrivacy()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
        var seat = runtime.AddParticipant(new(2)); var recipient = runtime.Bind(seat, ControllerKind.Frontend);
        var automation = runtime.Bind(seat, ControllerKind.Automation);
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All,
            [SessionRuntime.ScenarioMoney, SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, new(2))));
        var other = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, [SessionRuntime.ScenarioMoney]));
        int gold = runtime.World.Civilizations[4].Gold; var random = runtime.GameplayRandom.Capture();
        var money = client.Submit(ScenarioMoneyRequest(23)); Equal(CommandStatus.Pending, money.Status);
        Equal(null, game.Player.Result(money.Correlation.Command)); Equal(null, other.Result(money.Correlation.Command));
        Equal("decision_or_command_pending", other.Submit(ScenarioMoneyRequest(3)).Code);
        Equal(true, game.AdvanceOne()); var done = client.Result(money.Correlation.Command)!;
        Equal(CommandStatus.Completed, done.Status); Equal(1, done.Committed.Count); Equal(gold + 23, runtime.World.Civilizations[4].Gold);
        Equal(null, game.Player.Result(money.Correlation.Command)); Equal(random, runtime.GameplayRandom.Capture());
        Equal("recipient_not_granted", client.Submit(ScenarioChoiceRequest(game.Player.Identity.Participant)).Code);
        var choice = client.Submit(ScenarioChoiceRequest(seat)); Equal(true, game.AdvanceOne());
        var pending = client.Result(choice.Correlation.Command)!; Equal(CommandStatus.AwaitingInteraction, pending.Status);
        Equal(null, game.Player.Result(choice.Correlation.Command));
        var visible = recipient.Result(choice.Correlation.Command)!;
        Equal("Private 世界 branch", visible.Interaction!.Spec.Prompt); Equal(0, visible.Committed.Count); Equal(0, visible.Result.Count);
        Equal(false, game.Player.Reply(visible.Interaction.Id, 0).Accepted);
        Equal(false, automation.Reply(visible.Interaction.Id, 0).Accepted);
        Equal(true, recipient.Reply(visible.Interaction.Id, 0).Accepted);
        Equal(false, client.Cancel(choice.Correlation.Command).Accepted);
        var identity = client.Identity; game.Revoke(identity); Throws<AccessException>(() => client.Units());
        Equal(true, game.AdvanceOne()); Equal(false, game.Busy); Equal(gold + 23, runtime.World.Civilizations[4].Gold);
        Equal(false, game.AdvanceOne()); // The accepted reply cannot be replayed by revocation.
        Equal(true, recipient.Updates().Any(u => u.Correlation.Command == choice.Correlation.Command && u.Status == CommandStatus.Pending));
        Equal(null, recipient.Result(choice.Correlation.Command));
        Equal(0, game.Player.Updates().Count);
    }

    private static void ScenarioClientRevocationAndRecipients()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
        var seat = runtime.AddParticipant(new(2)); var player = runtime.Bind(seat, ControllerKind.Frontend);
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All,
            [SessionRuntime.ScenarioMoney, SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, new(2))));
        int gold = runtime.World.Civilizations[4].Gold;
        var request = client.Submit(ScenarioMoneyRequest(int.MaxValue)); var id = client.Identity; game.Revoke(id);
        Equal(true, game.AdvanceOne()); Equal(gold, runtime.World.Civilizations[4].Gold);
        Throws<AccessException>(() => client.Result(request.Correlation.Command));
        var next = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, [SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, new(2))));
        var prompt = next.Submit(ScenarioChoiceRequest(seat)); Equal(true, game.AdvanceOne()); var interaction = next.Result(prompt.Correlation.Command)!.Interaction!;
        runtime.ReassignParticipant(seat, new(3)); Throws<AccessException>(() => player.Reply(interaction.Id, 0));
        var replacement = runtime.Bind(seat, ControllerKind.Frontend); Equal(null, replacement.Result(prompt.Correlation.Command));
        Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, next.Result(prompt.Correlation.Command)!.Status);
        Equal(new CommandValue.Text("Cancelled"), CommandDescriptor.Value(next.Result(prompt.Correlation.Command)!.Result, "outcome"));
        Equal("recipient_not_granted", next.Submit(ScenarioChoiceRequest(seat)).Code); Equal(8, next.Civilizations().Total);
        var timed = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, new(3))));
        var timeout = timed.Submit(ScenarioChoiceRequest(seat, timeout: true)); Equal(true, game.AdvanceOne());
        ulong deadline = timed.Result(timeout.Correlation.Command)!.Interaction!.Spec.Deadline!.Value;
        Equal(1, runtime.ExpireInteractions(deadline)); Equal(true, game.AdvanceOne());
        var result = timed.Result(timeout.Correlation.Command)!;
        Equal(new CommandValue.Text("TimedOut"), CommandDescriptor.Value(result.Result, "outcome"));
        Equal(new CommandValue.Text("decline"), CommandDescriptor.Value(result.Result, "choice"));
        Equal(new CommandValue.Boolean(true), CommandDescriptor.Value(result.Result, "default_used"));
        // A stale recipient fails before any prompt is delivered, including between admission and execution.
        var stale = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, new(3))));
        var admitted = stale.Submit(ScenarioChoiceRequest(seat)); runtime.ReassignParticipant(seat, new(2)); Equal(true, game.AdvanceOne());
        Equal(CommandStatus.Failed, stale.Result(admitted.Correlation.Command)!.Status);
    }

    private static void ScenarioClientOwnerPersistenceBoundary()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
        Throws<ArgumentException>(() => game.BindScenario("invalid", 1, ScenarioAccess(ScenarioReadScope.All, [])));
        Equal(CoreSaveStatus.Success, game.SaveContinuation("before.oc2save", f.Source.Storage));
        var grant = ScenarioAccess(ScenarioReadScope.All, [SessionRuntime.ScenarioMoney]);
        var client = game.BindScenario(ReplayScript, 1, grant);
        var money = client.Submit(ScenarioMoneyRequest(int.MaxValue)); Equal(true, game.AdvanceOne()); Equal(30000, runtime.World.Civilizations[4].Gold);
        Equal(CommandStatus.Completed, client.Result(money.Correlation.Command)!.Status);
        var negative = client.Submit(ScenarioMoneyRequest(int.MinValue)); Equal(true, game.AdvanceOne()); Equal(0, runtime.World.Civilizations[4].Gold);
        Equal(CommandStatus.Completed, client.Result(negative.Correlation.Command)!.Status);
        var identity = client.Identity; game.Revoke(identity);
        Throws<NotSupportedException>(() => game.SaveContinuation("incomplete.oc2save", f.Source.Storage));
        Equal(false, f.Source.Files.ContainsKey("incomplete.oc2save"));
        f.Source.Files.Clear(); OwnedCommand(game, SinglePlayerSession.Advance); OwnedCommand(game, SinglePlayerSession.EndTurn); OwnedCommand(game, SinglePlayerSession.Advance);
        Equal(0, f.Source.Files.Count); // No replacement or backup rotation can publish an incomplete continuation.
        game.Dispose(); Throws<AccessException>(() => client.Commands());
    }

    private static void ScenarioClientAdmissionAndBudget()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
        var grant = ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioMoney]);
        Throws<ArgumentException>(() => game.BindScenario(ReplayScript, 2, grant));
        Throws<ArgumentException>(() => game.BindScenario(ReplayScript, 1, grant with { Read = (ScenarioReadScope)32 }));
        Throws<ArgumentException>(() => game.BindScenario(ReplayScript, 1, grant with { Operations = new(["unit.move"]) }));
        Throws<ArgumentException>(() => game.BindScenario(ReplayScript, 1, grant with
        { Operations = new([SessionRuntime.ScenarioMoney, SessionRuntime.ScenarioMoney]) }));
        var client = game.BindScenario(ReplayScript, 1, grant);
        CommandId first = default;
        for (int i = 0; i < 64; ++i)
        {
            var command = client.Submit(ScenarioMoneyRequest(0)); Equal(CommandStatus.Pending, command.Status);
            if (i == 0) { first = command.Correlation.Command; }
            Equal("decision_or_command_pending", game.Player.Submit(new(SinglePlayerSession.Advance, new([]))).Code);
            Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, client.Result(command.Correlation.Command)!.Status);
        }
        Equal("scenario_command_budget", client.Submit(ScenarioMoneyRequest(0)).Code);
        Equal(true, game.RetireCommand(first)); Equal(null, client.Result(first));
        var replacement = client.Submit(ScenarioMoneyRequest(0)); Equal(CommandStatus.Pending, replacement.Status);
        Equal(true, client.Cancel(replacement.Correlation.Command).Accepted); Equal(true, game.AdvanceOne());
        Equal(CommandStatus.Cancelled, client.Result(replacement.Correlation.Command)!.Status);
    }
}
