using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Network;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class DesktopNetworkTests
{
    public enum DiplomacyCase
    {
        MilitaryGift, Withdrawal, CancelAlliance, OceanExpulsion, MercenaryBetrayal, AidRefused, EmissaryDismissed,
        CallDeclined, LateAlliance, EspionageIncident, ProposalSolidarity, OpeningSolidarity, JoinWar,
        PaidWarAlliance, UnpaidWarAlliance, BorderWithdrawal, BorderFight, PillageAlliance, ParadropAlliance, ParadropLastCity
    }

    private static bool PoliticalRequest(DiplomacyCase action) =>
        action is DiplomacyCase.PaidWarAlliance or DiplomacyCase.UnpaidWarAlliance
            or DiplomacyCase.BorderWithdrawal or DiplomacyCase.BorderFight;

    public static TheoryData<DiplomacyCase, bool, bool> DiplomacyCases
    {
        get
        {
            var cases = new TheoryData<DiplomacyCase, bool, bool>();
            foreach (var action in Enum.GetValues<DiplomacyCase>())
            {
                foreach (bool simultaneous in new[] { false, true })
                {
                    cases.Add(action, simultaneous, false);
                    // Kinds 160 and 161 carry AI requests from the host to a remote human.
                    if (!PoliticalRequest(action))
                    { cases.Add(action, simultaneous, true); }
                }
            }
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(DiplomacyCases))]
    public void DiplomaticPlacement(DiplomacyCase action, bool simultaneous, bool byHost) =>
        RunGeneratedWorld(simultaneous, 2, placement: action, hostResponds: byHost);

    private sealed record DiplomacyPeer(SessionRuntime Runtime, DesktopLobby Lobby, NetworkTurns Turns, GameplayRandom Random, int Civilization);

    private static void PlaceDiplomaticCities(GameState state, int actor, int ai, MapPoint origin, MapPoint destination)
    {
        state.Entities.Cities.SetEnd(2);
        state.Globals.CityEnd = 2;
        for (int i = 0; i < 2; ++i)
        {
            ref var city = ref state.Entities.Cities.Storage[i];
            city.Token = new((ushort)(100 + i));
            city.Position = i == 0 ? origin : destination;
            city.Owner = city.Founder = new((byte)(i == 0 ? actor : ai));
            state.Map.TileAt(city.Position).Features |= MapFeatures.CitySite;
            state.Map.TileAt(city.Position).Owner = city.Owner.Value;
            city.Size = 3;
            city.Name = i == 0 ? "Source" : "Recipient";
            state.Civilizations[city.Owner.Value].CityCount = 1;
        }
    }

    private static void ExercisePlacement(DiplomacyCase action, bool simultaneous, bool byHost,
        DiplomacyPeer server, DiplomacyPeer client, Action<Func<bool>> until, Func<int, MapPoint, UnitSlot> addUnit)
    {
        var (first, host, local, hostRandom, _) = server;
        var (second, guest, remote, guestRandom, _) = client;
        var actor = (byHost ? server : client).Civilization;
        var machine = byHost ? first : second;
        var world = machine.World;
        var observer = byHost ? guestRandom : hostRandom;
        ulong before = observer.Draws;
        var gameplay = (byHost ? local : remote).Gameplay;
        var war = gameplay.Diplomacy.War;
        var rivals = Enumerable.Range(1, 7).Where(c => world.Globals.CivsAlive.Contains(c) && !world.Globals.HumanPlayers.Contains(c)).ToArray();
        int ai = rivals[0], other = rivals[1];
        var acting = byHost ? local : remote;
        var origin = new MapPoint(10, 10);
        var destination = new MapPoint(20, 20);
        bool fight = action == DiplomacyCase.BorderFight;
        bool review = fight || action == DiplomacyCase.BorderWithdrawal;
        int landowner = review ? ai : actor, intruder = review ? actor : ai;
        foreach (var state in new[] { first.World, second.World })
        {
            PlaceDiplomaticCities(state, landowner, intruder, origin, destination);
            state.Civilizations[ai].Advances = default;
            state.Civilizations[ai].NumAdvances = 0;
            state.Civilizations[ai].MilitaryStrength = 0;
            state.Globals.PowerRank[actor] = 7;
            state.Diplomacy.Attitude = 0;
        }

        if (action is DiplomacyCase.PillageAlliance or DiplomacyCase.ParadropAlliance or DiplomacyCase.ParadropLastCity)
        {
            bool lastCity = action == DiplomacyCase.ParadropLastCity;
            bool drop = lastCity || action == DiplomacyCase.ParadropAlliance;
            var target = new MapPoint(18, 20);
            foreach (var state in new[] { first.World, second.World })
            {
                foreach (var tile in new[] { origin, target, destination })
                {
                    state.Map.TileAt(tile).Terrain = Terrain.Grassland;
                    state.Map.TileAt(tile).Region = 61;
                }
                state.Map.TileAt(target).Features = MapFeatures.Road;
                state.Map.TileAt(origin).Features = MapFeatures.CitySite | MapFeatures.Road;
                state.Civilizations[ai].ContinentCities[61] = 1;
                state.Civilizations[actor].Treaties[ai] = new() { Peace = true };
                state.Civilizations[ai].Treaties[actor] = new() { Peace = true };
            }
            var raider = addUnit(actor, drop ? origin : target);
            if (drop)
            {
                foreach (var side in new[] { first, second })
                {
                    var definitions = side.Process.Rules.Definitions;
                    definitions.Cosmic = definitions.Cosmic with { ParadropRange = 20 };
                    side.World.Civilizations[ai].Treaties[actor].Contact = true;
                    side.World.Civilizations[actor].Treaties[ai].Contact = true;
                    side.World.Map.TileAt(destination).Features = MapFeatures.CitySite;
                    if (lastCity)
                    {
                        side.World.Civilizations[ai].TotalCitySize = 3;
                        continue;
                    }
                    // Keep the defender alive so a replacement civilization cannot reset the treaties.
                    side.World.Globals.CityEnd = 3;
                    side.World.Entities.Cities.SetEnd(3);
                    ref var refuge = ref side.World.Entities.Cities.Storage[2];
                    refuge.Token = new(102);
                    refuge.Position = new(24, 20);
                    refuge.Owner = refuge.Founder = new((byte)ai);
                    refuge.Size = 3;
                    refuge.Name = "Refuge";
                    side.World.Map.TileAt(refuge.Position).Features = MapFeatures.CitySite;
                    side.World.Map.TileAt(refuge.Position).Owner = (byte)ai;
                    side.World.Civilizations[ai].CityCount = 2;
                    side.World.Civilizations[ai].TotalCitySize = 6;
                }
                first.World.Entities.Units.At(raider).Type = new(UnitTypeIds.Paratroopers);
            }
            var token = first.World.Entities.Units.At(raider).Token;
            local.Synchronize();
            until(() => second.World.Entities.Units.Live(raider) && second.World.Entities.Units.At(raider).Token == token);
            var player = acting.Player!;
            var command = drop ? player.Submit(new(LocalGameplaySession.Paradrop,
                new([new("unit", new CommandValue.Unit(new(raider, token))), new("x", new CommandValue.Integer(destination.X)),
                    new("y", new CommandValue.Integer(destination.Y))]))) : player.Submit(new(LocalGameplaySession.Pillage,
                new([new("unit", new CommandValue.Unit(new(raider, token)))])));
            until(() =>
            {
                machine.AdvanceOne();
                command = player.Result(command.Correlation.Command)!;
                Assert.False(command.Status.Terminal(), command.Code);
                return command.Interaction != null;
            });
            var warning = command.Interaction!;
            var peer = byHost ? second : first;
            peer.World.Civilizations[actor].Treaties[ai].Alliance = true;
            peer.World.Civilizations[ai].Treaties[actor].Alliance = true;
            (byHost ? remote : local).Synchronize();
            until(() => world.Civilizations[actor].Treaties[ai].Alliance && world.Civilizations[ai].Treaties[actor].Alliance);
            foreach (var state in new[] { first.World, second.World })
            { state.Map.Remembered(actor, origin) = MapFeatures.Road; }
            var writes = new List<ArgumentMessage>();
            (byHost ? guest : host).Inbox.Dispatch += (_, packet) =>
            {
                if (packet.Header.Kind is 144 or 151)
                { writes.Add(Messages.DecodeArguments(Messages.Encode(packet))); }
            };
            var checks = new List<int>();
            var results = new List<int>();
            int destroyed = 0;
            int history = first.World.Eliminations.Count;
            host.Inbox.Dispatch += (_, packet) =>
            {
                if (packet.Header.Kind == 96)
                { checks.Add(first.World.Entities.Cities.Storage[1].Owner.Value); }
            };
            guest.Inbox.Dispatch += (_, packet) =>
            {
                if (packet.Header.Kind == 98)
                { results.Add(Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]); }
                if (packet.Header.Kind == 106 && Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0] == 14)
                { ++destroyed; }
            };
            int pickups = host.Inbox.Received(75), moves = host.Inbox.Received(69);
            Assert.True(player.Reply(warning.Id, 1).Accepted);
            Assert.False(player.Reply(warning.Id, 1).Accepted);
            until(() =>
            {
                machine.AdvanceOne();
                command = player.Result(command.Correlation.Command)!;
                if (drop && command.Interaction is { } window)
                {
                    Assert.Equal("City Recipient", window.Spec.Prompt);
                    Assert.True(player.Reply(window.Id, 0).Accepted);
                }
                else
                { Assert.Null(command.Interaction); }
                return command.Status.Terminal();
            });
            Assert.True(command.Status == CommandStatus.Completed, command.Code);
            acting.Synchronize();
            if (drop)
            {
                int marker = guest.Inbox.Received(121);
                Assert.True(host.Inbox.Header(1, 121));
                until(() => guest.Inbox.Received(121) > marker &&
                    peer.World.Entities.Cities.Storage[1].Owner.Value == actor && peer.World.Entities.Units.At(raider).Flags.Paradropped);
                if (!byHost)
                {
                    Assert.Equal(actor, Assert.Single(checks));
                    Assert.Equal(lastCity ? 1 : 0, Assert.Single(results));
                }
                Assert.Equal(lastCity ? 1 : 0, destroyed);
                foreach (var state in new[] { first.World, second.World })
                {
                    Assert.Equal(history + (lastCity ? 1 : 0), state.Eliminations.Count);
                    if (lastCity)
                    { Assert.Equal(actor, state.Eliminations.Killers[history]); }
                    var relation = state.Civilizations[actor].Treaties[ai];
                    Assert.False(relation.Alliance);
                    if (!lastCity)
                    { Assert.True(relation.War); }
                    Assert.Equal(origin, state.Entities.Units.At(raider).Position);
                }
                Assert.Equal(pickups + (byHost ? 0 : 2), host.Inbox.Received(75));
                Assert.Equal(moves + (byHost ? 0 : 2), host.Inbox.Received(69));
                return;
            }
            until(() => writes.Count >= 2 && !peer.World.Map.TileAt(origin).Features.HasFlag(MapFeatures.Road)
                && peer.World.Civilizations[ai].Treaties[actor].Vendetta);
            Assert.Equal(2, writes.Count);
            Assert.Equal(144u, writes[0].Header.Kind);
            Assert.Equal([origin.X, origin.Y, StateConversion.EncodeMapFeatures(MapFeatures.Road), 0, byHost ? 0 : 1, 0],
                writes[0].Arguments);
            Assert.Equal(151u, writes[1].Header.Kind);
            Assert.Equal([origin.X, origin.Y, StateConversion.EncodeMapFeatures(world.Map.TileAt(origin).Features),
                actor, 0, byHost ? 0 : 1], writes[1].Arguments);
            Assert.Equal(pickups + (byHost ? 0 : 1), host.Inbox.Received(75));
            Assert.Equal(moves + (byHost ? 0 : 1), host.Inbox.Received(69));
            foreach (var state in new[] { first.World, second.World })
            {
                Assert.Equal(origin, state.Entities.Units.At(raider).Position);
                Assert.Equal(state.Map.TileAt(origin).Features, state.Map.Remembered(actor, origin));
                Assert.False(state.Map.TileAt(origin).Features.HasFlag(MapFeatures.Road));
                Assert.True(state.Map.TileAt(target).Features.HasFlag(MapFeatures.Road));
                Assert.False(state.Civilizations[actor].Treaties[ai].Alliance);
                Assert.True(state.Civilizations[ai].Treaties[actor].Vendetta);
            }
            return;
        }

        if (action == DiplomacyCase.MilitaryGift)
        { GiveUnit(); return; }

        bool ocean = action == DiplomacyCase.OceanExpulsion;
        MapPoint border = new(12, 10);
        foreach (var state in new[] { first.World, second.World })
        {
            state.Map.TileAt(border).Terrain = Terrain.Grassland;
            state.Map.TileAt(border).Region = state.Map.TileAt(origin).Region;
            if (ocean)
            {
                foreach (var water in new[] { border, new MapPoint(19, 19) })
                {
                    state.Map.TileAt(water).Terrain = Terrain.Ocean;
                    state.Map.TileAt(water).Region = 7;
                }
            }
            state.Civilizations[ai].Treaties[actor] = new() { Peace = true };
            state.Civilizations[ai].DiploRequestCount = 0;
            state.Diplomacy.InitiallyAggressive = false;
            state.Diplomacy.DeclareWar = false;
        }
        var front = addUnit(intruder, border);
        var back = addUnit(intruder, border);
        foreach (var piece in new[] { front, back })
        { first.World.Entities.Units.At(piece).Orders = UnitOrder.Fortified; }
        if (review)
        {
            first.World.Globals.Turn = 20;
            foreach (var side in new[] { first.World, second.World })
            {
                // Only the two marked intruders should qualify for V04 expulsion.
                side.Map.TileAt(border).Region = 61;
                side.Civilizations[ai].ContinentCities[61] = 1;
            }
            first.World.Entities.Units.At(front).Flags.BorderWarned = true;
            first.World.Civilizations[actor].Treaties[ai] = new() { Peace = true, Contact = true };
            first.World.Civilizations[ai].Treaties[actor].Contact = true;
        }
        if (ocean)
        {
            var units = first.World.Entities.Units;
            units.At(front).Type = new(UnitTypeIds.Trireme);
            first.World.Civilizations[ai].UnitsActive[2]--;
            first.World.Civilizations[ai].UnitsActive[UnitTypeIds.Trireme]++;
            units.At(back).Orders = UnitOrder.Sleeping;
            units.At(back).Carrier = front;
            units.At(back).Destination = new((short)front.Value, -1);
        }
        local.Synchronize();
        until(() => second.World.Entities.Units.Live(back));
        if (review)
        {
            int requests = guest.Inbox.Received(160), moves = host.Inbox.Received(69), pickups = host.Inbox.Received(75);
            ulong answerDraws = 0;
            if (!simultaneous && !fight)
            {
                // A friendly destination alone cannot authorize an off-turn move.
                guest.Inbox.Send(0, Messages.EncodeArguments(69, [front.Value, destination.X, destination.Y, 0, 0, 0], [], 0));
                until(() => host.Inbox.Received(69) > moves && host.Inbox.Priority == 0);
                Assert.Equal(border, first.World.Entities.Units.At(front).Position);
                moves++;
            }
            first.World.NetworkDecisions!.Politics(ai, actor, false);
            var player = remote.Player!;
            until(() => guest.Inbox.Received(160) > requests && player.ObserveSinglePlayer()!.CanAdvance);
            var reply = player.Submit(new(NetworkTurns.Advance, new([])));
            int prompts = 0;
            until(() =>
            {
                remote.PumpClock();
                second.AdvanceOne();
                reply = player.Result(reply.Correlation.Command)!;
                Assert.False(reply.Status is CommandStatus.Failed or CommandStatus.Rejected, reply.Code);
                if (reply.Interaction is { } question)
                {
                    Assert.Contains("withdraw", question.Spec.Prompt);
                    if (fight)
                    {
                        first.World.Civilizations[actor].Treaties[ai].Alliance = true;
                        first.World.Civilizations[ai].Treaties[actor].Alliance = true;
                        local.Synchronize();
                        until(() => world.Civilizations[actor].Treaties[ai].Alliance && world.Civilizations[ai].Treaties[actor].Alliance);
                    }
                    answerDraws = guestRandom.Draws;
                    Assert.True(player.Reply(question.Id, fight ? 1 : 0).Accepted);
                    prompts++;
                }
                return reply.Status.Terminal() && first.World.Entities.Units.At(back).Orders == UnitOrder.None;
            });
            Assert.Equal(1, prompts);
            Assert.Equal(moves + 2, host.Inbox.Received(69));
            Assert.Equal(pickups + (fight ? 2 : 0), host.Inbox.Received(75));
            Assert.Equal(answerDraws + (fight ? 1UL : 0UL), guestRandom.Draws);
            Assert.Equal(before, observer.Draws);
            foreach (var state in new[] { first.World, second.World })
            {
                foreach (var slot in new[] { front, back })
                {
                    var unit = state.Entities.Units.At(slot);
                    Assert.Equal(destination, unit.Position);
                    Assert.Equal(UnitOrder.None, unit.Orders);
                    Assert.False(unit.Flags.BorderIntruder);
                    Assert.True(unit.Flags.BorderWarned);
                    if (!fight)
                    { Assert.Equal(default(CivilizationSet), unit.Visibility); }
                }
                Assert.Equal(fight, state.Civilizations[ai].Treaties[actor].Vendetta);
                Assert.False(state.Civilizations[actor].Treaties[ai].Alliance);
                Assert.True(state.Civilizations[actor].Treaties[ai].Peace);
                Assert.Equal(front, state.Entities.Units.At(back).Next);
                Assert.Equal(back, state.Entities.Units.At(front).Previous);
            }
            return;
        }
        var display = new WithdrawalEffects();
        var demands = new DiplomaticDemands(world, machine.Process.Rules, byHost ? hostRandom : guestRandom,
            gameplay.Research.Stance, gameplay.Diplomacy.Technology, gameplay.Research.Grants,
            gameplay.Stacks, war, display);

        if (action == DiplomacyCase.Withdrawal)
        { DemandWithdrawal(); return; }

        var allianceEffects = new AllianceEffects();
        var relations = new DiplomaticWar(world, machine.Process.Rules, gameplay.Stacks, gameplay.Cargo,
            byHost ? hostRandom : guestRandom, allianceEffects);
        var treaties = new TreatyNegotiation(world, machine.Process.Rules, byHost ? hostRandom : guestRandom,
            gameplay.Research.Stance, gameplay.Research.Grants, gameplay.Diplomacy.Treaties, relations, allianceEffects);
        var proposals = new DiplomaticProposals(world, machine.Process.Rules, gameplay.Research.Stance,
            treaties, demands, relations, allianceEffects);
        DiplomaticConversation Conversation(EmissaryReception emissaries, DiplomaticTechnology technology)
        {
            var random = byHost ? hostRandom : guestRandom;
            var research = gameplay.Research;
            var tables = machine.Process.Rules;
            var reports = new WarOfferEffects();
            return new(world, tables, research.Stance, emissaries, gameplay.Diplomacy.Attacks,
                new(world, tables.Definitions, gameplay.Stacks), proposals,
                new(world, tables, random, research.Stance, technology, research.Grants,
                    new(world, tables, reports), relations, reports),
                new(world, tables, random, technology, research.Grants, gameplay.Stacks, new GiftEffects()), _ => { });
        }
        world.Civilizations[actor].ContinentCities[world.Map.TileAt(border).Region] = 1;
        world.Civilizations[actor].Treaties[ai] = new() { Peace = true, Alliance = true };
        world.Civilizations[ai].Treaties[actor] = new() { Peace = true, Alliance = true };
        acting.Synchronize();
        until(() => (byHost ? second : first).World.Civilizations[ai].Treaties[actor].Alliance);
        int reputation = world.Civilizations[actor].Reputation;
        int lifts = host.Inbox.Received(75), relocations = host.Inbox.Received(69);
        int reputationCost = 0;
        int initialGold = world.Civilizations[actor].Gold;
        int initialCredit = world.Civilizations[other].ReputationCredit[actor];
        switch (action)
        {
            case DiplomacyCase.OceanExpulsion:
            case DiplomacyCase.CancelAlliance:
                CancelAlliance();
                reputationCost = 1;
                break;
            case DiplomacyCase.MercenaryBetrayal:
                BetrayAlly();
                break;
            case DiplomacyCase.AidRefused:
            case DiplomacyCase.EmissaryDismissed:
                EndAudience();
                break;
            case DiplomacyCase.CallDeclined:
            case DiplomacyCase.LateAlliance:
                AnswerCall();
                break;
            case DiplomacyCase.PaidWarAlliance:
            case DiplomacyCase.UnpaidWarAlliance:
                AcceptPoliticalAlliance();
                break;
            case DiplomacyCase.EspionageIncident:
                ResolveIncident();
                break;
            case DiplomacyCase.ProposalSolidarity:
            case DiplomacyCase.OpeningSolidarity:
            case DiplomacyCase.JoinWar:
                AcceptWarRequest();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }
        Assert.Equal(lifts + (byHost ? 0 : ocean ? 1 : 2), host.Inbox.Received(75));
        Assert.Equal(relocations + (byHost ? 0 : 2), host.Inbox.Received(69));
        acting.Synchronize();
        until(() => new[] { first.World, second.World }.All(state =>
            state.Entities.Units.At(front).Orders == UnitOrder.None && state.Entities.Units.At(back).Position == destination &&
            state.Entities.Units.At(back).Orders == (ocean ? UnitOrder.Sleeping : UnitOrder.None)));
        foreach (var state in new[] { first.World, second.World })
        {
            Assert.Equal(reputation + reputationCost, state.Civilizations[actor].Reputation);
            if (action == DiplomacyCase.LateAlliance)
            {
                Assert.Equal(initialGold + 100, state.Civilizations[actor].Gold);
                Assert.Equal(0, state.Civilizations[other].Gold);
                Assert.Equal(initialCredit + 1, state.Civilizations[other].ReputationCredit[actor]);
                Assert.True(state.Civilizations[other].Treaties[actor].Alliance);
            }
            if (action is DiplomacyCase.LateAlliance or DiplomacyCase.EspionageIncident or DiplomacyCase.ProposalSolidarity or DiplomacyCase.OpeningSolidarity or DiplomacyCase.JoinWar)
            {
                Assert.True(state.Civilizations[ai].Treaties[actor].Vendetta);
                Assert.False(state.Civilizations[actor].Treaties[ai].War);
            }
            if (action is DiplomacyCase.PaidWarAlliance or DiplomacyCase.UnpaidWarAlliance)
            {
                int payment = action == DiplomacyCase.PaidWarAlliance ? 100 : 0;
                Assert.Equal(initialGold + payment, state.Civilizations[actor].Gold);
                Assert.Equal(200 - payment, state.Civilizations[other].Gold);
                Assert.Equal(initialCredit + 1, state.Civilizations[other].ReputationCredit[actor]);
                Assert.True(state.Civilizations[other].Treaties[actor].Alliance);
                Assert.True(state.Civilizations[ai].Treaties[actor].War);
                Assert.True(state.Civilizations[actor].Treaties[ai].Aggressor);
                Assert.True(state.Civilizations[actor].Treaties[ai].ExtendedAggressor);
                Assert.Equal(state.Globals.Turn + 16, state.Civilizations[actor].LastContactTurn[other]);
            }
            else
            { Assert.True(state.Civilizations[ai].Treaties[actor].Peace); }
            Assert.False(state.Civilizations[ai].Treaties[actor].Alliance);
            Assert.False(state.Civilizations[actor].Treaties[ai].Alliance);
            Assert.Equal(destination, state.Entities.Units.At(front).Position);
            Assert.Equal(UnitOrder.None, state.Entities.Units.At(front).Orders);
            if (ocean)
            {
                Assert.Equal(front, state.Entities.Units.At(back).Carrier);
                Assert.False(state.UnitStacks.LiftActive);
                Assert.False(state.UnitStacks.CargoActive);
            }
            // A single lifted stack is reversed on return. Separate lifts arrive in slot order.
            var (top, bottom) = ocean ? (front, back) : (back, front);
            Assert.Null(state.Entities.Units.At(top).Previous);
            Assert.Equal(bottom, state.Entities.Units.At(top).Next);
            Assert.Equal(top, state.Entities.Units.At(bottom).Previous);
            Assert.Null(state.Entities.Units.At(bottom).Next);
        }
        if (!simultaneous && !byHost && action == DiplomacyCase.CallDeclined)
        {
            // A returned unit is no longer in the lifted group or foreign territory.
            int moves = host.Inbox.Received(69), pickups = host.Inbox.Received(75);
            guest.Inbox.Send(0, Messages.EncodeArguments(69, [front.Value, border.X, border.Y, 0, 0, 0], [], 0));
            guest.Inbox.Send(0, Messages.EncodeArguments(75, [front.Value, 0, 0, 0, 0, 0], [], 0));
            until(() => host.Inbox.Received(69) == moves + 1 && host.Inbox.Received(75) == pickups + 1 &&
                host.Inbox.Priority == 0);
            Assert.Equal(destination, first.World.Entities.Units.At(front).Position);
        }
        Assert.Equal(before, observer.Draws);

        void GiveUnit()
        {
            var guard = addUnit(ai, destination);
            var escort = addUnit(actor, origin);
            var gift = addUnit(actor, origin);
            first.World.Entities.Units.At(gift).Home = new(0);
            local.Synchronize();
            until(() => second.World.Entities.Units.Live(gift));
            int sourceCount = world.Civilizations[actor].UnitsActive[2];
            int targetCount = world.Civilizations[ai].UnitsActive[2];
            var effects = new GiftEffects();
            var gifts = new DiplomaticGifts(world, machine.Process.Rules, byHost ? hostRandom : guestRandom,
                gameplay.Diplomacy.Technology, gameplay.Research.Grants, gameplay.Stacks, effects);
            using var operation = gifts.Begin(actor, ai, "network/unit-gift");
            Assert.IsType<DiplomaticGiftDecision.Menu>(operation.Resume());
            Assert.IsType<DiplomaticGiftDecision.City>(operation.Resume(new(3)));
            Assert.IsType<DiplomaticGiftDecision.Unit>(operation.Resume(new(0)));
            int detach = host.Inbox.Received(63), attach = host.Inbox.Received(65);
            Assert.Null(operation.Resume(new(gift.Value)));
            Assert.Equal(byHost, operation.Completed);
            if (!byHost)
            {
                Assert.False(operation.CanCapture);
                Assert.Null(operation.Resume());
                until(() => { Assert.Null(operation.Resume()); return world.Entities.Units.At(gift).Owner.Value == ai; });
                Assert.False(operation.CanCapture);
                Assert.False(operation.Completed);
                Assert.Empty(effects.Notices);
                Assert.Null(operation.Resume());
                Assert.Equal(targetCount + 1, world.Civilizations[ai].UnitsActive[2]);
                until(() => { Assert.Null(operation.Resume()); return operation.Completed; });
            }
            Assert.Null(operation.Resume());
            Assert.True(operation.CanCapture);
            Assert.Equal(new CitySlot[] { new(1), new(0) }, effects.Refreshed);
            Assert.Equal([DiplomaticGiftNoticeKind.Accept], effects.Notices);
            Assert.Equal(detach + (byHost ? 0 : 1), host.Inbox.Received(63));
            Assert.Equal(attach + (byHost ? 0 : 1), host.Inbox.Received(65));
            acting.Synchronize();
            until(() => new[] { first.World, second.World }.All(state => state.Entities.Units.At(gift).Home == null &&
                state.Entities.Units.At(gift).Position == destination));
            foreach (var state in new[] { first.World, second.World })
            {
                Assert.Equal(ai, state.Entities.Units.At(gift).Owner.Value);
                Assert.Equal(sourceCount - 1, state.Civilizations[actor].UnitsActive[2]);
                Assert.Equal(targetCount + 1, state.Civilizations[ai].UnitsActive[2]);
                Assert.Null(state.Entities.Units.At(escort).Previous);
                Assert.Null(state.Entities.Units.At(gift).Previous);
                Assert.Equal(guard, state.Entities.Units.At(gift).Next);
                Assert.Equal(gift, state.Entities.Units.At(guard).Previous);
            }
            Assert.Equal(before, observer.Draws);
        }

        void DemandWithdrawal()
        {
            using var demand = demands.Begin(actor, ai, 5, "network/withdraw");
            int requests = host.Inbox.Received(69);
            Assert.Null(demand.Resume());
            Assert.Equal(byHost, demand.Completed);
            if (!byHost)
            {
                Assert.False(demand.CanCapture);
                until(() =>
                {
                    Assert.Null(demand.Resume());
                    Assert.Null(demand.Resume());
                    return demand.Completed;
                });
            }
            Assert.True(demand.CanCapture);
            Assert.Equal(requests + (byHost ? 0 : 2), host.Inbox.Received(69));
            Assert.Equal([DiplomaticDemandNoticeKind.Apologize], display.Notices);
            Assert.Equal(new[] { border, border }, display.Redrawn);
            acting.Synchronize();
            until(() => new[] { first.World, second.World }.All(state =>
                state.Entities.Units.At(back).Orders == UnitOrder.None && state.Entities.Units.At(back).Position == destination));
            foreach (var state in new[] { first.World, second.World })
            {
                Assert.Equal(1, state.Civilizations[ai].DiploRequestCount);
                Assert.Equal(destination, state.Entities.Units.At(front).Position);
                Assert.Equal(UnitOrder.None, state.Entities.Units.At(front).Orders);
                Assert.Equal(front, state.Entities.Units.At(back).Next);
                Assert.Equal(back, state.Entities.Units.At(front).Previous);
                Assert.Equal(0, state.Entities.Units.At(front).Visibility.Count);
                Assert.Equal(0, state.Entities.Units.At(back).Visibility.Count);
            }
            Assert.Equal(before, observer.Draws);
        }

        void CancelAlliance()
        {
            using var response = proposals.BeginResponse(actor, ai, 6, "network/cancel-alliance");
            Assert.Null(response.Resume());
            Assert.Equal(byHost, response.Completed);
            if (!byHost)
            {
                Assert.False(response.CanCapture);
                until(() => { Assert.Null(response.Resume()); return response.Completed; });
            }
            Assert.True(response.CanCapture);
            Assert.Equal(["blink", "cancel", "maps", "AllianceCancelled"], allianceEffects.Events);
        }

        void BetrayAlly()
        {
            var random = byHost ? hostRandom : guestRandom;
            for (int attempt = 0; ; attempt++)
            {
                Assert.True(attempt < 100);
                var checkpoint = random.Capture();
                if (random.PrimaryModulo(new ChoiceKey("test.favor", "betray", attempt), 2) == 0)
                {
                    random.Restore(checkpoint, checkpoint.Position.Draws);
                    break;
                }
            }
            ulong initial = random.Draws;
            world.Civilizations[actor].Gold = 30000;
            world.Civilizations[other].Gold = 0;
            world.Civilizations[other].Treaties[ai] = new() { Contact = true };
            var reports = new WarOfferEffects();
            var service = new DiplomaticFavors(world, machine.Process.Rules, random, gameplay.Research.Stance,
                gameplay.Diplomacy.Technology, gameplay.Research.Grants, new(world, machine.Process.Rules, reports), relations, reports);
            using var favor = service.Begin(actor, other, origin, "network/betray");
            Assert.IsType<DiplomaticFavorDecision.Menu>(favor.Resume());
            Assert.IsType<DiplomaticFavorDecision.Target>(favor.Resume(new(2)));
            var price = Assert.IsType<DiplomaticFavorDecision.War>(favor.Resume(new(ai))).Offer.Gold!.Value;
            Assert.Null(favor.Resume(new(1)));
            Assert.Equal(byHost, favor.Completed);
            if (!byHost)
            {
                Assert.False(favor.CanCapture);
                until(() => { Assert.Null(favor.Resume()); return favor.Completed; });
            }
            Assert.True(favor.CanCapture);
            Assert.Equal(initial + 1, random.Draws);
            Assert.Equal(1, reports.Declarations);
            Assert.Equal(1, reports.Betrayals);
            Assert.Equal(price, world.Civilizations[other].Gold);
            Assert.Equal(30000 - price, world.Civilizations[actor].Gold);
            Assert.Equal(["maps", "AllianceCancelled"], allianceEffects.Events);
        }

        void EndAudience()
        {
            var random = byHost ? hostRandom : guestRandom;
            var research = gameplay.Research;
            var meetingRules = machine.Process.Rules;
            var emissaries = new EmissaryReception(world, meetingRules, random, research.Stance, allianceEffects);
            var technology = new DiplomaticTechnology(world, meetingRules, random, emissaries,
                research.Grants, gameplay.Diplomacy.CapturedTechnology, allianceEffects);
            world.Civilizations[actor].Advances = world.Civilizations[ai].Advances = default;
            world.Civilizations[actor].Government = world.Civilizations[ai].Government = Government.Despotism;
            world.Civilizations[ai].Gold = 0;
            if (action == DiplomacyCase.AidRefused)
            {
                world.Diplomacy.InitiallyAggressive = true;
                world.Diplomacy.Fear = 0;
                var service = new DiplomaticDemands(world, meetingRules, random, research.Stance,
                    technology, research.Grants, gameplay.Stacks, relations, display);
                using var aid = service.Begin(actor, ai, 3, "network/aid");
                Assert.Null(aid.Resume());
                Assert.Equal(byHost, aid.Completed);
                until(() => { Assert.Null(aid.Resume()); return aid.Completed; });
                Assert.True(aid.EndsAudience);
                Assert.True(aid.CanCapture);
                Assert.Equal([DiplomaticDemandNoticeKind.TauntAlly], display.Notices);
                Assert.Equal(["maps", "AllianceCancelled"], allianceEffects.Events);
            }
            else
            {
                var opening = new OpeningTreaties(world, meetingRules, random, emissaries, gameplay.Diplomacy.Attacks,
                    research.Grants, relations, gameplay.Diplomacy.Treaties, allianceEffects);
                var conversation = Conversation(emissaries, technology);
                var service = new DiplomaticAudience(world, meetingRules, random, research.Stance, emissaries, technology,
                    research.Grants, relations, opening, conversation, _ => Assert.Fail(), allianceEffects);
                world.Diplomacy.AskedEmissary = false;
                world.Diplomacy.AiMeetingActive = world.Diplomacy.MeetingActive = false;
                using var audience = service.Begin(actor, ai, false, origin, "network/dismissal");
                Assert.IsType<DiplomaticAudienceDecision.Emissary>(audience.Resume());
                world.Diplomacy.Attitude = 50;
                Assert.Null(audience.Resume(new(0)));
                Assert.Equal(byHost, audience.Completed);
                until(() => { Assert.Null(audience.Resume()); return audience.Completed; });
                Assert.False(world.Diplomacy.AiMeetingActive);
                Assert.Equal(["Begone", "maps", "AllianceCancelled"], allianceEffects.Events);
            }
        }

        void AcceptPoliticalAlliance()
        {
            var source = first.World;
            source.Globals.Turn = (short)(4 * other);
            source.Globals.PowerRank[other] = 4;
            source.Civilizations[other].Advances = default;
            source.Civilizations[other].NumAdvances = 0;
            source.Civilizations[other].Gold = 200;
            source.Civilizations[other].MilitaryStrength = 20;
            source.Civilizations[ai].MilitaryStrength = (ushort)(action == DiplomacyCase.PaidWarAlliance ? 40 : 30);
            source.Civilizations[other].Treaties[actor] = new() { Contact = true };
            source.Civilizations[other].Treaties[ai].Fighting = true;
            source.Civilizations[actor].Treaties[other] = new() { Contact = true };
            source.Civilizations[actor].Treaties[ai].Contact = true;
            local.Synchronize();
            until(() => world.Civilizations[other].Gold == 200 && world.Civilizations[actor].Treaties[ai].Contact);
            int invitations = guest.Inbox.Received(161);
            source.NetworkDecisions!.Politics(other, actor, true);
            var player = remote.Player!;
            until(() =>
            {
                remote.PumpClock();
                return guest.Inbox.Received(161) > invitations && player.ObserveSinglePlayer()!.CanAdvance;
            });
            var reply = player.Submit(new(NetworkTurns.Advance, new([])));
            int prompts = 0;
            until(() =>
            {
                remote.PumpClock();
                second.AdvanceOne();
                reply = player.Result(reply.Correlation.Command)!;
                Assert.False(reply.Status is CommandStatus.Failed or CommandStatus.Rejected, reply.Code);
                if (reply.Interaction is { } question)
                {
                    Assert.Contains(prompts == 0 ? "emissary" : "ends your alliance", question.Spec.Prompt);
                    Assert.True(player.Reply(question.Id, prompts++).Accepted);
                }
                return reply.Status.Terminal() && !world.Diplomacy.MeetingActive;
            });
            Assert.Equal(2, prompts);
            Assert.Equal(invitations + 1, guest.Inbox.Received(161));
            Assert.False(world.Diplomacy.MeetingActive);
            reputationCost = world.Globals.Difficulty == Difficulty.Chieftain ? 0 : 1;
        }

        void AnswerCall()
        {
            bool paid = action == DiplomacyCase.LateAlliance;
            int ally = paid ? other : ai, enemy = paid ? ai : other;
            var receiver = byHost ? host.Inbox : guest.Inbox;
            foreach (var side in new[] { first.World, second.World })
            {
                side.Civilizations[actor].Treaties[enemy] = new() { Contact = true };
                side.Civilizations[enemy].Treaties[actor] = new() { Contact = true };
                if (!paid) { side.Civilizations[ally].Gold = 0; }
                if (paid)
                {
                    side.Civilizations[actor].Treaties[ally].Alliance = true;
                    side.Civilizations[ally].Treaties[actor].Alliance = true;
                    side.Civilizations[ally].ContinentCities[1] = 2;
                    side.Civilizations[ally].ContinentMilitary[1] = 0;
                    side.Civilizations[enemy].ContinentAttack[1] = 10;
                }
                side.Diplomacy.AskedEmissary = false;
            }
            if (paid)
            {
                // Publish the starting balance so both N02 mirrors record the debit.
                first.World.Civilizations[ally].Gold = 100;
                local.Synchronize();
                until(() => second.World.Civilizations[ally].Gold == 100);
            }
            int calls = receiver.Received(126);
            (byHost ? second : first).World.NetworkDecisions!.AskAlly(actor, ally, enemy);
            until(() => receiver.Received(126) > calls);
            var player = acting.Player!;
            var reply = player.Submit(new(NetworkTurns.Advance, new([])));
            void WaitForHelp(bool complete)
            {
                until(() =>
                {
                    machine.AdvanceOne();
                    reply = player.Result(reply.Correlation.Command)!;
                    Assert.False(reply.Status is CommandStatus.Failed or CommandStatus.Rejected, reply.Code);
                    return complete ? reply.Status.Terminal() : reply.Interaction != null;
                });
            }
            WaitForHelp(false);
            Assert.Contains("emissary", reply.Interaction!.Spec.Prompt);
            Assert.True(player.Reply(reply.Interaction.Id, 0).Accepted);
            WaitForHelp(false);
            Assert.Contains("request help", reply.Interaction!.Spec.Prompt);
            world.Diplomacy.Attitude = 51;
            Assert.True(player.Reply(reply.Interaction.Id, 0).Accepted);
            if (paid)
            {
                WaitForHelp(false);
                Assert.Contains("100 gold", reply.Interaction!.Spec.Prompt);
                // Target becomes an ally after V05 admission, before the private answer.
                first.World.Civilizations[actor].Treaties[enemy] = new() { Peace = true, Alliance = true };
                first.World.Civilizations[enemy].Treaties[actor] = new() { Peace = true, Alliance = true };
                local.Synchronize();
                until(() => second.World.Civilizations[actor].Treaties[enemy].Alliance &&
                    second.World.Civilizations[enemy].Treaties[actor].Alliance);
                Assert.True(player.Reply(reply.Interaction.Id, 1).Accepted);
            }
            WaitForHelp(true);
            if (paid)
            {
                reputationCost = world.Globals.Difficulty == Difficulty.Chieftain ? 0 : 1;
            }
            Assert.Equal(CommandStatus.Completed, reply.Status);
            Assert.False(world.Diplomacy.MeetingActive);
            Assert.Equal(calls + 1, receiver.Received(126));
        }

        void ResolveIncident()
        {
            var random = byHost ? hostRandom : guestRandom;
            ulong startDraws = random.Draws;
            var incidentNotices = new List<EspionageIncidentKind>();
            world.Civilizations[actor].Government = Government.Despotism;
            world.Espionage.LastMission = CityMission.Poison;
            var incidents = new EspionageIncidents(world, machine.Process.Rules, random, relations,
                gameplay.Research.Stance, gameplay.Governments, notice => incidentNotices.Add(notice.Kind));
            var incident = incidents.Begin(actor, ai, "network/allied-incident");
            Assert.Null(incident.Resume());
            Assert.Equal(byHost, incident.Completed);
            if (!byHost)
            {
                Assert.False(incident.CanCapture);
                Assert.Equal(startDraws, random.Draws);
                until(() => { Assert.Null(incident.Resume()); return incident.Completed; });
            }
            Assert.True(incident.CanCapture);
            Assert.Equal(startDraws + 1, random.Draws);
            Assert.Equal([EspionageIncidentKind.Allied], incidentNotices);
            Assert.Equal(["maps", "AllianceCancelled"], allianceEffects.Events);
            reputationCost = world.Globals.Difficulty == Difficulty.Chieftain ? 1 : 2;
        }

        void AcceptWarRequest()
        {
            var random = byHost ? hostRandom : guestRandom;
            var research = gameplay.Research;
            var meetingRules = machine.Process.Rules;
            var emissaries = new EmissaryReception(world, meetingRules, random, research.Stance, allianceEffects);
            var signed = new List<NegotiatedTreatyKind>();
            var agreement = new NegotiatedTreaties(world, meetingRules, research.Stance, notice => signed.Add(notice.Kind));
            var opening = new OpeningTreaties(world, meetingRules, random, emissaries, gameplay.Diplomacy.Attacks,
                research.Grants, relations, agreement, allianceEffects);
            var partner = new DiplomaticParty(other, "Partners", "Partner");
            var target = new DiplomaticParty(ai, "Targets", "Target");
            world.Diplomacy.WarTarget = ai;
            world.Civilizations[actor].Treaties[other] = new() { Contact = true, Peace = true };
            world.Civilizations[other].Treaties[actor] = new() { Contact = true, Peace = true };
            int credit = world.Civilizations[other].ReputationCredit[actor];
            if (action == DiplomacyCase.ProposalSolidarity)
            {
                var bargaining = new TreatyNegotiation(world, meetingRules, random, research.Stance, research.Grants,
                    agreement, relations, allianceEffects);
                using var deal = bargaining.Restore(new(actor, other, true, "network/solidarity",
                    TreatyNegotiationPhase.Solidarity, AllianceReasons.ExistingAlliedTarget,
                    PeaceReasons.None, true, false, false, new([]))
                { Offer = new TreatyNegotiationDecision.Solidarity(actor, partner, true, target) });
                Assert.Null(deal.Resume(new(1)));
                Assert.Equal(byHost, deal.Completed);
                until(() => { Assert.Null(deal.Resume()); return deal.Completed; });
                Assert.True(deal.CanCapture);
            }
            else if (action == DiplomacyCase.OpeningSolidarity)
            {
                using var deal = opening.Restore(new(actor, other, origin, new(false, false, false, false),
                    "network/opening", OpeningTreatyPhase.SolidarityReply, new(false, false, false, false), new([]))
                { Offer = new(OpeningTreatyOfferKind.Solidarity, actor, partner, 3, target) });
                Assert.Null(deal.Resume(new(1)));
                Assert.Equal(byHost, deal.Completed);
                until(() => { Assert.Null(deal.Resume()); return deal.Completed; });
                Assert.True(deal.CanCapture);
            }
            else
            {
                world.Diplomacy.AskedEmissary = false;
                world.Diplomacy.AiMeetingActive = world.Diplomacy.MeetingActive = false;
                var service = new DiplomaticAudience(world, meetingRules, random, research.Stance, emissaries,
                    gameplay.Diplomacy.Technology, research.Grants, relations, opening, Conversation(emissaries, gameplay.Diplomacy.Technology),
                    _ => Assert.Fail(), allianceEffects);
                using var audience = service.Begin(actor, other, false, origin, "network/war-reply");
                Assert.IsType<DiplomaticAudienceDecision.Emissary>(audience.Resume());
                world.Diplomacy.RequestMode = 1;
                world.Diplomacy.WarTarget = ai;
                world.Diplomacy.Demand = 50;
                var proposal = Assert.IsType<DiplomaticAudienceDecision.Offer>(audience.Resume(new(0)));
                Assert.Equal(AudienceOfferKind.JoinWar, proposal.Value.Kind);
                var next = audience.Resume(new(1));
                until(() =>
                {
                    if (next == null && !audience.Completed)
                    { next = audience.Resume(); }
                    return next != null || audience.Completed;
                });
                Assert.Null(world.Diplomacy.WarTarget);
            }
            if (action != DiplomacyCase.JoinWar)
            {
                Assert.Equal([NegotiatedTreatyKind.Alliance], signed);
                Assert.True(world.Civilizations[actor].Treaties[other].Alliance);
            }
            Assert.Equal(credit + 1, world.Civilizations[other].ReputationCredit[actor]);
            Assert.Equal(["maps", "AllianceCancelled"], allianceEffects.Events);
            reputationCost = world.Globals.Difficulty == Difficulty.Chieftain ? 0 : 1;
        }
    }

    private sealed class AllianceEffects : IDiplomaticWarEffects, IDiplomaticProposalEffects, ITreatyNegotiationEffects,
        IDiplomaticTechnologyEffects, IDiplomaticAudienceEffects, IOpeningTreatyEffects, IEmissaryEffects
    {
        public List<string> Events { get; } = [];
        public void Notice(DiplomaticWarNotice notice) => Events.Add(notice.Kind.ToString());
        public void Notice(TreatyNegotiationNotice notice) => Assert.Fail();
        public void Notice(TechnologyNegotiationNotice notice) { }
        public void Notice(AudienceNotice notice) => Events.Add(notice.Kind.ToString());
        public void Notice(OpeningTreatyNotice notice) => Assert.Fail();
        public void Notice(EmissaryNotice notice) { }
        public void OpenLeader(int counterpart) { }
        public void CloseLeader() { }
        public void EnsureVisible(MapPoint point, int observer) { }
        public void RefreshStatus() => Assert.Fail();
        public void ClearActiveUnitBlink() => Events.Add("blink");
        public void RedrawMaps(int localHuman) => Events.Add("maps");
        public void MoveCursor(MapPoint position) => Assert.Fail();
        public void CancelledAlliance(int actor, DiplomaticParty other) => Events.Add("cancel");
    }

    private sealed class WithdrawalEffects : IDiplomaticDemandEffects
    {
        public List<MapPoint> Redrawn { get; } = [];
        public List<DiplomaticDemandNoticeKind> Notices { get; } = [];
        public void Notice(DiplomaticDemandNotice notice) => Notices.Add(notice.Kind);
        public void RefreshStatus() => Assert.Fail();
        public void Redraw(MapPoint position) => Redrawn.Add(position);
    }

    private sealed class GiftEffects : IDiplomaticGiftEffects
    {
        public List<CitySlot> Refreshed { get; } = [];
        public List<DiplomaticGiftNoticeKind> Notices { get; } = [];
        public void Notice(DiplomaticGiftNotice notice) => Notices.Add(notice.Kind);
        public void RefreshStatus() { }
        public void RefreshCity(CitySlot city) => Refreshed.Add(city);
    }

    private sealed class WarOfferEffects : IDiplomaticFavorEffects, INegotiatedMapEffects
    {
        public int Declarations { get; private set; }
        public int Betrayals { get; private set; }
        public void Notice(DiplomaticFavorNotice notice)
        {
            if (notice.Kind == DiplomaticFavorNoticeKind.BetrayAlly)
            { ++Betrayals; return; }
            Assert.Equal(DiplomaticFavorNoticeKind.Declare, notice.Kind);
            ++Declarations;
        }
        public void RefreshStatus() { }
        public void Publish() { }
        public void Accepted(int requester, DiplomaticParty grantor) => Assert.Fail();
        public void RedrawMaps(int localHuman) => Assert.Fail();
    }
}
