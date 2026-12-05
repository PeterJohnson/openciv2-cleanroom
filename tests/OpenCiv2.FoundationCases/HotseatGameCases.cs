using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // N01 §13, N04 §§2–6, F04 §9 and the architecture's controller/privacy boundary.
    // Actual generation, session scheduler, commands and file writers; authored choices and storage.
    private sealed class HotseatOwnerFixture : IDisposable
    {
        public GeneratedOwnerFixture Shared { get; } = new();
        public HotseatOptionsFixture Options { get; }
        public RosterFixture Roster { get; }
        public GeneratedHotseatServices Services;
        public HotseatGame? Game;
        public SessionRuntime Runtime => Shared.Loaded!;
        public MapPoint Cursor = new(8, 8);
        public int Conceals, Starts, Stops, Resumes;
        public bool FailConceal, FailApply;
        public Action? Concealing;
        public List<int> Applied = [];
        public HotseatOwnerFixture()
        {
            var setup = Shared.Entry;
            setup.Players.Advanced = _ => new(0, new(NoRestart: true));
            Options = new(setup.Players); Roster = new(setup.Players);
            Roster.Tribe = (player, _, _) => player;
            var common = setup.Services;
            var services = Shared.Services;
            Shared.ReadView = () => new(Cursor, null);
            Services = new(new(common.ResetSource, common.LoadContent, common.Size, common.ChooseMap, common.Premade,
                common.Parameters, Options, Roster, common.StopMenuSound, common.Generation!, common.Acceleration),
                services.Values, services.LoadGameplay, services.Movement, services.Ransom, services.Present,
                new(() =>
                {
                    ++Conceals; Equal(null, Game!.Player); Concealing?.Invoke();
                    if (FailConceal) { throw new IOException("Concealment failed"); }
                }, result =>
                {
                    Equal(null, Game!.Player);
                    if (FailApply) { throw new IOException("View preparation failed"); }
                    Applied.Add(result.Civilization);
                    if (result.CenterAndCursor is { } point) { Cursor = point; }
                }, () => ++Starts, () => ++Stops, () => { }, () => ++Resumes), services.Hall, services.Autosave);
        }
        public HotseatGame? Start(Func<short, NewWorldChoice?>? choose = null) => Game = HotseatGame.StartNew(new(923), new(99, 100),
            PreferenceFiles.Capture(Shared.Entry.Runtime.Process), choose ?? (_ => NewWorldChoice.Random), Services, "hotseat-owner");
        public void Dispose() { Game?.Dispose(); Shared.Dispose(); }
    }

    private static void PumpHotseatOwner(HotseatGame game, Func<bool> done)
    {
        for (int steps = 0; steps < 100_000; ++steps)
        {
            if (done()) { return; }
            if (game.PendingHandoff is { ReadyForReply: true } handoff)
            { game.AnswerHandoff(handoff, new(true, "")); continue; }
            if (game.PendingAccess is { } access)
            { Equal(true, game.AnswerAccess(access, true, "")); continue; }
            if (game.Decision?.Interaction is { } interaction)
            {
                var spec = interaction.Spec;
                int choice = spec.TextInput?.SubmitChoice ?? spec.DefaultChoice ?? spec.Choices[0];
                Equal(true, spec.TextInput is { } input ? game.Player!.Reply(interaction.Id, choice, input.InitialText).Accepted
                    : game.Player!.Reply(interaction.Id, choice).Accepted);
            }
            if (!game.AdvanceOne()) { throw new InvalidOperationException("Hotseat owner stalled: " + game.Failure); }
        }
        throw new InvalidOperationException("Hotseat owner exceeded its step budget");
    }

    private static void HotseatOwnerPlayAndFiles()
    {
        using var f = new HotseatOwnerFixture(); f.Options.Timer = _ => 2; var game = f.Start()!;
        Equal(null, game.Player); Equal(false, game.CanSave);
        Throws<InvalidOperationException>(() => game.Bind(ControllerKind.Automation));
        PumpHotseatOwner(game, () => game.CanSave);
        Equal(1, game.Player!.Identity.Observer.Value);
        Equal(true, f.Shared.Files.ContainsKey("Le_Auto.HOT"));
        var autosaved = ClassicFiles.DecodeStoredSave(f.Shared.Files["Le_Auto.HOT"]);
        Equal((short)GameMode.Hotseat, autosaved.Globals.Multiplayer);
        Equal(CivilizationSet.Only(1).With(2), StateConversion.DecodeCivilizations(autosaved.Globals.HumanPlayers));
        var original = game.Player; var automation = game.Bind(ControllerKind.Automation);
        f.Cursor = new(12, 10);
        Equal(CoreSaveStatus.Success, game.SaveClassic("manual.HOT", f.Shared.Storage));
        var saved = ClassicFiles.DecodeStoredSave(f.Shared.Files["manual.HOT"]);
        Equal(CivilizationSet.Only(1).With(2), StateConversion.DecodeCivilizations(saved.Globals.HumanPlayers));
        Equal((short)GameMode.Hotseat, saved.Globals.Multiplayer);
        var unit = automation.OwnUnits().Records.First(u => u.Type.Value == 0);
        var found = automation.Submit(new(LocalGameplaySession.Found, new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))])));
        PumpHotseatOwner(game, () => RequiredResult(automation, found.Correlation.Command).Status.Terminal());
        Equal(CommandStatus.Completed, RequiredResult(automation, found.Correlation.Command).Status);
        Equal(1, game.Player!.OwnCities().Records.Count);
        f.Concealing = () =>
        {
            CheckRevoked(original, AccessFailure.Revoked); CheckRevoked(automation, AccessFailure.Revoked);
            Throws<AccessException>(() => automation.Submit(new(LocalGameplaySession.EndTurn, new([]))));
        };
        // Founding consumes the last active settler; handled input must request the next round step.
        Throws<InvalidOperationException>(() => game.SaveClassic("early.HOT", f.Shared.Storage));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        CheckRevoked(original, AccessFailure.Revoked); CheckRevoked(automation, AccessFailure.Revoked);
        Equal(0, game.Player!.OwnCities().Records.Count);
        Equal(new MapPoint(12, 10), f.Runtime.World.Multiplayer.Saved.Centers[1]);
        var second = game.Player;
        _ = second.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 1);
        CheckRevoked(second, AccessFailure.Revoked); Equal(1, game.Player!.OwnCities().Records.Count);
        Equal(true, game.CompletedRounds >= 1); Equal(true, f.Starts >= 3); Equal(true, f.Stops >= 2);
        Equal("saves", f.Shared.Directories[^1]);

        // P06 preparation publishes a model without consuming N04's retained
        // player input. Idle desktop pumping must not invalidate and recalculate it.
        var ownCity = game.Player.OwnCities().Records.Single();
        var target = new CityTarget(ownCity.Slot, ownCity.Token);
        var prepare = game.Player.Submit(new(LocalGameplaySession.PrepareCity,
            new([new("city", new CommandValue.City(target))])));
        PumpHotseatOwner(game, () => RequiredResult(game.Player!, prepare.Correlation.Command).Status.Terminal());
        Equal(CommandStatus.Completed, RequiredResult(game.Player, prepare.Correlation.Command).Status);
        var report = game.Player.ObserveCity(target) ?? throw new InvalidOperationException("Missing prepared hotseat city report");
        Equal(true, game.CanSave);
        for (int tick = 0; tick < 4; ++tick)
        {
            Equal(false, game.AdvanceOne());
            Equal(report, game.Player.ObserveCity(target));
            Equal(report.Observation.Revision, game.Player.OwnCities().Observation.Revision);
        }
        _ = game.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        Equal(null, game.Player!.ObserveCity(target));
    }

    private static void InstallHotseatOwnerDecision(HotseatOwnerFixture f)
    {
        var load = f.Services.LoadGameplay;
        f.Services = f.Services with
        {
            LoadGameplay = (runtime, starts) =>
        {
            runtime.RegisterCommand(CommandDefinitionFor(_ => DecisionContinuation(new ParticipantId(2), context =>
            { Equal(1, context.Actor.Civilization.Value); })));
            return load(runtime, starts);
        }
        };
    }

    private static void HotseatOwnerPrivateDecision()
    {
        using var f = new HotseatOwnerFixture(); InstallHotseatOwnerDecision(f);
        var game = f.Start()!; PumpHotseatOwner(game, () => game.CanSave);
        var original = game.Player!; var originalIdentity = original.Identity; var automation = game.Bind(ControllerKind.Automation);
        Equal(originalIdentity, game.PrepareEncyclopedia()!.Observer);
        var w = f.Runtime.World;
        w.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == 2 ? "Secret" : ""));
        w.Multiplayer.Passwords.Pending[2] = true;
        var actors = (w.Globals.PlayerCiv, w.Globals.TurnCiv, w.Multiplayer.LocalHuman, w.Globals.HumanPlayers, w.TurnLoopActive);
        int gold = w.Civilizations[1].Gold;
        var command = original.Submit(CommandRequestFor()).Correlation.Command;
        var queued = automation.Submit(CommandRequestFor());
        Equal(CommandStatus.Rejected, queued.Status); Equal("decision_or_command_pending", queued.Code);
        PumpHotseatOwner(game, () => game.PendingAccess is not null);
        Equal(null, game.Player); Equal(null, game.Decision); Equal(false, game.CanSave);
        Equal(null, game.PrepareEncyclopedia());
        CheckRevoked(original, AccessFailure.Revoked); CheckRevoked(automation, AccessFailure.Revoked);
        var access = game.PendingAccess!;
        Equal(2, access.Civilization.Value); Equal(true, access.PasswordRequired);
        Equal(false, game.AnswerAccess(access, false)); Equal(false, game.AdvanceOne());
        Throws<ArgumentException>(() => game.AnswerAccess(access, true));
        Equal(false, game.AnswerAccess(access, true, "secret"));
        Equal(true, game.PendingAccess!.IncorrectPassword);
        Throws<InvalidOperationException>(() => game.AnswerAccess(access, true, "Secret"));
        Equal(true, game.AnswerAccess(game.PendingAccess, true, "Secret"));
        Equal(actors, (w.Globals.PlayerCiv, w.Globals.TurnCiv, w.Multiplayer.LocalHuman, w.Globals.HumanPlayers, w.TurnLoopActive));
        Equal(false, w.Multiplayer.Passwords.Pending[2]);
        var recipient = game.Player!; var pending = game.Decision!;
        Equal(null, game.PrepareEncyclopedia()); // Authenticated interjection is not normal-seat browsing authority.
        Equal(2, recipient.Identity.Observer.Value); Equal(0, pending.Committed.Count);
        Equal(command, pending.Correlation.Command);
        Throws<InvalidOperationException>(() => game.Bind(ControllerKind.Automation));
        Equal(CommandStatus.Rejected, recipient.Submit(new(LocalGameplaySession.EndTurn, new([]))).Status);
        Equal(true, recipient.Reply(pending.Interaction!.Id, 4).Accepted);
        Equal(false, recipient.Reply(pending.Interaction.Id, 2).Accepted);
        PumpHotseatOwner(game, () => game.PendingAccess is not null);
        CheckRevoked(recipient, AccessFailure.Revoked); Equal(1, game.PendingAccess!.Civilization.Value);
        Equal(null, game.Decision); Equal(gold - 1, w.Civilizations[1].Gold);
        Equal(true, game.AnswerAccess(game.PendingAccess, true));
        Equal(1, game.Player!.Identity.Observer.Value); Equal(true, game.CanSave);
        Equal(game.Player.Identity, game.PrepareEncyclopedia()!.Observer);
        Equal(false, originalIdentity.Controller == game.Player.Identity.Controller);
        Equal(CommandStatus.Completed, RequiredResult(game.Player, command).Status);
        Equal(null, game.Player.Result(queued.Correlation.Command));
        Equal(actors, (w.Globals.PlayerCiv, w.Globals.TurnCiv, w.Multiplayer.LocalHuman, w.Globals.HumanPlayers, w.TurnLoopActive));
        Throws<AccessException>(() => recipient.Reply(pending.Interaction.Id, 4));
    }

    private static void HotseatOwnerStopsAndWithdrawal()
    {
        foreach (string boundary in new[] { "handoff", "input", "private", "withdrawn" })
        {
            using var f = new HotseatOwnerFixture(); InstallHotseatOwnerDecision(f);
            var game = f.Start()!;
            PumpHotseatOwner(game, () => boundary == "handoff" ? game.PendingHandoff is { ReadyForReply: true } : game.CanSave);
            var previous = game.Player;
            if (boundary is "private" or "withdrawn")
            {
                _ = previous!.Submit(CommandRequestFor());
                PumpHotseatOwner(game, () => game.PendingAccess is not null);
                if (boundary == "withdrawn")
                {
                    var stale = game.PendingAccess!;
                    Equal(1, game.ExpireInteractions(50)); // Actual declared timeout withdraws the decision while concealed.
                    Throws<InvalidOperationException>(() => game.AnswerAccess(stale, true, ""));
                    Equal(true, game.AdvanceOne()); Equal(1, game.PendingAccess!.Civilization.Value);
                    Equal(true, game.AnswerAccess(game.PendingAccess, true));
                    PumpHotseatOwner(game, () => game.CanSave);
                }
            }
            game.RequestStop();
            Equal(true, game.Stopped); Equal(false, game.Busy); Equal(false, game.CanSave);
            Equal(false, game.NeedsInput); Equal(null, game.PendingAccess); Equal(null, game.PendingHandoff);
            Equal(null, game.Decision); Equal(false, game.AdvanceOne()); Equal("", game.Failure);
            if (previous is not null) { CheckRevoked(previous, AccessFailure.SessionEnded); }
        }
    }

    private static void HotseatOwnerCandidateFailures()
    {
        using var active = new HotseatOwnerFixture(); var game = active.Start()!;
        PumpHotseatOwner(game, () => game.CanSave); var player = game.Player!;
        foreach (string failure in new[] { "cancel", "content", "presentation" })
        {
            using var candidate = new HotseatOwnerFixture();
            candidate.Shared.FailContent = failure == "content";
            candidate.Shared.FailPresentation = failure == "presentation";
            if (failure == "cancel") { Equal(null, candidate.Start(_ => null)); }
            else
            {
                Throws<IOException>(() => candidate.Start());
                Throws<AccessException>(() => candidate.Runtime.AddParticipant(new(1)));
            }
            Equal(1, player.Identity.Observer.Value); Equal(true, game.CanSave);
        }
        using var retry = new HotseatOwnerFixture(); int attempts = 0;
        retry.Shared.Entry.Players.Difficulty = _ => attempts == 1 ? -1 : 3;
        var retried = retry.Start(_ => { ++attempts; return NewWorldChoice.Random; })!;
        Equal(2, attempts); Equal(1, retry.Shared.ContentLoads);
        PumpHotseatOwner(retried, () => retried.CanSave);
    }

    private static void HotseatOwnerConcealFailure()
    {
        foreach (bool apply in new[] { false, true })
        {
            using var f = new HotseatOwnerFixture(); var game = f.Start()!;
            PumpHotseatOwner(game, () => game.CanSave);
            var player = game.Player!; var automation = game.Bind(ControllerKind.Automation);
            f.FailApply = apply; f.FailConceal = !apply;
            _ = player.Submit(new(LocalGameplaySession.EndTurn, new([])));
            Throws<IOException>(() => PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2));
            CheckRevoked(player, AccessFailure.SessionEnded); CheckRevoked(automation, AccessFailure.SessionEnded);
            Equal(null, game.Player); Equal(true, game.Stopped); Equal(false, game.Busy);
            Equal(false, game.AdvanceOne()); Equal(1, f.Applied.Count);
            Equal(apply ? "hotseat_handoff_failed" : "hotseat_owner_failed", game.Failure);
        }
    }

    private static void HotseatOwnerHostDecision()
    {
        using var f = new HotseatOwnerFixture(); var load = f.Services.LoadGameplay;
        f.Services = f.Services with
        {
            LoadGameplay = (runtime, starts) =>
        {
            var world = runtime.World;
            world.Multiplayer.LocalHuman = 2; world.Multiplayer.ResumeEvent = 1;
            world.Events.Loaded = true;
            var entry = world.Events.Collection.Append();
            entry.Values.Trigger = EventTrigger.Turn; entry.Values.Turn = -1;
            entry.Values.Actions.Text = entry.Values.Actions.JustOnce = entry.Values.Actions.ChangeMoney = true;
            entry.Values.MoneyReceiverCiv = 1; entry.Values.MoneyAmount = 7;
            entry.SetString(Event.TextBegin, new("Private opening event"));
            return load(runtime, starts);
        }
        };
        var game = f.Start()!; int gold = f.Runtime.World.Civilizations[1].Gold;
        PumpHotseatOwner(game, () => game.PendingAccess is not null);
        Equal(0, f.Applied.Count); Equal(2, game.PendingAccess!.Civilization.Value);
        Equal(null, game.Decision); Equal(null, game.Player);
        var actors = (f.Runtime.World.Globals.PlayerCiv, f.Runtime.World.Globals.TurnCiv, f.Runtime.World.Multiplayer.LocalHuman);
        Equal(gold + 7, f.Runtime.World.Civilizations[1].Gold);
        Equal(true, game.AnswerAccess(game.PendingAccess, true));
        var recipient = game.Player!; var decision = game.Decision!;
        Equal(0, decision.Committed.Count); Equal(0, decision.Result.Count);
        Equal(true, recipient.Reply(decision.Interaction!.Id, 0).Accepted);
        PumpHotseatOwner(game, () => game.PendingHandoff is not null && game.Player is null);
        Equal(null, game.Player); CheckRevoked(recipient, AccessFailure.Revoked);
        Equal(actors, (f.Runtime.World.Globals.PlayerCiv, f.Runtime.World.Globals.TurnCiv, f.Runtime.World.Multiplayer.LocalHuman));
        Equal(true, f.Runtime.World.Events.Collection.At(0).Values.Actions.Consumed);
        Equal(gold + 7, f.Runtime.World.Civilizations[1].Gold);
        PumpHotseatOwner(game, () => game.CanSave); Equal(1, game.Player!.Identity.Observer.Value);
    }

    private static void HotseatOwnerPasswordHandoff()
    {
        using var f = new HotseatOwnerFixture(); var game = f.Start()!;
        f.Runtime.World.Multiplayer.Passwords.Pending[1] = true;
        f.Runtime.World.Multiplayer.Saved.Passwords = new(Enumerable.Repeat("Secret", 8));
        PumpHotseatOwner(game, () => game.PendingHandoff is { ReadyForReply: true, Human: true });
        var first = game.PendingHandoff!;
        Equal(HotseatHandoffPhase.Password, first.Decision!.Phase);
        Throws<ArgumentException>(() => game.AnswerHandoff(first, new(true)));
        Equal(first, game.PendingHandoff); Equal(false, game.Stopped); Equal("", game.Failure);
        game.AnswerHandoff(first, new(true, "secret"));
        Equal(true, game.PendingHandoff!.Decision!.IncorrectPassword);
        Throws<InvalidOperationException>(() => game.AnswerHandoff(first, new(true, "Secret")));
        game.AnswerHandoff(game.PendingHandoff!, new(false));
        Equal(null, game.Player); Equal(false, f.Runtime.World.TurnLoopActive);
        PumpHotseatOwner(game, () => game.Stopped && !game.Busy);
        Equal(null, game.Player); Equal(false, game.CanSave); Equal(false, game.AdvanceOne());
        Equal(true, f.Runtime.World.Multiplayer.Passwords.Pending[1]);
    }
}
