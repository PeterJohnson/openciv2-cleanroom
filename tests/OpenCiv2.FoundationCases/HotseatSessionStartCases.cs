using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // N01 §13: exploration is fresh-turn-only, but contact applies to resumed and later-turn games.
    private static void HotseatSessionStartSharingPolicy()
    {
        foreach (short show in new short[] { 0, 1, -1, 256 })
            foreach (bool chieftain in new[] { false, true })
                foreach (short turn in new short[] { 0, 10 })
                    foreach (int resume in new[] { 0, 2 })
                    {
                        using var f = new HotseatPlayFixture([], prepare: setup =>
                        {
                            var w = setup.Data.World;
                            w.Globals.Turn = turn; w.Multiplayer.ResumeCiv = resume;
                            w.Multiplayer.Saved.ResumeCiv = 3; // The saved byte is not the live resume gate.
                            w.Globals.Difficulty = chieftain ? Difficulty.Chieftain : Difficulty.Prince;
                            w.Multiplayer.Saved.ShowHumanStarts = show;
                            w.Globals.CivsAlive = CivilizationSet.Only(1);
                            w.Globals.PlayerCiv = 1; w.Globals.TurnCiv = 7; w.Multiplayer.LocalHuman = 2;
                            w.Multiplayer.HotseatParticipants = CivilizationSet.Only(7);
                            w.TurnLoopActive = false;
                            foreach (ref var tile in w.Map.Tiles) { tile.RevealedTo = default; }
                            w.Map.Tiles[0].RevealedTo = CivilizationSet.Only(1);
                            w.Map.Tiles[1].RevealedTo = CivilizationSet.Only(2);
                            w.Map.Tiles[2].RevealedTo = CivilizationSet.Only(3);
                            foreach (ref var civ in w.Civilizations.AsSpan()) { civ.Treaties = default; }
                        });
                        var world = f.Shared.World;
                        bool enabled = show != 0 || chieftain;
                        bool share = enabled && turn == 0 && resume == 0;
                        Equal(true, f.Shared.Runtime.Active); Equal(true, world.TurnLoopActive);
                        Equal(share ? CivilizationSet.Only(1).With(2) : CivilizationSet.Only(1), world.Map.Tiles[0].RevealedTo);
                        Equal(share ? CivilizationSet.Only(1).With(2) : CivilizationSet.Only(2), world.Map.Tiles[1].RevealedTo);
                        Equal(CivilizationSet.Only(3), world.Map.Tiles[2].RevealedTo);
                        Equal(default(CivilizationSet), world.Map.Tiles[3].RevealedTo);
                        for (int source = 0; source < 8; ++source)
                            for (int target = 0; target < 8; ++target)
                            { Equal(enabled && source is 1 or 2 && target is 1 or 2, world.Civilizations[source].Treaties[target].Contact); }
                        Equal(1, world.Globals.PlayerCiv); Equal(7, world.Globals.TurnCiv); Equal(2, world.Multiplayer.LocalHuman);
                        Equal(resume, world.Multiplayer.ResumeCiv); Equal((byte)3, world.Multiplayer.Saved.ResumeCiv);
                        Equal(CivilizationSet.Only(7), world.Multiplayer.HotseatParticipants);
                        Equal(null, f.Shared.Player); Equal(null, f.Session.PendingHandoff); f.Shared.Done();
                    }
    }

    private static void HotseatSessionStartKnowledgeChannels()
    {
        var point = new MapPoint(8, 8);
        Relationship unrelated = new() { War = true, SneakAttack = true, Tribute = true };
        using var f = new HotseatPlayFixture([], prepare: setup =>
        {
            var w = setup.Data.World;
            w.Globals.Turn = 0; w.Multiplayer.ResumeCiv = 0;
            w.Multiplayer.Saved.ShowHumanStarts = 1;
            w.Globals.HumanPlayers = CivilizationSet.Only(0).With(1).With(2).With(7);
            w.Globals.CivsAlive = CivilizationSet.Only(1).With(2); // Membership, not alive status, controls sharing.
            w.Map.TileAt(point).RevealedTo = CivilizationSet.Only(1).With(4);
            w.Map.Remembered(2, point) = MapFeatures.Road;
            w.Entities.Units.Storage[0].Visibility = CivilizationSet.Only(1);
            w.Entities.Cities.Storage[0].KnownTo = CivilizationSet.Only(1);
            w.Entities.Cities.Storage[0].RememberedSize[2] = 3;
            foreach (ref var civ in w.Civilizations.AsSpan()) { civ.Treaties = default; }
            w.Civilizations[1].Treaties[2] = unrelated;
        });
        var world = f.Shared.World;
        Equal(CivilizationSet.Only(0).With(1).With(2).With(4).With(7), world.Map.TileAt(point).RevealedTo);
        Equal(MapFeatures.Road, world.Map.Remembered(2, point));
        Equal(CivilizationSet.Only(1), world.Entities.Units.Storage[0].Visibility);
        Equal(CivilizationSet.Only(1), world.Entities.Cities.Storage[0].KnownTo);
        Equal((byte)3, world.Entities.Cities.Storage[0].RememberedSize[2]);
        Equal(unrelated with { Contact = true }, world.Civilizations[1].Treaties[2]);
        Equal(new Relationship { Contact = true }, world.Civilizations[2].Treaties[1]);
        foreach (int source in new[] { 0, 1, 2, 7 })
            foreach (int target in new[] { 0, 1, 2, 7 })
            { Equal(true, world.Civilizations[source].Treaties[target].Contact); }
        Equal(false, world.Civilizations[1].Treaties[4].Contact);
        f.Shared.Done();
    }

    private static void HotseatSessionStartMovement()
    {
        foreach (bool applied in new[] { false, true })
            foreach (bool enabled in new[] { false, true })
            {
                using var f = new HotseatPlayFixture([], prepare: setup =>
                {
                    var rules = setup.Data.Process.Rules;
                    rules.DoubleMovementApplied = applied;
                    rules.Definitions.Units[4] = rules.Definitions.Units[4] with { Movement = (byte)(applied ? 18 : 9) };
                    rules.Definitions.Units[5] = rules.Definitions.Units[5] with { Domain = RuleDomain.Sea, Movement = 12 };
                    rules.Definitions.Units[6] = rules.Definitions.Units[6] with { Domain = RuleDomain.Air, Movement = 15 };
                    setup.Data.World.Entities.Units.Storage[0].MovesUsed = 5;
                    setup.Data.World.Multiplayer.Saved.DoubleMovement = enabled;
                    setup.Data.Process.MultiplayerPreferences.DoubleMovement = !enabled;
                });
                var rules = f.Shared.Runtime.Process.Rules;
                Equal(enabled, rules.DoubleMovementApplied);
                Equal((byte)(enabled ? 18 : 9), rules.Definitions.Units[4].Movement);
                Equal((byte)12, rules.Definitions.Units[5].Movement); Equal((byte)15, rules.Definitions.Units[6].Movement);
                Equal((byte)5, f.Shared.World.Entities.Units.Storage[0].MovesUsed);
                Equal(!enabled, f.Shared.Runtime.Process.MultiplayerPreferences.DoubleMovement);
                f.Shared.Done();
            }
    }

    private static void HotseatSessionStartOnlyOnce()
    {
        using var f = new HotseatPlayFixture(prepare: setup =>
        {
            setup.Data.World.Multiplayer.Saved.ShowHumanStarts = 1;
            setup.Data.World.Multiplayer.Saved.DoubleMovement = true;
        });
        var s = f.Shared; var world = s.World;
        var point = new MapPoint(0, 0);
        world.Map.TileAt(point).RevealedTo = CivilizationSet.Only(1);
        world.Civilizations[1].Treaties[2].Contact = world.Civilizations[2].Treaties[1].Contact = false;
        f.Begin();
        Equal((byte)18, s.Runtime.Process.Rules.Definitions.Units[4].Movement);
        Equal(CommandStatus.Completed, s.Run(LocalGameplaySession.EndTurn).Status);
        Equal(CommandStatus.Completed, f.Round().Status); f.Handoff();
        Equal(CommandStatus.Completed, f.Round().Status); Equal(true, f.Session.NeedsInput);
        Equal(2, s.Player.Identity.Observer.Value);
        Equal((byte)18, s.Runtime.Process.Rules.Definitions.Units[4].Movement);
        Equal(CivilizationSet.Only(1), world.Map.TileAt(point).RevealedTo);
        Equal(false, world.Civilizations[1].Treaties[2].Contact);
        s.Done();
    }

    // Whole new-world setup through session begin and the first two authenticated human input phases.
    private static void HotseatGeneratedSessionStart()
    {
        using var setup = new HotseatWorldFixture();
        setup.Options.Options = (_, _) => new(0, new(ShowHumanStarts: true, DoubleMovement: true));
        var random = new GameplayRandom(99, "hotseat-start");
        using (var entry = setup.Open(random)) { Equal(true, entry.TryEnter(NewWorldChoice.Random)); }
        var runtime = setup.Runtime; var world = runtime.World;
        Equal(false, runtime.Process.Rules.DoubleMovementApplied);
        var before = world.Map.Tiles.ToArray().Select(t => t.RevealedTo).ToArray();
        var humans = world.Globals.HumanPlayers;
        Equal(true, before.Any(v => v.Intersects(humans) && !v.Contains(1)));
        var text = new ClassicTextInput(); text.Files["scenario/CITY.TXT"] = "@BARBARIANS\n1\nPay the ransom\n";
        var content = new SinglePlayerGameplayContent(setup.Services.Acceleration!.Names, new(), setup.Game.Files.Starts,
            GameplayContent.Builtin.Values, new(world.Map), new ScenarioMedia(), lines => lines, () => null, () => null, "Food");
        var seats = new Dictionary<int, ParticipantId>();
        IPlayerClient? player = null;
        var cursor = new MapPoint(8, 8);
        InteractionSpec Visit(int owner, string prompt) => new(prompt, seats[owner], null, new([0]))
        { Options = new([new(0, "Continue")]) };
        using var session = new HotseatSession(runtime, random, new(100, "hotseat-start"), content,
            new(new(false), 0, 0, "", "Diplomat", ""), new ClassicRansomText(text.Reader()), current =>
            {
                var view = new SinglePlayerGameplayPresentation(current, () => world.Multiplayer.LocalHuman,
                    _ => 197, _ => throw new InvalidOperationException("Unexpected paradrop"), () => { });
                return new(view, view.Cities(() => false, (_, _) => { }, _ => { }, _ => { }),
                    new(current, () => world.Multiplayer.LocalHuman, () => null, () => { }, _ => { }),
                    view.Turns.Civilization((_, _) => null, (_, _) => { }),
                    view.Turns.Rounds(() => { }, _ => { }, _ => { }, () => { }, _ => { }, () => { }),
                    () => new(cursor, null), visit => Visit(visit.Actor, visit.CityName),
                    visit => Visit(visit.Observer, "Intelligence"), visit => Visit(visit.Owner, visit.Name),
                    visit => Visit(visit.Actor, visit.Name));
            }, common => new(common, () =>
            {
                if (player is not null) { runtime.PrepareHotseatHandoff(player.Identity.Participant); player = null; }
            }, result =>
            {
                if (result.CenterAndCursor is { } center) { cursor = center; }
                if (result.PasswordAccepted && world.TurnLoopActive)
                { player = runtime.Bind(seats[result.Civilization], ControllerKind.Frontend); }
            }, () => { }, () => { }, () => { }), civ => seats[civ], new BufferedPreferenceWriter(), new(),
            new(new BufferedHallStorage()), "hotseat-play");
        foreach (int civ in new[] { 1, 2 }) { seats[civ] = runtime.AddParticipant(new((byte)civ)); }
        Equal(null, player); Equal(true, runtime.Process.Rules.DoubleMovementApplied);
        Equal((byte)6, runtime.Process.Rules.Definitions.Units[0].Movement);
        for (int index = 0; index < before.Length; ++index)
        { Equal(before[index].Intersects(humans) ? before[index].Union(humans) : before[index], world.Map.Tiles[index].RevealedTo); }
        Equal(true, world.Civilizations[1].Treaties[2].Contact);

        void ReachInput(int civilization)
        {
            for (int segment = 0; segment < 100; ++segment)
            {
                if (session.NeedsInput && player?.Identity.Observer.Value == civilization) { return; }
                if (session.PendingHandoff is { } handoff)
                {
                    var pending = session.ResumeHandoff(handoff);
                    for (int replies = 0; replies < 8 && pending is not null; ++replies)
                    { pending = session.ResumeHandoff(pending, new(true)); }
                    Equal(null, session.PendingHandoff);
                }
                var id = session.SubmitRound(player?.Identity.Participant ?? seats[1]).Correlation.Command;
                for (int steps = 0; steps < 10000; ++steps)
                {
                    var result = session.RoundResult(id)!;
                    if (result.Status.Terminal()) { Equal(CommandStatus.Completed, result.Status); break; }
                    if (result.Interaction is { } interaction)
                    {
                        Equal(true, player is not null); Equal(player!.Identity.Participant, interaction.Recipient);
                        Equal(true, player.Reply(interaction.Id, interaction.Spec.DefaultChoice ?? interaction.Spec.Choices[0]).Accepted);
                    }
                    Equal(true, runtime.AdvanceOne());
                    if (steps == 9999) { throw new Exception("Generated hotseat segment did not yield"); }
                }
            }
            throw new Exception("Generated hotseat did not reach the requested input phase");
        }
        ReachInput(1);
        var outgoing = player!;
        var end = outgoing.Submit(new(LocalGameplaySession.EndTurn, new([])));
        Equal(CommandStatus.Pending, end.Status);
        Equal(true, runtime.AdvanceOne());
        Equal(CommandStatus.Completed, outgoing.Result(end.Correlation.Command)!.Status);
        ReachInput(2);
        CheckRevoked(outgoing, AccessFailure.Revoked);
        Equal((byte)6, runtime.Process.Rules.Definitions.Units[0].Movement);
        Equal(true, session.NeedsInput); Equal(2, world.Multiplayer.LocalHuman);
    }
}
