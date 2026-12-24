using System.Diagnostics;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class DesktopNetworkTests
{
    public enum ReturnSchedule { None, FirstOnly, LostGreeting, LostArrival, ReplaceArrival, LostDuringPublication }

    [Theory]
    [InlineData(ReturnSchedule.None)]
    [InlineData(ReturnSchedule.FirstOnly)]
    [InlineData(ReturnSchedule.LostGreeting)]
    [InlineData(ReturnSchedule.LostArrival)]
    [InlineData(ReturnSchedule.ReplaceArrival)]
    [InlineData(ReturnSchedule.LostDuringPublication)]
    public void PromotionTimeoutDistinguishesPartialArrival(ReturnSchedule schedule)
    {
        bool partial = schedule != ReturnSchedule.None;
        bool loseGreeting = schedule == ReturnSchedule.LostGreeting;
        bool replace = schedule == ReturnSchedule.ReplaceArrival;
        bool publishLoss = schedule == ReturnSchedule.LostDuringPublication;
        bool holdPublication = false;
        uint now = 0;
        var rules = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        var runtime = new List<SessionRuntime>();
        var sockets = new List<DesktopLobby>();
        var random = new List<GameplayRandom>();
        var setup = new List<NetworkStart>();
        var turns = new List<NetworkTurns>();
        bool closed = false, dropped = false, releaseLast = false;
        void Until(Func<bool> done, string phase)
        {
            var watch = Stopwatch.StartNew();
            while (!done())
            {
                Assert.True(watch.ElapsedMilliseconds < 10000, $"{phase} at {now}");
                for (int i = 0; i < sockets.Count; i++)
                {
                    // All three guests acknowledge the old host. One or both
                    // of the non-promoted guests then stop before reconnecting.
                    if (!releaseLast && i >= (partial ? 3 : 2) && turns.Count > i && turns[i].Transferring)
                    { continue; }
                    if (closed && i == 1 || dropped && i == 2)
                    { continue; }
                    var status = sockets[i].Pump(now);
                    if (loseGreeting && i == 1 && runtime[1].World.Multiplayer.NetworkHost && status == null)
                    {
                        // Accept has installed the new TCP socket. Close before
                        // the 500 ms delay expires and XDaemon sends the ID.
                        Assert.Equal(-1, sockets[2].Lobby.Connection);
                        sockets[i].Dispose();
                        closed = true;
                        continue;
                    }
                    if (status != null && !setup[i].Ready)
                    { setup[i].Poll(now); }
                    Assert.Null(sockets[i].Error);
                    if (turns.Count > i && !(i == 1 && holdPublication))
                    { turns[i].PumpClock(); }
                }
                now++;
                Thread.Yield();
            }
        }
        void Run(int index, string command)
        {
            var player = turns[index].Player!;
            var result = player.Submit(new(command, new([])));
            Until(() =>
            {
                runtime[index].AdvanceOne();
                result = player.Result(result.Correlation.Command)!;
                return result.Status.Terminal();
            }, command);
            Assert.Equal(CommandStatus.Completed, result.Status);
        }
        try
        {
            for (int i = 0; i < 4; i++)
            {
                string name = $"Seat {i}";
                sockets.Add(new($"127.0.0.{i + 1}", name, "Room", i == 0 ? null : "127.0.0.1",
                    now, i == 0 ? 0 : sockets[0].Port, 0));
                runtime.Add(new(new(), new((ulong)i + 1)));
                random.Add(new((uint)(45 + i), $"transfer-{i}"));
                setup.Add(new(runtime[i], sockets[i].Inbox, sockets[i].Lobby, i == 0, random[i], new(rules)));
                if (i > 0)
                { Until(() => sockets[i].Answer != null, "registered"); }
            }
            setup[0].Start();
            Until(() => setup.All(s => s.Choosing), "choosing");
            for (int i = 0; i < setup.Count; i++)
            {
                setup[i].Choose(setup[i].Choices().First().Leader, $"Seat {i}");
                Until(() => setup[i].LocalCivilization > 0 && sockets.All(p =>
                    System.Numerics.BitOperations.PopCount(p.Lobby.Claimed) == i + 1), "assigned");
            }
            Until(() => setup.All(s => s.Ready), "launch");
            for (int i = 0; i < setup.Count; i++)
            {
                setup[i].Dispose();
                turns.Add(Play(runtime[i], sockets[i], setup[i], random[i], () => now));
            }
            Run(0, NetworkTurns.Advance);
            Assert.True(turns[0].ScheduleTransfer());
            Run(0, NetworkTurns.EndTurn);
            if (loseGreeting)
            {
                Until(() => closed && sockets[2].Inbox.DisconnectedAndDrained, "closed during greeting");
                Assert.True(turns[2].Stopped);
                Assert.False(turns[2].Transferring);
                Assert.False(runtime[2].World.PlayerPhaseActive);
                Assert.False(runtime[2].World.TurnLoopActive);
                Assert.Contains("new host", turns[2].TransferMessage);
                return;
            }
            Until(() => turns[0].Stopped && runtime[1].World.Multiplayer.NetworkHost &&
                sockets[1].Lobby.Awaited == (partial ? 1 : 2), "rebind");
            Assert.True(turns[1].Transferring);
            if (schedule == ReturnSchedule.LostArrival || replace)
            {
                // The new host received registration, but has not matched
                // addresses yet. The other guest is still on the old link.
                Assert.Equal(2, sockets[1].PlayerCount);
                dropped = true;
                sockets[2].Dispose();
                Until(() => sockets[1].PlayerCount == 1, "registered arrival disconnected");
                Assert.Equal(2, sockets[1].Lobby.Awaited);
                Assert.True(turns[1].Transferring);
            }
            if (replace)
            {
                releaseLast = true;
                Until(() => sockets[1].Lobby.Awaited == 1, "last guest registered");
                Assert.True(turns[1].Transferring);
            }
            if (publishLoss)
            {
                releaseLast = true;
                Until(() => sockets[1].Lobby.Awaited == 0, "both guests registered");
                Assert.True(turns[1].Transferring);
                Assert.Equal(3, sockets[1].PlayerCount);
                Assert.True(sockets[1].Lobby.Handoff);
                // Pump the socket close between PublishList and the flush poll.
                holdPublication = true;
                sockets[1].Lobby.PlayingLoss += id =>
                {
                    Assert.Equal(1, id);
                    holdPublication = false;
                };
                dropped = true;
                sockets[2].Dispose();
                Until(() => !holdPublication, "loss during roster publication");
            }
            else
            { now += 61000; }
            Until(() => !turns[1].Transferring, "timeout");
            if (!partial || schedule == ReturnSchedule.LostArrival)
            {
                Assert.True(turns[1].Stopped);
                Assert.False(runtime[1].World.PlayerPhaseActive);
                Assert.False(runtime[1].World.TurnLoopActive);
                Assert.Contains("No players reconnected", turns[1].TransferMessage);
                return;
            }
            Assert.Contains("1 player did not reconnect", turns[1].TransferMessage);
            Assert.False(turns[1].Stopped);
            int survivor = dropped ? 3 : 2;
            int absent = dropped ? 2 : 3;
            int slot = publishLoss ? 2 : 1;
            Assert.Equal(setup[survivor].LocalCivilization, sockets[1].Lobby.Players[slot].Civilization);
            Until(() => !turns[survivor].Transferring && sockets[survivor].Lobby.LocalSlot == slot && sockets[survivor].PlayerCount == 2 &&
                runtime[1].World.Globals.HumanPlayers.Count == 2, "remaining roster");
            Assert.Equal(2, sockets[1].PlayerCount);
            Assert.False(runtime[1].World.Globals.HumanPlayers.Contains(setup[absent].LocalCivilization));
            Run(1, NetworkTurns.Advance);
            Assert.True(turns[1].CanSave);
            Run(1, NetworkTurns.EndTurn);
            Until(() => turns[survivor].Player!.ObserveSinglePlayer()!.CanAdvance, "new grant");
            Run(survivor, NetworkTurns.Advance);
            Assert.True(turns[survivor].CanSave);
        }
        finally
        {
            foreach (var turn in turns) { turn.Dispose(); }
            foreach (var s in setup) { s.Dispose(); }
            foreach (var r in runtime) { r.Dispose(); }
            foreach (var socket in sockets) { socket.Dispose(); }
        }
    }
}
