using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class GeneratedOwnerFixture : IDisposable
    {
        public EntryFixture Entry { get; } = new();
        public GeneratedSinglePlayerServices Services;
        public SessionRuntime? Loaded;
        public readonly Dictionary<string, byte[]> Files = [];
        public readonly List<string> Directories = [];
        public readonly List<HumanTurnView> Views = [];
        public readonly CallbackStorage Storage;
        public int TimerStops, ContentLoads;
        public Func<HumanMovementView>? ReadView;
        public Action? PrepareView;
        public bool FailContent, FailPresentation, FailStorage;
        public GeneratedOwnerFixture(int human = 1)
        {
            var names = ConfigureGeneratedPlay(Entry, false);
            Entry.Players.Tribe = (_, _) => new(human - 1);
            Entry.Services = Entry.Services with { Introduce = (_, _) => { } };
            Entry.Runtime.Process.OrdinaryPreferences.GameOptions.Autosave = true;
            Storage = new()
            {
                RemoveFile = path => Files.Remove(path),
                ReplaceFile = path =>
                {
                    if (FailStorage) { throw new IOException("Storage unavailable"); }
                    var bytes = new List<byte>();
                    return new CallbackOutput(data => { bytes.AddRange(data.ToArray()); return true; },
                        () => { Files[path] = bytes.ToArray(); return true; });
                }
            };
            var text = new ClassicTextInput(); text.Files["scenario/CITY.TXT"] = "@BARBARIANS\n1\nPay the ransom\n";
            Services = new(Entry.Services, GameplayContent.Builtin.Values, (runtime, starts) =>
            {
                ++ContentLoads; Loaded = runtime;
                if (FailContent) { throw new IOException("Gameplay content unavailable"); }
                return new(names, new(), starts, GameplayContent.Builtin.Values, new(runtime.World.Map),
                    new ScenarioMedia(), lines => lines, () => null, () => null, "Food");
            }, new(new(false), 0, 0, "", "Diplomat", ""), new ClassicRansomText(text.Reader()),
            (runtime, current, recipient, gameplay) =>
            {
                if (FailPresentation) { throw new IOException("Presentation unavailable"); }
                var world = runtime.World;
                var view = new SinglePlayerGameplayPresentation(current, () => world.Multiplayer.LocalHuman,
                    _ => 197, _ => throw new InvalidOperationException("Unexpected paradrop"), () => { });
                var windows = new SinglePlayerWindows(current, gameplay, recipient);
                return new(view, view.Cities(() => false, (_, _) => { }, _ => { }, _ => { }),
                    new(current, () => world.Multiplayer.LocalHuman, () => null, () => { }, _ => { }),
                    view.Turns.Civilization((_, _) => null, (_, _) => throw new InvalidOperationException("Owner must supply actual autosave")),
                    view.Turns.Rounds(() => { }, human => { Views.Add(human); PrepareView?.Invoke(); }, _ => { }, () => { }, _ => { }, () => ++TimerStops),
                    () => ReadView?.Invoke() ?? new(world.Views[world.Multiplayer.LocalHuman].Center, null),
                    windows.Espionage, windows.Emissary, windows.Capture, windows.Hut);
            }, new(new BufferedHallStorage()), new("saves", new(Storage, (from, to) =>
            {
                if (!Files.Remove(from, out var bytes)) { return false; }
                Files[to] = bytes; return true;
            }, Directories.Add, () => "Auto")));
        }
        public SinglePlayerGame? Start(ulong identity = 911) => SinglePlayerGame.StartGenerated(new(identity), new(99, 100),
            PreferenceFiles.Capture(Entry.Runtime.Process), NewWorldChoice.Random, Services, "generated-owner");
        public void Dispose() => Entry.Dispose();
    }

    private static CommandUpdate DriveOwnedGame(SinglePlayerGame game, IPlayerClient player, CommandRequest request,
        bool stopAtInteraction = false)
    {
        var result = player.Submit(request);
        for (int i = 0; i < 100_000 && !result.Status.Terminal(); ++i)
        {
            result = RequiredResult(player, result.Correlation.Command);
            if (result.Status.Terminal()) { break; }
            if (result.Interaction is { } interaction)
            {
                Equal(player.Identity.Participant, interaction.Recipient);
                if (stopAtInteraction) { return result; }
                var spec = interaction.Spec;
                int choice = spec.TextInput?.SubmitChoice ?? spec.DefaultChoice ?? spec.Choices[0];
                Equal(true, spec.TextInput is { } text ? player.Reply(interaction.Id, choice, text.InitialText).Accepted
                    : player.Reply(interaction.Id, choice).Accepted);
            }
            Equal(true, game.AdvanceOne());
        }
        if (!result.Status.Terminal()) { throw new InvalidOperationException("Owned game exceeded its step budget"); }
        return result;
    }
    private static CommandUpdate OwnedCommand(SinglePlayerGame game, string name) => DriveOwnedGame(game, game.Player, new(name, new([])));

    private static void GeneratedOwnerPlayAndFiles()
    {
        using var f = new GeneratedOwnerFixture(4); using var game = f.Start()!;
        Equal(4, game.Player.Identity.Observer.Value); Equal(ControllerKind.Frontend, game.Player.Identity.Kind);
        var play = game.Player.ObserveSinglePlayer()!;
        var leader = f.Loaded!.Process.Rules.Leaders[f.Loaded.World.Civilizations[4].Tribe];
        Equal(leader.Plural.Text, play.Civilization);
        Equal(leader.Titles[(int)f.Loaded.World.Civilizations[4].Government][0].Text, play.RulerTitle);
        Equal(f.Loaded.World.Names[4].Leader, play.Ruler);
        Equal(false, game.Busy); Equal(false, game.NeedsInput);
        var automation = game.Bind(ControllerKind.Automation);
        Equal(game.Player.Identity.Participant, automation.Identity.Participant);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.NeedsInput); Equal(true, f.Views.Any(v => v.Civilization == 4));
        Equal(true, f.Files.ContainsKey("Le_Auto.SAV"));
        var saved = ClassicFiles.DecodeStoredSave(f.Files["Le_Auto.SAV"]);
        Equal((sbyte)4, saved.Globals.SavedCurrentCiv); Equal("saves", f.Directories[^1]);
        var unit = automation.OwnUnits().Records.First(u => u.Type.Value == 0);
        var request = new CommandRequest(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))]));
        var founded = DriveOwnedGame(game, automation, request);
        if (founded.Status != CommandStatus.Completed) { throw new InvalidOperationException("Founding failed: " + founded.Code); }
        Equal(false, game.RetireCommand(founded.Correlation.Command));
        _ = automation.Updates(); _ = game.Player.Updates();
        Equal(true, game.RetireCommand(founded.Correlation.Command));
        Equal(1, game.Player.OwnCities().Records.Count);
        Equal(CivilizationSet.Only(4), f.Loaded!.World.Globals.HumanPlayers);
        Equal(CoreSaveStatus.Success, game.SaveClassic("manual.SAV", f.Storage));
        Equal(1, ClassicFiles.DecodeStoredSave(f.Files["manual.SAV"]).Cities.Count(c => c.Owner.Value == 4));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
        Equal(1L, game.CompletedRounds);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.NeedsInput); Equal(true, game.Preferences.Ordinary.GameOptions.Autosave);
        game.RequestStop(); Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.Stopped); Equal(1, f.TimerStops);
    }

    private static void GeneratedOwnerCandidateIsolation()
    {
        using var first = new GeneratedOwnerFixture(); using var active = first.Start()!;
        var before = SinglePlayerSnapshot.Capture(active.Player);
        using var cancelled = new GeneratedOwnerFixture(); cancelled.Entry.Size.Preset = _ => new WorldSizeChoice.Preset(-1);
        Equal(null, cancelled.Start(912)); Equal(0, cancelled.ContentLoads);
        Equal(before, SinglePlayerSnapshot.Capture(active.Player));
        using (var token = new CancellationTokenSource())
        using (var interrupted = new GeneratedOwnerFixture())
        {
            // A real accepted setup decision precedes host cancellation. The candidate
            // must stop before generation/content admission without touching the active game.
            interrupted.Services = interrupted.Services with
            { Setup = interrupted.Services.Setup with { Cancellation = token.Token, StopMenuSound = token.Cancel } };
            Throws<OperationCanceledException>(() => interrupted.Start(915));
            Equal(0, interrupted.ContentLoads);
            Equal(before, SinglePlayerSnapshot.Capture(active.Player));
            interrupted.Services = interrupted.Services with
            { Setup = interrupted.Services.Setup with { Cancellation = default, StopMenuSound = () => { } } };
            using var retry = interrupted.Start(916)!;
            Equal(true, retry.Player.OwnUnits().Records.Count > 0);
            Equal(before, SinglePlayerSnapshot.Capture(active.Player));
        }
        foreach (bool content in new[] { true, false })
        {
            using var failed = new GeneratedOwnerFixture { FailContent = content, FailPresentation = !content };
            Throws<IOException>(() => failed.Start(913)); Equal(1, failed.ContentLoads);
            Equal(false, failed.Loaded!.Active);
            Throws<ObjectDisposedException>(() => failed.Loaded.BeginClientSession(new Seeds()));
            Equal(before, SinglePlayerSnapshot.Capture(active.Player));
        }
        using var invalid = new GeneratedOwnerFixture();
        invalid.Services = invalid.Services with { Setup = invalid.Services.Setup with { GenerateWorld = _ => { } } };
        Throws<ArgumentException>(() => invalid.Start(914)); Equal(0, invalid.Entry.Trace.Count);
        Equal(0, invalid.ContentLoads); Equal(CommandStatus.Completed, OwnedCommand(active, SinglePlayerSession.Advance).Status);
    }

    private static void GeneratedOwnerBindingsAndPendingDisposal()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        var script = game.Bind(ControllerKind.Scripted); var frontend = game.Bind(ControllerKind.Frontend);
        game.Revoke(game.Player.Identity); Equal(false, game.Player.Identity == script.Identity);
        game.Revoke(frontend.Identity); Throws<AccessException>(() => frontend.OwnUnits());
        using var otherFixture = new GeneratedOwnerFixture(); using var other = otherFixture.Start(912)!;
        game.Revoke(other.Player.Identity); _ = other.Player.OwnUnits(); _ = script.OwnUnits();
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var unit = script.OwnUnits().Records.First(u => u.Type.Value == 0);
        var pending = DriveOwnedGame(game, script, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))])), stopAtInteraction: true);
        Equal(CommandStatus.AwaitingInteraction, pending.Status); Equal(true, game.Busy);
        Throws<InvalidOperationException>(() => game.SaveClassic("pending.SAV", f.Storage));
        Equal(false, f.Files.ContainsKey("pending.SAV"));
        var captured = SinglePlayerSnapshot.Capture(game.Player); int writes = f.Files.Count;
        game.Dispose(); game.Dispose();
        Equal(1, f.TimerStops); Equal(writes, f.Files.Count);
        Throws<AccessException>(() => script.Reply(pending.Interaction!.Id, 0));
        Throws<AccessException>(() => game.Player.OwnCities());
        Throws<ObjectDisposedException>(() => game.AdvanceOne());
        Throws<ObjectDisposedException>(() => game.Bind(ControllerKind.Automation));
        Equal(1, captured.Cities.Records.Count); _ = other.Player.OwnUnits();
    }

    private static void GeneratedOwnerAutosaveFailure()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        f.FailStorage = true;
        var failed = OwnedCommand(game, SinglePlayerSession.Advance);
        Equal(CommandStatus.Failed, failed.Status); Equal("operation_exception", failed.Code);
        Equal(true, game.Stopped); Equal(false, game.Busy); Equal("saves", f.Directories[^1]);
        Equal(false, game.Player.ObserveSinglePlayer()!.CanAdvance);
        f.FailStorage = false;
        Equal(CoreSaveStatus.Success, game.SaveClassic("failed.SAV", f.Storage));
        Equal(0L, game.CompletedRounds);
        Equal(CommandStatus.Rejected, OwnedCommand(game, SinglePlayerSession.Advance).Status);
    }
}
