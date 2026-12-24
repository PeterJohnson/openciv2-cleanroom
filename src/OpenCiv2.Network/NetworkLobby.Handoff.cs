namespace OpenCiv2.Network;

public sealed partial class NetworkLobby
{
    public Func<string?, uint, bool>? Reopen { get; init; }
    public Action? StopListening { get; init; }
    public string LocalAddress => local.Address;
    public int TimeoutSeconds { get; init; } = 60;

    // N01 §12. The original updates the two mappings by *slot*, not civilization.
    public bool PromoteFirstRemote()
    {
        int selected = Array.FindIndex(players, 1, p => p.Active != 0);
        if (selected < 0)
        {
            return false;
        }
        players[0] = players[selected] with { Host = 1, Connection = 0 };
        mappings[0] = mappings[selected];
        Count--;
        mappings[selected] = -1;
        players[selected] = new(0, "", "", 0);
        return true;
    }

    public sealed record Roster(int Count, LobbyPlayer[] Players, int[] Mappings);
    public Roster Snapshot() => new(Count, players.ToArray(), mappings.ToArray());

    public bool Rejoin(string server, uint now)
    {
        // Native open starts an asynchronous connect. The old connection ID
        // cannot authorize resumed traffic before the new XDaemon greeting.
        Connection = -1;
        return Reopen?.Invoke(server, now) == true;
    }

    public bool BecomeHost(uint now, Roster saved)
    {
        if (Reopen?.Invoke(null, now) != true)
        {
            return false;
        }
        host = true;
        Handoff = false;
        Connection = LocalSlot = 0;
        Awaited = saved.Count - 1;
        Count = 1;
        Array.Fill(players, new(0, "", "", 0));
        Array.Fill(mappings, -1);
        players[0] = saved.Players[0] with { Host = 1, Connection = 0, Active = 1 };
        return true;
    }

    // A registration can be dispatched after its socket closed. Before
    // address matching, these rows have no civilization to drop through
    // the normal turn loss path. Retain the original reconnect deadline.
    public bool RefreshArrivals(Roster saved)
    {
        int previous = Awaited;
        for (int i = 1; i < players.Length; i++)
        {
            var player = players[i];
            if (player.Active != 0 && player.Connection > 0 && !inbox.HasLink(player.Connection))
            {
                if (Remove(player.Connection) && player.Civilization is >= 1 and <= 7)
                { ClearClaim(player.Civilization, false); }
            }
        }
        Awaited = saved.Count - Count;
        return previous != Awaited;
    }

    public bool MatchAddresses(Roster saved)
    {
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i].Active == 0)
            {
                continue;
            }
            var match = Array.Find(saved.Players, p => p.Address == players[i].Address);
            if (match == null || match.Civilization is < 1 or > 7)
            {
                return false;
            }
            mappings[match.Civilization] = i;
            players[i] = players[i] with { Civilization = match.Civilization };
        }
        return true;
    }
}
