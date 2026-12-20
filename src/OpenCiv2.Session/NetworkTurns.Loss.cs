using System.Text;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private readonly int[] lost = new int[8];
    private readonly bool[] drop = new bool[8];
    private int lostTotal;
    public string? LostPlayer { get; private set; }

    // N01 §11. The provider writes connection indexes. The host later reads
    // snapshot indexes by player slot, even when those indexes no longer match.
    public void RecordLoss(int connection)
    {
        if ((uint)connection < lost.Length)
        {
            lost[connection] = unchecked(lost[connection] + 1);
            lostTotal = unchecked(lostTotal + 1);
        }
    }

    private void QuitPlayer(int civilization)
    {
        if (civilization is >= 1 and <= 7)
        {
            drop[civilization] = true;
            DropFlagged();
        }
    }

    private int DropFlagged()
    {
        int count = 0;
        for (int i = 1; i <= 6; i++)
        {
            var player = lobby.Players[i];
            int civ = player.Civilization;
            if (player.Active == 0 || civ is < 1 or > 7 || !drop[civ])
            {
                continue;
            }
            if ((uint)player.Connection < lost.Length)
            {
                lost[player.Connection] = 0;
            }
            RemovePlayer(player, false);
            count++;
        }
        if (count != 0)
        {
            lobby.PublishClaims();
            lobby.PublishList();
        }
        return count;
    }

    private void RemovePlayer(LobbyPlayer player, bool notify)
    {
        int civ = player.Civilization;
        if (notify)
        {
            LostPlayer = player.Name;
            inbox.Send(255, Messages.EncodeArguments(106, [83, 1, 0, 0, 0, 0],
                Encoding.Latin1.GetBytes(player.Name + "\0"), 0));
        }
        lobby.Remove(player.Connection);
        if (civ is >= 1 and <= 7)
        {
            drop[civ] = false;
            RemoveHuman(civ, notify);
        }
    }

    private void RemoveHuman(int civilization, bool publish)
    {
        World.Globals.HumanPlayers = World.Globals.HumanPlayers.With(civilization, false);
        pendingHumans = pendingHumans.With(civilization, false);
        newPlayer[civilization] = false;
        if (autoplayRunning)
        { savedHumans = savedHumans.With(civilization, false); }
        lobby.ClearClaim(civilization, publish);
        if (stage == Stage.Wait && actor == civilization)
        {
            EndRemoteTurn(civilization);
        }
        Parley.PlayerRemoved(civilization);
        acceptedBribes.Remove(civilization);
        locks.Release(civilization);
    }

    private void CheckPlayers()
    {
        if (!Host)
        {
            if (lostTotal != 0)
            {
                ConnectionFailure = "Lost connection to the host.";
                Question = null;
                RequestStop();
                runtime.Publish();
            }
            return;
        }
        int removed = DropFlagged();
        for (int civ = 1; civ <= 7; civ++)
        {
            if (World.Globals.CivsAlive.Contains(civ) && (World.Globals.HumanPlayers.Contains(civ) || pendingHumans.Contains(civ)) &&
                !lobby.Players.Any(p => p.Active != 0 && p.Civilization == civ))
            {
                RemoveHuman(civ, true);
                removed++;
            }
        }
        if (lostTotal != 0)
        {
            var snapshot = lost[..7];
            lostTotal = 0;
            Array.Clear(lost, 0, 7);
            for (int i = 1; i <= 6; i++)
            {
                if (snapshot[i] > 0 && lobby.Players[i].Active != 0)
                {
                    RemovePlayer(lobby.Players[i], true);
                    removed++;
                }
            }
        }
        if (removed > 0)
        {
            World.Multiplayer.PlayerCount = lobby.Count;
            lobby.PublishList();
            Synchronize();
            runtime.Publish();
        }
    }

    private void LostNotice(ArgumentMessage message)
    {
        if (message.Arguments[0] == 83 && message.Arguments[1] == 1)
        {
            var bytes = message.Payload.ToArray();
            int length = Array.IndexOf(bytes, (byte)0);
            if (length is >= 0 and < 32)
            {
                LostPlayer = Encoding.Latin1.GetString(bytes, 0, length);
            }
        }
    }
}
