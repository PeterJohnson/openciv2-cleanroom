using System.Buffers.Binary;
using OpenCiv2.IO;

namespace OpenCiv2.Network;

/// <summary>N01 player records and N02 Appendix A. A connection, table index and civilization are distinct.</summary>
public sealed record LobbyPlayer(int Connection, string Address, string Name, int Civilization = -1)
{
    public int Auxiliary { get; init; }
    public int Row { get; init; }
    public byte Host { get; init; }
    public byte Active { get; init; }

    public void Write(Span<byte> bytes)
    {
        BinaryPrimitives.WriteInt32LittleEndian(bytes, Connection);
        GameAdvertisement.WriteText(bytes, 4, Address);
        GameAdvertisement.WriteText(bytes, 36, Name);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[68..], Auxiliary);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[72..], Row);
        bytes[76] = Host;
        bytes[77] = Active;
        BinaryPrimitives.WriteInt32LittleEndian(bytes[80..], Civilization);
    }

    public static LobbyPlayer Read(ReadOnlySpan<byte> bytes) => new(BinaryPrimitives.ReadInt32LittleEndian(bytes),
        GameAdvertisement.ReadText(bytes, 4), GameAdvertisement.ReadText(bytes, 36),
        BinaryPrimitives.ReadInt32LittleEndian(bytes[80..]))
    {
        Auxiliary = BinaryPrimitives.ReadInt32LittleEndian(bytes[68..]),
        Row = BinaryPrimitives.ReadInt32LittleEndian(bytes[72..]),
        Host = bytes[76],
        Active = bytes[77]
    };
}

/// <summary>Live membership shared by the N01 lobby and the N02 section owner.</summary>
public interface ILobbyMembership
{
    ushort Claimed { get; set; }
    byte Humans { get; set; }
}

/// <summary>N01 §§3, 6–8, 10. TCP player registration and civilization claims.</summary>
public sealed partial class NetworkLobby
{
    private readonly MessageInbox inbox;
    private readonly LobbyPlayer local;
    private bool host;
    private readonly LobbyPlayer[] players = new LobbyPlayer[7];
    // A dropped chooser has no civilization mapping yet. Track the accepted
    // claim separately so removal never indexes a table with civilization -1.
    private readonly int[] choosing = new int[8];
    private readonly int[] mappings = new int[8];
    public IReadOnlyList<LobbyPlayer> Players => Array.AsReadOnly(players);
    public IReadOnlyList<int> Mappings => Array.AsReadOnly(mappings);
    public int Count { get; private set; } = 1;
    public int Awaited { get; private set; }
    public int LocalSlot { get; private set; }
    public int Connection { get; private set; } = -1;
    public int Maximum { get; init; } = 7;
    public bool Handoff { get; set; }
    private sealed class StandaloneMembership : ILobbyMembership
    {
        public ushort Claimed { get; set; }
        public byte Humans { get; set; }
    }

    public ILobbyMembership Membership { private get; set; } = new StandaloneMembership();
    public ushort Claimed { get => Membership.Claimed; private set => Membership.Claimed = value; }
    public byte Humans { get => Membership.Humans; set => Membership.Humans = value; }

    // N01 §§7, 11. A reused connection can still have an active, unassigned
    // row after the host clears the civilization. Neither update alone suffices.
    public bool SeatReleased(int civilization) =>
        !host && civilization is >= 1 and <= 7 && mappings[civilization] == -1 &&
        ((Claimed | Humans) & (1 << civilization)) == 0 &&
        !Array.Exists(players, p => p.Active != 0 && p.Civilization == civilization);

    public NetworkGamePath GamePath { get; set; } = new(0, "", "");
    public GameAdvertisement? Answer { get; private set; }
    public Func<GameAdvertisement>? Information { get; init; }

    public NetworkLobby(MessageInbox messages, bool isHost, string address, string name)
    {
        inbox = messages;
        host = isHost;
        local = new(0, address, name);
        Array.Fill(players, new(0, "", "", 0));
        players[0] = local with { Active = 1, Host = (byte)(host ? 1 : 0) };
    }

    public void Connected(int id)
    {
        if (id is < 0 or > 7)
        {
            return;
        }
        Connection = id;
        byte[] packet = new byte[100];
        Messages.InitializeHeader(packet, 47, 100);
        (local with { Connection = id }).Write(packet.AsSpan(16));
        inbox.Send(0, packet);
    }

    public bool Query() => inbox.Header(0, 18);

    private void Register(ushort sender, LobbyPlayer node)
    {
        if (Handoff || Count >= Maximum)
        {
            inbox.Header(sender, Handoff ? 11u : 17u);
            return;
        }
        int index = Array.FindIndex(players, p => p.Active == 0);
        if (index >= 0)
        {
            var previous = players[index];
            players[index] = new(node.Connection, node.Address, node.Name) { Active = 1 };
            Count++;
            Awaited--;
            if (Registered?.Invoke(sender) == false)
            {
                // N01 permits duplicate connection IDs. Undo this insertion
                // without removing the first matching player's seat or claim.
                players[index] = previous;
                Count--;
                Awaited++;
                inbox.Header(sender, 11);
                PublishList();
            }
        }
    }

    // N01 §11. The first matching connection governs removal, even if inactive.
    public bool Remove(int connection)
    {
        int slot = Array.FindIndex(players, p => p.Connection == connection);
        if (slot < 0 || players[slot].Active == 0)
        {
            return false;
        }
        int civ = players[slot].Civilization;
        if (civ is >= 1 and <= 7)
        {
            Humans = (byte)(Humans & ~(1 << civ));
            mappings[civ] = -1;
        }
        if (connection is >= 1 and <= 7 && choosing[connection] != 0)
        {
            ClearClaim(choosing[connection], true);
        }
        players[slot] = players[slot] with { Connection = 0, Address = "", Active = 0, Host = 0, Civilization = -1 };
        Count--;
        return true;
    }

    public bool Assign(ushort sender, int civilization)
    {
        int index = Array.FindIndex(players, p => p.Connection == sender);
        if (index < 0)
        {
            return false;
        }
        choosing[sender] = 0;
        mappings[civilization] = index;
        players[index] = players[index] with { Civilization = civilization, Active = 1, Host = (byte)(sender == 0 ? 1 : 0) };
        return true;
    }

    public bool PublishList()
    {
        var packet = new byte[640];
        Messages.InitializeHeader(packet, 4, 640);
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(16), Count);
        for (int i = 0; i < players.Length; i++)
        {
            players[i].Write(packet.AsSpan(20 + 84 * i));
        }
        for (int i = 0; i < mappings.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(608 + i * 4), mappings[i]);
        }
        return inbox.Send(255, packet);
    }

    private void ApplyList(ReadOnlySpan<byte> body)
    {
        int count = BinaryPrimitives.ReadInt32LittleEndian(body);
        if (count is < 0 or > 7)
        {
            return;
        }
        var slots = new LobbyPlayer[7];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = LobbyPlayer.Read(body[(4 + i * 84)..]);
        }
        Count = count;
        slots.CopyTo(players, 0);
        for (int i = 0; i < mappings.Length; i++)
        {
            mappings[i] = BinaryPrimitives.ReadInt32LittleEndian(body[(592 + i * 4)..]);
        }
        int match = Array.FindIndex(players, p => p.Active != 0 && p.Connection == Connection);
        if (match >= 0)
        {
            LocalSlot = match;
        }
    }

    public Action<int>? PollMessages { get; init; }
    public Func<ushort, bool>? Registered { get; set; }
    public Func<GameAdvertisement, GameAdvertisement>? RunningGame { get; set; }
    public GameAdvertisement Describe()
    {
        var basic = Information!();
        return RunningGame?.Invoke(basic) ?? basic;
    }

    public Action<int>? PlayingLoss { get; set; }

    private void Release(int mask)
    {
        Claimed = (ushort)(Claimed & ~mask);
        for (int i = 1; i < choosing.Length; i++)
        {
            if ((1 << choosing[i]) == mask)
            { choosing[i] = 0; }
        }
    }

    public void ClearClaim(int civilization, bool publish)
    {
        int mask = 1 << civilization;
        if ((Claimed & mask) != 0)
        {
            Release(mask);
            if (publish)
            {
                PublishClaims();
            }
            inbox.Increment(48);
        }
    }

    public bool PublishClaims()
    {
        var bytes = Messages.EncodeArguments(42, [unchecked((short)Claimed), 0, 0, 0, 0, 0], [], 0);
        inbox.Increment(42);
        return inbox.Send(255, bytes);
    }

    public bool RequestNation(int civilization, int leader, bool unlock = false)
    {
        if (!host)
        {
            return inbox.Send(0, Messages.EncodeArguments(unlock ? 49u : 48u, [leader, civilization, 0, 0, 0, 0], [], 0));
        }
        int mask = 1 << civilization;
        if (!unlock)
        {
            if ((Claimed & mask) == 0)
            {
                Claimed = unchecked((ushort)(Claimed | mask));
                PublishClaims();
                inbox.Increment(38);
                return true;
            }
            // N02 §2. An occupied local request falls through into local unlock.
            inbox.Increment(39);
        }
        Unlock(mask, true);
        return true;
    }

    private void Unlock(int mask, bool localRequest)
    {
        Humans = (byte)(Humans & Claimed);
        if ((Claimed & mask) != 0)
        {
            Release(mask);
            Humans = (byte)(Humans & Claimed);
            PublishClaims();
            inbox.Increment(localRequest ? 42u : 48u);
        }
    }

    public void Dispatch(ushort sender, Message message)
    {
        var body = message.Body.ToArray();
        try
        {
            switch (message.Header.Kind)
            {
                case 50 when host && sender is >= 1 and <= 6:
                    Remove(sender);
                    break;
                case 47 when host && body.Length == 84:
                    Register(sender, LobbyPlayer.Read(body));
                    break;
                case 18 when host && Information != null:
                    inbox.Send(sender, Messages.Encode(new(new(19, 308), new(Describe().Encode()))));
                    break;
                case 19 when !host && sender == 0 && body.Length == 292:
                    Answer = GameAdvertisement.Decode(body);
                    break;
                case 4 when !host && sender == 0 && body.Length == 624:
                    ApplyList(body);
                    break;
                case 42 when !host && sender == 0 && body.Length == 28:
                    Claimed = BinaryPrimitives.ReadUInt16LittleEndian(body);
                    Humans = (byte)(Humans & Claimed);
                    inbox.Increment(48);
                    break;
                case 48 when host && body.Length == 28:
                    int civilization = BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(4));
                    int mask = 1 << civilization;
                    if ((Claimed & mask) != 0)
                    {
                        inbox.Header(sender, 39);
                        break;
                    }
                    Claimed = unchecked((ushort)(Claimed | mask));
                    if (civilization is >= 1 and <= 7)
                    { choosing[sender] = civilization; }
                    inbox.Header(sender, 38);
                    PublishClaims();
                    inbox.Increment(48);
                    break;
                case 49 when host && body.Length == 28:
                    Unlock(1 << BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(4)), false);
                    break;
            }
        }
        catch (DecodeException)
        {
            // Reject unterminated remote strings before publishing a partial list.
        }
    }
}
