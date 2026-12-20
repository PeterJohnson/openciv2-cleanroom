using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static byte[] DesktopHotseatSave()
    {
        using var fixture = new HotseatLoadFixture();
        return fixture.Input.Bytes;
    }

    // N04 §2 saved-game entry, N01 §13 and actual F06 reader/events/cleanup.
    private sealed class HotseatLoadFixture : IDisposable
    {
        public HotseatOwnerFixture Original { get; } = new();
        public LoadedOwnerFixture Input { get; } = new();
        public LoadedHotseatServices Services;
        public HotseatGame? Game;
        public SessionRuntime Runtime => Input.Candidate!;
        public MapPoint Cursor = new(12, 10);
        public int Conceals, Starts;
        public HotseatLoadFixture()
        {
            var source = Original.Start()!; PumpHotseatOwner(source, () => source.CanSave);
            _ = source.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(source, () => source.CanSave && source.Player!.Identity.Observer.Value == 2);
            Original.Cursor = Cursor;
            Equal(CoreSaveStatus.Success, source.SaveClassic("resume.HOT", Original.Shared.Storage));
            Input.Bytes = Original.Shared.Files["resume.HOT"];
            Input.Source.ReadView = () => new(Cursor, null);
            var common = Input.Services;
            Services = new(common with
            {
                LoadGameplay = (runtime, files) =>
            { Cursor = files.Cursor; return common.LoadGameplay(runtime, files); }
            }, new(
                () => { ++Conceals; Equal(null, Game!.Player); }, result =>
                { if (result.CenterAndCursor is { } center) { Cursor = center; } },
                () => ++Starts, () => { }, () => { }, () => { }));
        }
        public (CoreLoadStatus Status, HotseatGame? Game) Load()
        {
            var result = HotseatGame.LoadClassic(new(984), new(123, 456),
                PreferenceFiles.Capture(Input.Source.Entry.Runtime.Process), "C:\\saves\\resume.HOT", Services);
            Game = result.Game;
            return result;
        }
        public int Scenario(bool protect = false)
        {
            int removed = Input.Scenario(); // Use an owned type/seat for the invalid unit.
            var saved = ClassicFiles.DecodeStoredSave(Input.Bytes);
            var units = saved.Units.ToArray(); units[removed] = units[removed] with { Owner = new(2), Type = new(0) };
            Input.Bytes = ClassicFiles.EncodeStoredSave(saved with
            {
                Units = new(units),
                Multiplayer = saved.Multiplayer! with
                { EncodedPasswords = PasswordConversion.Encode(new(Enumerable.Range(0, 8).Select(c => protect && c == 2 ? "Secret" : ""))) }
            });
            Input.Events = new([new(new()
        {
            Trigger = EventTrigger.ScenarioLoaded, MoneyReceiverCiv = 2, MoneyAmount = 7,
            Actions = new() { ChangeMoney = true, Text = true, JustOnce = true }
        }, new(Enumerable.Range(0, Event.StringCount).Select(i => i == 4 ? "Private loaded message" : null)))]);
            return removed;
        }
        public void Dispose() { Game?.Dispose(); Input.Dispose(); Original.Dispose(); }
    }

    private static void HotseatLoadedResume()
    {
        using var f = new HotseatLoadFixture();
        var before = SinglePlayerSnapshot.Capture(f.Original.Game!.Player!);
        var selected = ClassicFiles.DecodeStoredSave(f.Input.Bytes);
        f.Input.Bytes = ClassicFiles.EncodeStoredSave(selected with { Multiplayer = selected.Multiplayer! with { DoubleMovement = 1 } });
        Equal(CoreLoadStatus.Success, f.Load().Status); var game = f.Game!; var w = f.Runtime.World;
        int turn = w.Globals.Turn, gold = w.Civilizations[2].Gold;
        Equal(false, game.Ready); Equal(null, game.Player); Equal(false, game.CanSave);
        Equal(false, f.Runtime.Process.Rules.DoubleMovementApplied);
        Throws<InvalidOperationException>(() => game.Bind(ControllerKind.Frontend));
        PumpHotseatOwner(game, () => game.Ready);
        Equal(null, game.Player); Equal(0, f.Starts); Equal(0L, game.CompletedRounds);
        Equal(2, w.Multiplayer.ResumeCiv); Equal(turn, (int)w.Globals.Turn); Equal(gold, w.Civilizations[2].Gold);
        Equal(GameRuleIdentityContent.Create(GameplayContent.Builtin, f.Runtime.Process.Rules.Definitions), game.RuleIdentity);
        Equal(true, f.Runtime.Process.Rules.DoubleMovementApplied);
        PumpHotseatOwner(game, () => game.CanSave);
        Equal(2, game.Player!.Identity.Observer.Value); Equal(gold, w.Civilizations[2].Gold); Equal(turn, (int)w.Globals.Turn);
        Equal(new MapPoint(12, 10), f.Cursor); Equal(1, f.Input.Reads); Equal(1, f.Input.Music);
        Equal(before, SinglePlayerSnapshot.Capture(f.Original.Game.Player!));
        Equal(CoreSaveStatus.Success, game.SaveClassic("resaved.HOT", f.Input.Source.Storage));
        var saved = ClassicFiles.DecodeStoredSave(f.Input.Source.Files["resaved.HOT"]);
        Equal((short)GameMode.Hotseat, saved.Globals.Multiplayer);
        Equal(CivilizationSet.Only(1).With(2), StateConversion.DecodeCivilizations(saved.Globals.HumanPlayers));
        _ = game.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 1);
        Equal(true, game.CompletedRounds >= 1); Equal(0, w.Multiplayer.ResumeCiv);
    }

    private static void HotseatLoadedPrivateEvents()
    {
        using var f = new HotseatLoadFixture();
        int removed = f.Scenario(protect: true);
        _ = f.Load(); var game = f.Game!; var w = f.Runtime.World; int gold = w.Civilizations[2].Gold;
        PumpHotseatOwner(game, () => game.PendingAccess is not null);
        var access = game.PendingAccess!;
        Equal(2, access.Civilization.Value); Equal(true, access.PasswordRequired); Equal(false, game.Ready); Equal(null, game.Player);
        Equal(gold + 7, w.Civilizations[2].Gold); Equal(true, w.Entities.Units.Storage[removed].Token.Occupied);
        Equal(false, game.AnswerAccess(access, true, "secret")); Equal(null, game.Player);
        Equal(true, game.AnswerAccess(game.PendingAccess!, true, "Secret"));
        var player = game.Player!; var decision = game.Decision!.Interaction!;
        Equal("Private loaded message", decision.Spec.Prompt);
        Equal(CommandStatus.Rejected, player.Submit(new(LocalGameplaySession.EndTurn, new([]))).Status);
        Equal(true, player.Reply(decision.Id, 0).Accepted);
        PumpHotseatOwner(game, () => game.Ready);
        Equal(false, w.Entities.Units.Storage[removed].Token.Occupied);
        Equal(true, w.Events.Collection.At(0).Values.Actions.Consumed);
        Equal(0L, game.CompletedRounds); Equal(1, f.Input.Reads); Equal(1, f.Input.Parses); Equal(1, f.Input.Music);
        PumpHotseatOwner(game, () => game.CanSave);
        CheckRevoked(player, AccessFailure.Revoked);
        Equal(2, game.Player!.Identity.Observer.Value); Equal(gold + 7, w.Civilizations[2].Gold);
    }

    private static void HotseatLoadedFailures()
    {
        using var f = new HotseatLoadFixture();
        var original = SinglePlayerSnapshot.Capture(f.Original.Game!.Player!);
        var good = f.Input.Bytes; f.Input.Bytes = [1, 2, 3];
        var result = f.Load(); Equal(CoreLoadStatus.Input, result.Status); Equal(null, result.Game);
        Equal(false, f.Runtime.Active); Equal(original, SinglePlayerSnapshot.Capture(f.Original.Game.Player!));
        f.Input.Bytes = good; f.Input.FailMusic = true;
        _ = f.Load(); var failed = f.Game!;
        PumpHotseatOwner(failed, () => failed.Stopped);
        Equal(false, failed.Ready); Equal("operation_exception", failed.Failure); Equal(null, failed.Player);
        Equal(original, SinglePlayerSnapshot.Capture(f.Original.Game.Player!));
        failed.Dispose(); f.Game = null; f.Input.FailMusic = false;
        _ = f.Load(); PumpHotseatOwner(f.Game!, () => f.Game!.CanSave);
        Equal(original, SinglePlayerSnapshot.Capture(f.Original.Game.Player!));
    }

    private static void HotseatLoadedCancellation()
    {
        foreach (bool reply in new[] { false, true })
        {
            using var f = new HotseatLoadFixture(); int removed = f.Scenario();
            var before = SinglePlayerSnapshot.Capture(f.Original.Game!.Player!);
            _ = f.Load(); var game = f.Game!; var w = f.Runtime.World; int gold = w.Civilizations[2].Gold;
            PumpHotseatOwner(game, () => game.PendingAccess is not null);
            IPlayerClient? player = null;
            if (reply)
            {
                Equal(true, game.AnswerAccess(game.PendingAccess!, true)); player = game.Player!;
                Equal(true, player.Reply(game.Decision!.Interaction!.Id, 0).Accepted);
            }
            game.RequestStop();
            Equal(true, game.Stopped); Equal(false, game.Ready); Equal(null, game.Player); Equal(null, game.PendingAccess);
            Equal(gold + 7, w.Civilizations[2].Gold); Equal(true, w.Entities.Units.Storage[removed].Token.Occupied);
            if (player is not null) { CheckRevoked(player, AccessFailure.SessionEnded); }
            Equal(before, SinglePlayerSnapshot.Capture(f.Original.Game.Player!));
        }
    }

    private static void HotseatLoadedModeAdaptation()
    {
        using var input = new LoadedOwnerFixture();
        HotseatGameEffects effects = new(() => { }, _ => { }, () => { }, () => { }, () => { }, () => { });
        var preferences = PreferenceFiles.Capture(input.Source.Entry.Runtime.Process);
        using var ordinary = HotseatGame.LoadClassic(new(985), new(123, 456), preferences,
            "C:\\saves\\ordinary.SAV", new(input.Services, effects)).Game!;
        Equal(GameMode.Hotseat, input.Candidate!.World.Globals.Multiplayer);
        Equal(CivilizationSet.Only(4), input.Candidate.World.Globals.HumanPlayers);
        PumpHotseatOwner(ordinary, () => ordinary.CanSave);
        Equal(4, ordinary.Player!.Identity.Observer.Value);

        var original = input.Services.Input;
        var changed = input.Services with
        {
            Input = (runtime, files) =>
        {
            var services = original(runtime, files);
            return services with { SynchronizeMusic = () => { services.SynchronizeMusic(); runtime.World.Globals.Multiplayer = GameMode.SinglePlayer; } };
        }
        };
        using var rejected = HotseatGame.LoadClassic(new(986), new(123, 456), preferences,
            "C:\\saves\\changed.SAV", new(changed, effects)).Game!;
        PumpHotseatOwner(rejected, () => rejected.Stopped);
        Equal(false, rejected.Ready); Equal("hotseat_load_mode", rejected.Failure);
        Equal(null, rejected.Player); Equal(0L, rejected.CompletedRounds);
        Equal(true, ordinary.CanSave); // Rejection of a separate candidate does not close the installed owner.
    }
}
