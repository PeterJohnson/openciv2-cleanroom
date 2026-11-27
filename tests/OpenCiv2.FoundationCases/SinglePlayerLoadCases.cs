using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>Authored P06 desktop controls fixture, retaining a generated map and
    /// opponents. Larger owned cities and funds expose specialist, sale and buy actions.</summary>
    public static byte[] DesktopCityManagement(byte[] input)
    {
        var saved = ClassicFiles.DecodeStoredSave(input);
        int human = saved.Globals.SavedCurrentCiv;
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Civilizations = new(saved.Civilizations.Select((civ, index) => index == human ? civ with { Gold = 2000 } : civ)),
            Cities = new(saved.Cities.Select(stored =>
            {
                if (stored.Owner.Value != human) { return stored; }
                var city = StateConversion.ToLive(stored);
                city.Size = 5;
                city.Improvements = city.Improvements.With(4).With(6);
                city.Flags.ImprovementSold = false;
                city.ShieldBox = 1;
                return StateConversion.ToStored(city);
            }))
        });
    }

    /// <summary>Authored ordinary modifier fixture: an enlarged city with a Barracks.</summary>
    public static byte[] DesktopModifierGame(byte[] input)
    {
        var saved = ClassicFiles.DecodeStoredSave(DesktopCityManagement(input));
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Cities = new(saved.Cities.Select(stored =>
            {
                if (stored.Owner.Value != saved.Globals.SavedCurrentCiv) { return stored; }
                var city = StateConversion.ToLive(stored);
                city.Improvements = city.Improvements.With(2);
                return StateConversion.ToStored(city);
            }))
        });
    }

    /// <summary>Authored F06/S02 native-input fixture derived from a real generated
    /// desktop save. The driver supplies EVENTS.TXT and answers its actual decision.</summary>
    public static byte[] LoadDesktopScenario(byte[] input)
    {
        var saved = ClassicFiles.DecodeStoredSave(input);
        var tribe = new byte[24]; ClassicText.EncodeField("Loaded People").CopyTo(tribe, 0);
        var adjective = new byte[24]; ClassicText.EncodeField("Loaded").CopyTo(adjective, 0);
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Globals = saved.Globals with { GameFlags = (ushort)(saved.Globals.GameFlags | 0x40), UnitEnd = (short)(saved.Units.Count + 1) },
            Scenario = new(),
            Events = null,
            Names = new(saved.Names.Select((names, civ) => civ == saved.Globals.SavedCurrentCiv
                ? names with { Tribe = new(tribe), Adjective = new(adjective) } : names)),
            Units = new(saved.Units.Concat([new() { Token = new(999), Owner = new(checked((byte)saved.Globals.SavedCurrentCiv)), Type = new(2), X = -1, Y = 8 }]))
        });
    }

    // F06 §11 -> F04 §3: actual generated owner, core import, scenario dispatcher,
    // retained deletion and turn scheduler. Authored content, no original-game claim.
    private sealed class LoadedOwnerFixture : IDisposable
    {
        public readonly GeneratedOwnerFixture Source = new(4);
        public readonly SinglePlayerGame Active;
        public LoadedSinglePlayerServices Services;
        public SessionRuntime? Candidate;
        public byte[] Bytes;
        public OwnedList<EventInput>? Events;
        public bool FailMusic;
        public int Reads, Parses, Music;
        public LoadedOwnerFixture()
        {
            Active = Source.Start()!;
            Equal(CommandStatus.Completed, OwnedCommand(Active, SinglePlayerSession.Advance).Status);
            Equal(CoreSaveStatus.Success, Active.SaveClassic("original.SAV", Source.Storage));
            Bytes = Source.Files["original.SAV"];
            var storage = new CallbackStorage
            {
                ReadFile = _ =>
            {
                ++Reads; int offset = 0;
                return new CallbackInput(count =>
                {
                    int n = Math.Min(count, Bytes.Length - offset);
                    var bytes = Bytes.AsSpan(offset, n).ToArray(); offset += n;
                    return new(new(bytes), n == count);
                }, () => true, () => offset < Bytes.Length ? Bytes[offset++] : null);
            }
            };
            Services = new("C:\\home", (runtime, _) =>
            {
                Candidate = runtime;
                return new(new(storage, () => { }, _ => { }, (_, name) => name == "EVENTS.TXT" && Events is not null,
                    (a, b) => a == b, Source.Services.Setup.LoadContent), TextCase.Ascii.UppercasePath,
                    _ => { },
                    (_, _) => throw new InvalidOperationException("Final selected save has no variant choice"),
                    () => { ++Parses; return Events; }, null!, () =>
                    { ++Music; if (FailMusic) { throw new IOException("Music unavailable"); } }, null, _ => { }, _ => { }, null!);
            }, Source.Services.Values, (runtime, files) => Source.Services.LoadGameplay(runtime, files.Starts),
                Source.Services.Movement, Source.Services.Ransom, Source.Services.Present,
                Source.Services.Setup.Parameters.Preferences, Source.Services.Hall, Source.Services.Autosave);
        }
        public (CoreLoadStatus Status, SinglePlayerGame? Game) Load(ulong identity = 950)
            => SinglePlayerGame.LoadClassic(new(identity), new(123, 456), PreferenceFiles.Capture(Source.Entry.Runtime.Process),
                "C:\\saves\\resume.SAV", Services, "load-owner");
        public int Scenario()
        {
            Source.Entry.Runtime.Process.OrdinaryPreferences.GameOptions.Music = true;
            var saved = ClassicFiles.DecodeStoredSave(Bytes);
            int slot = saved.Units.Count;
            Bytes = ClassicFiles.EncodeStoredSave(saved with
            {
                Globals = saved.Globals with { GameFlags = (ushort)(saved.Globals.GameFlags | 0x40), UnitEnd = (short)(slot + 1) },
                Scenario = new(),
                Events = null,
                Units = new(saved.Units.Concat([new() { Token = new(999), Owner = new(4), Type = new(2), X = -1, Y = 8 }]))
            });
            Events = new([new(new()
            {
                Trigger = EventTrigger.ScenarioLoaded, MoneyReceiverCiv = 4, MoneyAmount = 7,
                Actions = new() { ChangeMoney = true, Text = true, JustOnce = true }
            }, new(Enumerable.Range(0, Event.StringCount).Select(i => i == 4 ? "Loaded owner scenario" : null)))]);
            return slot;
        }
        public void Dispose() { Active.Dispose(); Source.Dispose(); }
    }

    private static void LoadedOwnerResumesWithoutUpkeep()
    {
        using var f = new LoadedOwnerFixture();
        var previous = SinglePlayerSnapshot.Capture(f.Active.Player);
        var (status, candidate) = f.Load(); using var game = candidate!;
        Equal(CoreLoadStatus.Success, status); Equal(false, game.Ready); Equal(false, game.Busy);
        Equal(4, game.Player.Identity.Observer.Value); Equal(0L, game.CompletedRounds);
        Throws<InvalidOperationException>(() => game.SaveClassic("early.SAV", f.Source.Storage));
        Equal(CommandStatus.Rejected, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
        int turn = f.Candidate!.World.Globals.Turn, gold = f.Candidate.World.Civilizations[4].Gold;
        int views = f.Source.Views.Count;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.Ready); Equal(false, game.NeedsInput); Equal(0L, game.CompletedRounds);
        Equal(views, f.Source.Views.Count); Equal(turn, (int)f.Candidate.World.Globals.Turn);
        Equal(4, f.Candidate.World.Multiplayer.ResumeCiv); Equal(1, f.Reads); Equal(1, f.Music);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.NeedsInput); Equal(turn, (int)f.Candidate.World.Globals.Turn);
        Equal(gold, f.Candidate.World.Civilizations[4].Gold); Equal(views + 1, f.Source.Views.Count);
        Equal(0L, game.CompletedRounds); Equal(previous, SinglePlayerSnapshot.Capture(f.Active.Player));
        Equal(CoreSaveStatus.Success, game.SaveClassic("loaded.SAV", f.Source.Storage));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
        Equal(1L, game.CompletedRounds); Equal(0, f.Candidate.World.Multiplayer.ResumeCiv);
    }

    private static void LoadedOwnerRetainsPrivateEventsAndCleanup()
    {
        using var f = new LoadedOwnerFixture(); int removed = f.Scenario();
        var before = SinglePlayerSnapshot.Capture(f.Active.Player);
        using var game = f.Load().Game!; int gold = f.Candidate!.World.Civilizations[4].Gold;
        var pending = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Advance, new([])), stopAtInteraction: true);
        Equal(CommandStatus.AwaitingInteraction, pending.Status); Equal(false, game.Ready);
        Equal(gold + 7, f.Candidate.World.Civilizations[4].Gold); Equal(1, f.Parses); Equal(0, f.Music);
        Equal(true, f.Candidate.World.Entities.Units.Storage[removed].Token.Occupied);
        Equal(false, f.Candidate.World.Events.Collection.At(0).Values.Actions.Consumed);
        Equal(CommandStatus.Rejected, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.Player.Reply(pending.Interaction!.Id, 0).Accepted);
        for (int i = 0; i < 100 && game.Busy; ++i) { Equal(true, game.AdvanceOne()); }
        Equal(CommandStatus.Completed, RequiredResult(game.Player, pending.Correlation.Command).Status);
        Equal(true, game.Ready); Equal(1, f.Music); Equal(1, f.Reads);
        Equal(false, f.Candidate.World.Entities.Units.Storage[removed].Token.Occupied);
        Equal(true, f.Candidate.World.Events.Collection.At(0).Values.Actions.Consumed);
        Equal(0L, game.CompletedRounds); Equal(before, SinglePlayerSnapshot.Capture(f.Active.Player));
    }

    private static void LoadedOwnerFailureAndCancellation()
    {
        foreach (bool cancel in new[] { true, false })
        {
            using var f = new LoadedOwnerFixture(); f.Scenario(); var before = SinglePlayerSnapshot.Capture(f.Active.Player);
            using var game = f.Load().Game!;
            var pending = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Advance, new([])), stopAtInteraction: true);
            if (cancel) { Equal(true, game.Player.Cancel(pending.Correlation.Command).Accepted); }
            else { f.FailMusic = true; Equal(true, game.Player.Reply(pending.Interaction!.Id, 0).Accepted); }
            for (int i = 0; i < 100 && game.Busy; ++i) { Equal(true, game.AdvanceOne()); }
            Equal(cancel ? CommandStatus.Cancelled : CommandStatus.Failed, RequiredResult(game.Player, pending.Correlation.Command).Status);
            Equal(false, game.Ready); Equal(true, game.Stopped); Equal(false, game.Busy);
            Equal(CommandStatus.Rejected, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            game.Dispose(); Equal(before, SinglePlayerSnapshot.Capture(f.Active.Player));
        }
        using var malformed = new LoadedOwnerFixture(); var original = SinglePlayerSnapshot.Capture(malformed.Active.Player);
        var good = malformed.Bytes; malformed.Bytes = [1, 2, 3];
        var result = malformed.Load(); Equal(CoreLoadStatus.Input, result.Status); Equal(null, result.Game);
        Equal(false, malformed.Candidate!.Active); Equal(original, SinglePlayerSnapshot.Capture(malformed.Active.Player));
        malformed.Bytes = good; using var retry = malformed.Load(951).Game!;
        Equal(CommandStatus.Completed, OwnedCommand(retry, SinglePlayerSession.Advance).Status); Equal(true, retry.Ready);
    }
}
