using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class HotseatPlayFixture : IDisposable
    {
        public PlaySessionFixture Shared { get; }
        public HotseatSession Session => (HotseatSession)Shared.Session;
        public int Conceals, Starts, Stops;
        public HotseatPlayFixture((int Round, int Owner)[]? upkeeps = null, bool twoHumans = true, HallOfFame? hall = null,
            Action<CityPassFixture>? prepare = null, Action<SessionRuntime>? beforeSession = null, HotseatInputState? restoredInput = null, Func<OpenCiv2.Formats.Content.NativeCouncilCatalog?>? councilContent = null)
        {
            Shared = new(upkeeps, prepare: f =>
            {
                for (int c = 0; c < EntityLimits.Civilizations; ++c) { f.Data.World.Multiplayer.Saved.Introduced[c] = 1; }
                if (twoHumans)
                {
                    f.Data.AddUnit(1, 2, 4, new(18, 8));
                    f.Data.World.UnitTotals[2] = 1; f.Data.World.Civilizations[2].UnitsActive[4] = 1;
                    f.Data.World.Civilizations[2].MilitaryCount = 1;
                }
                prepare?.Invoke(f);
            }, hotseat: common => new(common, () =>
            {
                ++Conceals;
                if (Shared!.Player is { } outgoing)
                {
                    Shared.Runtime.PrepareHotseatHandoff(outgoing.Identity.Participant);
                    Shared.Player = null!;
                }
            }, result =>
            {
                if (result.PasswordAccepted && Shared!.World.TurnLoopActive)
                { Shared.Player = Shared.Runtime.Bind(new((ulong)result.Civilization), ControllerKind.Frontend); }
            }, () => ++Starts, () => ++Stops, () => { }), secondHuman: twoHumans, hall: hall,
                beforeSession: beforeSession, restoredHotseatInput: restoredInput, councilContent: councilContent);
        }
        public CommandUpdate Round(bool acknowledge = false)
        {
            var notice = Shared.Player?.Identity.Participant ?? Shared.FirstSeat;
            var command = Session.SubmitRound(notice).Correlation.Command;
            return Drive(command, acknowledge);
        }
        public CommandUpdate Drive(CommandId command, bool acknowledge = false)
        {
            for (int i = 0; i < 300; ++i)
            {
                var result = Session.RoundResult(command)!;
                if (result.Status.Terminal()) { return result; }
                if (result.Status == CommandStatus.AwaitingInteraction)
                {
                    if (!acknowledge) { return result; }
                    Equal(true, Shared.Player.Reply(result.Interaction!.Id, 0).Accepted);
                }
                Equal(true, Shared.Runtime.AdvanceOne());
            }
            throw new Exception("Hotseat session did not yield");
        }
        public void Handoff()
        {
            var pending = Session.ResumeHandoff(Session.PendingHandoff!);
            for (int i = 0; i < 4 && pending is not null; ++i)
            { pending = Session.ResumeHandoff(pending, new(true)); }
            Equal(null, Session.PendingHandoff);
        }
        public void Begin()
        {
            Equal(CommandStatus.Completed, Round().Status); Handoff();
            Equal("player_input_required", Shared.Run(Shared.UnitRequest(LocalGameplaySession.Select)).Code);
            Equal(CommandStatus.Completed, Round().Status); Equal(true, Session.NeedsInput);
        }
        public CommandRequest City(string name, int slot, params NamedValue[] values) => new(name,
            new([new("city", new CommandValue.City(new(new((ushort)slot), Shared.World.Entities.Cities.Storage[slot].Token))), .. values]));
        public void Dispose() => Shared.Dispose();
    }

    // N04 human phases use the complete ordinary gameplay graph under the current seat.
    private static void HotseatSessionTwoSeats()
    {
        using var f = new HotseatPlayFixture(); var s = f.Shared; var world = s.World;
        Equal(null, s.Player); f.Begin();
        var first = s.Player; var automation = s.Runtime.Bind(s.FirstSeat, ControllerKind.Automation);
        Equal(true, ObservePlay(s).CanAct); Equal(true, ObservePlay(s).CanAdvance);
        Equal(CommandStatus.Completed, s.Run(s.UnitRequest(LocalGameplaySession.Select)).Status);
        Equal(CommandStatus.Completed, s.Run(s.UnitRequest(PlayerMovementCommands.Move, direction: 1)).Status);
        Equal(CommandStatus.Completed, s.Run(f.City(LocalGameplaySession.RenameCity, 0,
            new NamedValue("name", new CommandValue.Text("First seat city")))).Status);
        Equal("city_not_available", s.Run(f.City(LocalGameplaySession.PrepareCity, 1)).Code);
        Equal(CommandStatus.Completed, s.Run(new CommandRequest(LocalGameplaySession.Rates,
            new([new("tax", new CommandValue.Integer(4)), new("science", new CommandValue.Integer(6))]))).Status);
        Equal(4, world.Civilizations[1].TaxRate);
        var end = s.Run(LocalGameplaySession.EndTurn);
        Equal(CommandStatus.Completed, end.Status); Equal(0L, f.Session.CompletedRounds);
        Equal(false, ObservePlay(s).CanAct); Equal(false, ObservePlay(s).InputRequired);
        Equal("player_input_required", s.Run(s.UnitRequest(LocalGameplaySession.Select)).Code);
        Equal(CommandStatus.Completed, f.Round().Status); Equal(2, f.Session.PendingHandoff!.Civilization);
        f.Handoff(); CheckRevoked(first, AccessFailure.Revoked); CheckRevoked(automation, AccessFailure.Revoked);
        Equal(2, s.Player.Identity.Observer.Value); Equal(false, ObservePlay(s).CanAct);
        Equal(CommandStatus.Completed, f.Round().Status); Equal(true, f.Session.NeedsInput);
        var second = ObservePlay(s);
        Equal(2, second.Observation.Observer.Value); Equal(true, second.CanAct);
        Equal(1, second.Units.Count); Equal(new UnitSlot(1), second.ActiveUnit!.Value.Slot);
        Equal("unit_not_available", s.Run(s.UnitRequest(LocalGameplaySession.Select)).Code);
        Equal(CommandStatus.Completed, s.Run(s.UnitRequest(LocalGameplaySession.Fortify, 1)).Status);
        Equal(CommandStatus.Completed, s.Run(f.City(LocalGameplaySession.RenameCity, 1,
            new NamedValue("name", new CommandValue.Text("Second seat city")))).Status);
        Equal(CommandStatus.Completed, s.Run(f.City(LocalGameplaySession.PrepareCity, 1)).Status);
        Equal("First seat city", world.Entities.Cities.Storage[0].Name);
        Equal("Second seat city", world.Entities.Cities.Storage[1].Name);
        Equal(CommandStatus.Completed, s.Run(LocalGameplaySession.EndTurn).Status);
        Equal(CommandStatus.Completed, f.Round().Status); Equal(1L, f.Session.CompletedRounds);
        Equal(CivilizationSet.Only(1).With(2), world.Globals.HumanPlayers);
        Sequence(new[] { 2 }, s.Saved); Equal(2, f.Conceals); Equal(2, f.Starts); Equal(2, f.Stops);
        Throws<InvalidOperationException>(() => s.Runtime.CaptureSinglePlayerInput()); s.Done();
    }

    private static void HotseatSessionPrivateOrders()
    {
        using var f = new HotseatPlayFixture([]); var s = f.Shared; f.Begin();
        var order = s.Run(LocalGameplaySession.Revolution);
        Equal(CommandStatus.AwaitingInteraction, order.Status);
        Equal(s.FirstSeat, order.Interaction!.Recipient);
        Throws<InvalidOperationException>(() => f.Session.SubmitRound(s.FirstSeat));
        Throws<InvalidOperationException>(() => s.Runtime.PrepareHotseatHandoff(s.FirstSeat));
        Equal(true, s.Player.Reply(order.Interaction.Id, 1).Accepted);
        Throws<InvalidOperationException>(() => f.Session.SubmitRound(s.FirstSeat));
        Equal(CommandStatus.Completed, s.Drive(order.Correlation.Command).Status);
        Equal(CommandStatus.Completed, s.Run(LocalGameplaySession.Advance).Status);
        Equal(false, ObservePlay(s).CanAct);
        Equal(CommandStatus.Completed, f.Round().Status); Equal(true, ObservePlay(s).CanAct);
        s.Done();
    }

    private static void HotseatSessionAiScope()
    {
        using var f = new HotseatPlayFixture(twoHumans: false); var s = f.Shared; f.Begin();
        var outgoing = s.Player;
        Equal(CommandStatus.Completed, s.Run(LocalGameplaySession.EndTurn).Status);
        Equal(CommandStatus.Completed, f.Round().Status);
        Equal(false, f.Session.PendingHandoff!.Human); f.Handoff();
        CheckRevoked(outgoing, AccessFailure.Revoked); Equal(null, s.Player);
        Equal(CommandStatus.Completed, f.Round().Status); Equal(1L, f.Session.CompletedRounds);
        Equal(1, s.World.Multiplayer.LocalHuman); Equal(CivilizationSet.Only(1), s.World.Globals.HumanPlayers);
        Sequence(new[] { 2 }, s.Saved); s.Done();
    }

    private static void HotseatSessionOutcomeBoundary()
    {
        using var f = new HotseatPlayFixture([]); var s = f.Shared; f.Begin();
        s.World.Globals.Status.Scored = true;
        s.World.PendingEndReason = EndReason.Retirement;
        Equal(CommandStatus.Completed, s.Run(f.City(LocalGameplaySession.RenameCity, 0,
            new NamedValue("name", new CommandValue.Text("Before the outcome")))).Status);
        Equal(EndReason.Retirement, s.World.PendingEndReason); Equal(true, s.World.TurnLoopActive);
        Equal(CommandStatus.Completed, s.Run(LocalGameplaySession.EndTurn).Status);
        var report = f.Round(); Equal(CommandStatus.AwaitingInteraction, report.Status);
        Equal(s.FirstSeat, report.Interaction!.Recipient); Equal(0, s.Player.Result(report.Correlation.Command)!.Committed.Count);
        Equal(CommandStatus.Completed, f.Drive(report.Correlation.Command, true).Status);
        Equal(EndReason.None, s.World.PendingEndReason); Equal(true, s.World.TurnLoopActive);
        Equal(CivilizationSet.Only(2), s.World.Globals.HumanPlayers);
        Equal(CivilizationSet.Only(2), s.World.Multiplayer.HotseatParticipants);
        Equal(2, f.Session.PendingHandoff!.Civilization); Equal(false, f.Session.Stopped); s.Done();
    }

    private static void HotseatSessionCancelledPassword()
    {
        using var f = new HotseatPlayFixture([]); var s = f.Shared;
        s.World.Multiplayer.Passwords.Pending[1] = true;
        s.World.Multiplayer.Saved.Passwords = new(Enumerable.Repeat("secret", 8));
        Equal(CommandStatus.Completed, f.Round().Status);
        var password = f.Session.ResumeHandoff(f.Session.PendingHandoff!)!;
        Equal(HotseatHandoffPhase.Password, password.Decision!.Phase);
        var notice = f.Session.ResumeHandoff(password, new(false))!;
        Equal(null, f.Session.ResumeHandoff(notice, new(true)));
        Equal(null, s.Player); Equal(false, s.World.TurnLoopActive);
        Equal(CommandStatus.Completed, f.Round().Status); Equal(true, f.Session.Stopped);
        Equal(1, f.Starts); Equal(1, f.Stops); Equal(1, s.TimerStops); s.Done();
    }
}
