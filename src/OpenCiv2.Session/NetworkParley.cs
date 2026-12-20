using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.IO;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public enum Meeting { Closed, Requesting, Invited, Accepted, Compose, AwaitOffer, Review, AwaitResponse }

/// <summary>V05 §7. A proposal stays private to the parties until accepted.</summary>
public sealed partial class NetworkParley
{
    private readonly ParleyTransfers transfers;
    private readonly StackOperations stacks;
    private readonly DiplomaticReports reports;
    private readonly Action synchronize;
    private readonly SessionRuntime runtime;
    private readonly NetworkLobby lobby;
    private readonly MessageInbox inbox;
    private readonly Func<int> ticks;
    private readonly Action<ParleyOffer> execute;
    private int started;
    private int Local => runtime.World.Multiplayer.LocalHuman;
    private bool Host => runtime.World.Multiplayer.NetworkHost;
    private ParleyOffer? outgoing, received, authorized;
    public Meeting Stage { get; private set; }
    public int Other { get; private set; } = -1;
    public bool Active => Stage != Meeting.Closed;
    public string Name => Other > 0 ? CivilizationText.Leader(runtime.World, runtime.Process.Rules, Other) : "";
    public string Peer => Other > 0 ? CivilizationText.Plural(runtime.World, runtime.Process.Rules, Other) : "";
    public string Invitation { get; private set; } = "";
    public string Attitude
    {
        get
        {
            if (Other <= 0)
            { return ""; }
            int value = runtime.World.Civilizations[Other].Attitude[Local];
            int category = value == 0 ? 0 : DiplomaticAttitudes.Category(value);
            return RuleText.Display(runtime.Process.Rules.Definitions.DiplomaticAttitudes[category].Name);
        }
    }
    public string? Notice { get; private set; }
    public ParleyOffer? Reviewing => Stage == Meeting.Review ? received : null;
    public int Balance => runtime.World.Civilizations[Local].Gold;

    internal NetworkParley(SessionRuntime runtime, NetworkLobby lobby, MessageInbox inbox, Func<int> ticks, Action<ParleyOffer> execute, ParleyTransfers transfers,
        StackOperations stacks, DiplomaticReports reports, Action synchronize)
    {
        this.runtime = runtime;
        this.lobby = lobby;
        this.inbox = inbox;
        this.ticks = ticks;
        this.execute = execute;
        this.transfers = transfers;
        this.stacks = stacks;
        this.reports = reports;
        this.synchronize = synchronize;
    }

    private ushort? Connection(int civilization)
    {
        if (civilization is < 1 or > 7)
        { return null; }
        int slot = lobby.Mappings[civilization];
        return slot >= 0 && slot < lobby.Players.Count && lobby.Players[slot] is { Active: 1 } p &&
            p.Civilization == civilization ? checked((ushort)p.Connection) : null;
    }

    public bool Invite(int other)
    {
        if (Active || other == Local || Connection(other) is not { } id)
        { return false; }
        DiplomaticRelations.Set(runtime.World, Local, other, new() { Contact = true, RecentContact = true });
        return Begin(other, id);
    }

    internal bool Meet(int first, int second)
    {
        int other = first == Local ? second : first;
        if (Local != first && Local != second || Active || Connection(other) is not { } id)
        { return false; }
        return Begin(other, id);
    }

    private bool Begin(int other, ushort id)
    {
        Other = other;
        Stage = Meeting.Requesting;
        Notice = null;
        started = ticks();
        if (!inbox.Send(id, Messages.EncodeArguments(106, [61, 0, 0, Local, 0, 0], [], 0)))
        {
            Finish("Player unavailable.");
            return false;
        }
        return true;
    }

    private void Reply(ushort destination, int value) =>
        inbox.Send(destination, Messages.EncodeArguments(128, [value, 0, 0, 0, 0, 0], [], 0));

    internal void Request(ushort sender, int requester)
    {
        var world = runtime.World;
        if (Connection(requester) != sender || requester == Local)
        { return; }
        world.Civilizations[requester].LastContactTurn[Local] = world.Globals.Turn;
        world.Civilizations[Local].LastContactTurn[requester] = world.Globals.Turn;
        if (Active || lobby.Handoff || !world.Globals.HumanPlayers.Contains(Local))
        {
            Reply(sender, 2);
            return;
        }
        Other = requester;
        var rules = runtime.Process.Rules;
        Invitation = $"{CivilizationText.Leader(world, rules, Local)} of the {CivilizationText.Plural(world, rules, Local)}, " +
            $"{CivilizationText.Title(world, rules, Other)} {Name} of the {Peer} requests an audience. " +
            $"Their attitude toward you is {Attitude}.";
        Stage = Meeting.Invited;
        Notice = null;
        started = ticks();
    }

    public void Answer(bool accept)
    {
        if (Stage != Meeting.Invited || Connection(Other) is not { } id)
        { return; }
        if (lobby.Handoff)
        {
            Reply(id, 2);
            Finish("Player is busy.");
            return;
        }
        if (inbox.Received(129) != 0)
        {
            inbox.ResetCount(129);
            Finish("Negotiation cancelled.");
            return;
        }
        Reply(id, accept ? 1 : 0);
        if (inbox.Received(129) != 0)
        {
            inbox.ResetCount(129);
            Finish("Negotiation cancelled.");
            return;
        }
        if (accept)
        { Stage = Meeting.AwaitOffer; }
        else
        { Finish(null); }
    }

    public (bool[] Enabled, int Selected) TreatyOptions(bool standalone)
    {
        var relation = runtime.World.Civilizations[Local].Treaties[Other];
        bool[] enabled = [!relation.Ceasefire, !relation.Peace, !relation.Alliance,
            standalone && (relation.Ceasefire || relation.Peace || relation.Alliance)];
        int selected = 0;
        if (!enabled[0])
        { selected = 1; }
        if (selected == 1 && !enabled[1])
        { selected = 2; }
        if (selected == 2 && !enabled[2])
        { selected = standalone ? 3 : 0; }
        return (enabled, selected);
    }

    public void Compose()
    {
        if (Stage == Meeting.Accepted)
        { Stage = Meeting.Compose; }
    }

    private sealed record Asset(int Id, string Name, int Count, bool Palace = false, string? Home = null);

    private IEnumerable<(int Id, string Name, int Count)> Assets(OfferKind kind, int owner, bool visible, bool gift = false, bool byHome = false)
    {
        var world = runtime.World;
        bool details = gift || Disclosed(kind, visible);
        bool units = kind == OfferKind.Units;
        byHome &= units && details;
        var rows = new List<Asset>();
        if (units)
        {
            for (int i = 0; i < world.Entities.Units.End; i++)
            {
                var unit = world.Entities.Units.Storage[i];
                if (!unit.Token.Occupied || unit.Owner.Value != owner || visible && !unit.Visibility.Contains(Local) || !transfers.Eligible(i))
                { continue; }
                string name = runtime.Process.Rules.Definitions.Units[unit.Type.Value].Identity.Name;
                string? home = details && unit.Home is { } slot && world.Entities.Cities.Live(slot)
                    ? world.Entities.Cities.At(slot).Name : null;
                rows.Add(new(unchecked((int)unit.Token.Value), name, 0, Home: home));
            }
        }
        else
        {
            for (int i = 0; i < world.Entities.Cities.End; i++)
            {
                var city = world.Entities.Cities.Storage[i];
                if (!city.Token.Occupied || city.Owner.Value != owner || visible && !city.KnownTo.Contains(Local))
                { continue; }
                int first = stacks.FirstAt(city.Position);
                int count = first < 0 ? 0 : stacks.Count(first);
                rows.Add(new(unchecked((int)city.Token.Value), city.Name, count,
                    BuildingQueries.HasBuilding(world, new((ushort)i), BuildingIds.Palace)));
            }
        }

        // P07 §23 exchanges nonadjacent rows, including IDs and packed counts.
        for (int i = 0; i < rows.Count; i++)
        {
            for (int j = i + 1; j < rows.Count; j++)
            {
                var left = rows[i];
                var right = rows[j];
                if (byHome ? string.CompareOrdinal(left.Home, right.Home) > 0 :
                    right.Palace || !left.Palace && string.CompareOrdinal(left.Name, right.Name) > 0)
                { (rows[i], rows[j]) = (right, left); }
            }
            var row = rows[i];
            string label = row.Name;
            if (row.Palace)
            { label += " (Palace)"; }
            else if (details && !units)
            { label += $" ({row.Count} units)"; }
            else if (details)
            { label = byHome ? $"{row.Home ?? "None"} · {row.Name}" : $"{row.Name} ({row.Home ?? "None"})"; }
            yield return (row.Id, label, row.Count);
        }
    }

    public IEnumerable<(int Id, string Name, int Count)> Choices(OfferKind kind, bool receiving, bool gift = false, bool byHome = false)
    {
        var world = runtime.World;
        var rules = runtime.Process.Rules.Definitions;
        var relation = world.Civilizations[Local].Treaties[Other];
        bool reveal = world.Globals.RevealMap != 0 || BuildingQueries.HasWonder(world, rules, Local, WonderIds.MarcoPolo);
        if (kind is OfferKind.Units or OfferKind.Cities)
        {
            foreach (var row in Assets(kind, receiving ? Other : Local, receiving, gift && !receiving, byHome))
            { yield return row; }
        }
        else if (kind == OfferKind.War)
        {
            bool all = reveal || world.Globals.WonderCity[WonderIds.UnitedNations] != BuildingQueries.Unbuilt;
            for (int i = 1; i <= 7; i++)
            {
                if (i != Local && i != Other && (all || world.Civilizations[Local].Treaties[i].Contact))
                { yield return (i, CivilizationText.Leader(world, runtime.Process.Rules, i), 0); }
            }
        }
        else if (kind == OfferKind.Advances)
        {
            bool known = reveal || relation.Embassy || relation.Alliance || BuildingQueries.HasWonder(world, rules, Local, WonderIds.UnitedNations);
            for (int i = 0; i < Math.Min(100, rules.Advances.Length); i++)
            {
                bool own = CivilizationKnowledge.KnowsAdvance(world.Civilizations, Local, i);
                if (own == receiving)
                { continue; }
                if (known ? CivilizationKnowledge.KnowsAdvance(world.Civilizations, Other, i) != receiving :
                    receiving && (i >= 89 || !rules.Advances[i].Enabled))
                { continue; }
                yield return (i, rules.Advances[i].Identity.Name, 0);
            }
        }
    }

    private string DescribeAssets(OfferItem item)
    {
        var visible = Assets(item.Kind, Local, false).Concat(Assets(item.Kind, Other, true)).ToLookup(row => row.Id);
        return string.Join(", ", item.Words.Where((_, i) => item.Kind == OfferKind.Units || i % 2 == 0)
            .Select(id => visible[id].LastOrDefault().Name ?? (item.Kind == OfferKind.Units ? "Undisclosed unit" : "Undisclosed city")));
    }
    public string Describe(OfferItem item) => item.Kind switch
    {
        OfferKind.Units or OfferKind.Cities => DescribeAssets(item),
        OfferKind.Gold => $"{item.Value} gold",
        OfferKind.Maps => item.Value switch { 0 => "Full maps", 1 => "Cities and terrain", _ => "Terrain" },
        OfferKind.Treaty or OfferKind.TreatyChoice => item.Value switch
        { 0 => "Ceasefire", 1 => "Peace", 2 => "Alliance", _ => "Cancel treaty" },
        OfferKind.Advances => string.Join(", ", item.Words.Select(i => runtime.Process.Rules.Definitions.Advances[i].Identity.Name)),
        OfferKind.War => "War against " + string.Join(", ", item.Words.Select(i => CivilizationText.Leader(runtime.World, runtime.Process.Rules, i))),
        _ => item.Kind.ToString()
    };

    public bool Offer(OfferMode mode, OfferItem right, OfferItem? left = null)
    {
        if (Stage != Meeting.Compose || Connection(Other) is not { } id)
        { return false; }
        var offer = new ParleyOffer(mode, Local, Other, (int)right.Kind, right, left);
        if (!offer.Valid)
        { return false; }
        outgoing = null;
        bool sent = inbox.Send(id, offer.Packet());
        if (mode == OfferMode.Treaty && right.Value == 3)
        {
            // V05 §7. Cancellation takes effect at the send attempt. Publish
            // after the private transaction so other peers also learn the
            // result, without requesting approval or sending Execute.
            CancelTreaty();
            synchronize();
        }
        else
        {
            outgoing = offer;
            Stage = Meeting.AwaitResponse;
            Notice = sent ? null : "The offer could not be delivered.";
        }
        return sent;
    }

    private void CancelTreaty()
    {
        var world = runtime.World;
        var relation = world.Civilizations[Local].Treaties[Other];
        if (relation.Alliance)
        { DiplomaticRelations.Clear(world, Local, Other, new() { Alliance = true }); }
        else if (relation.Peace)
        { DiplomaticRelations.Clear(world, Local, Other, new() { Peace = true }); }
        else if (relation.Ceasefire)
        { DiplomaticRelations.Clear(world, Local, Other, new() { Ceasefire = true }); }
        Notice = "Treaty cancelled.";
        runtime.Publish();
    }

    public void Accept() => Respond(131);
    public void Decline() => Respond(132);
    public void Counter() => Respond(133);
    private void Respond(uint kind)
    {
        if (Stage != Meeting.Review || received == null || Connection(Other) is not { } id)
        { return; }
        if (!inbox.Header(id, kind))
        { return; }
        if (kind == 131 && Host)
        { authorized = received; }
        Stage = kind == 132 ? Meeting.AwaitOffer : Meeting.Compose;
        received = null;
        Notice = null;
    }

    // Guest-to-guest proposals pass through the host. Observe acceptance there without
    // dispatching a private transaction to the host's own parley window or counters.
    private readonly Dictionary<(ushort, ushort), ParleyOffer> relayed = new(), approved = new();
    internal void PlayerRemoved(int civilization)
    {
        bool Involves(ParleyOffer offer) => offer.Proposer == civilization || offer.Counterpart == civilization;
        if (authorized != null && Involves(authorized))
        { authorized = null; }
        foreach (var offers in new[] { relayed, approved })
        {
            foreach (var key in offers.Where(pair => Involves(pair.Value)).Select(pair => pair.Key).ToArray())
            { offers.Remove(key); }
        }
        if (Other == civilization)
        { Finish("Player unavailable."); }
    }

    internal void Observe(FrameView frame)
    {
        if (!Host || frame.Payload.Length < Messages.HeaderSize)
        { return; }
        ushort from = (ushort)(frame.Tag >> 24), to = (ushort)((frame.Tag >> 16) & 255);
        try
        {
            switch (Messages.DecodeHeader(frame.Payload).Kind)
            {
                case 130:
                    var offer = ParleyOffer.Decode(Messages.Decode(frame.Payload));
                    if (Connection(offer.Proposer) == from && Connection(offer.Counterpart) == to)
                    { relayed[(from, to)] = offer; }
                    break;
                case 131:
                    if (relayed.Remove((to, from), out var agreed))
                    { approved[(to, from)] = agreed; }
                    break;
                case 129 or 132 or 133:
                    relayed.Remove((to, from));
                    relayed.Remove((from, to));
                    break;
            }
        }
        catch (DecodeException) { /* Invalid transactions confer no execution authority. */ }
    }

    internal void Receive(ushort sender, Message message)
    {
        uint kind = message.Header.Kind;
        if (kind == 134 && Host)
        {
            var offer = ParleyOffer.Decode(message);
            if (Connection(offer.Proposer) != sender || Connection(offer.Counterpart) is not { } counterpart)
            { return; }
            if (offer.Counterpart == Local)
            {
                if (authorized == null || !authorized.Packet().AsSpan().SequenceEqual(offer.Packet()))
                { return; }
                authorized = null;
            }
            else if (!approved.TryGetValue((sender, counterpart), out var agreed) ||
                !agreed.Packet().AsSpan().SequenceEqual(offer.Packet()))
            { return; }
            else
            { approved.Remove((sender, counterpart)); }
            execute(offer);
            return;
        }
        if (!Active)
        { return; }
        // N02 uses the sender as a table slot for cancellation. A pending
        // invitation or open parley also admits cancellation independently.
        if (kind == 129)
        {
            if (Stage == Meeting.Invited)
            { Answer(false); }
            else if (InDialogue)
            { Close(); }
            else if (sender < lobby.Players.Count && lobby.Players[sender].Civilization == Other)
            {
                inbox.ResetCount(129);
                Finish("Negotiation cancelled.");
            }
            return;
        }
        if (Connection(Other) != sender)
        { return; }
        switch (kind)
        {
            case 128 when Stage == Meeting.Requesting:
                int reply = Messages.DecodeArguments(Messages.Encode(message)).Arguments[0];
                if (reply != 1)
                { Finish(reply < 1 ? "Audience declined." : "Player is busy."); }
                else
                {
                    Stage = Meeting.Accepted;
                    started = ticks();
                }
                break;
            case 130:
                received = ParleyOffer.Decode(message);
                if (received.Proposer != Other || received.Counterpart != Local)
                { received = null; }
                break;
        }
        ProcessReply();
    }

    private void ProcessReply()
    {
        if (Stage == Meeting.AwaitOffer && inbox.Received(130) != 0 && received != null)
        {
            inbox.ResetCount(130);
            if (received.Mode == OfferMode.Treaty && received.Right.Value == 3)
            {
                received = null;
                CancelTreaty();
            }
            else
            {
                Stage = Meeting.Review;
                Notice = null;
            }
        }
        else if (Stage == Meeting.AwaitResponse && inbox.Received(131) != 0)
        {
            inbox.ResetCount(131);
            if (outgoing != null)
            {
                if (Host)
                { execute(outgoing); }
                else
                { inbox.Send(0, outgoing.Packet(true)); }
                outgoing = null;
            }
            Stage = Meeting.AwaitOffer;
            Notice = "Offer accepted.";
        }
        else if (Stage == Meeting.AwaitResponse && inbox.Received(132) != 0)
        {
            inbox.ResetCount(132);
            Stage = Meeting.Compose;
            Notice = "Offer declined.";
        }
        else if (Stage == Meeting.AwaitResponse && inbox.Received(133) != 0)
        {
            inbox.ResetCount(133);
            Stage = Meeting.AwaitOffer;
            Notice = "Counteroffer requested.";
        }
    }

    internal void Poll()
    {
        if (!Active)
        { return; }
        if (Intelligence != null && !browsing && unchecked(ticks() - intelligenceStart) > 1200)
        { CloseIntelligence(); }
        int elapsed = unchecked(ticks() - started);
        if (lobby.Handoff && Stage == Meeting.Invited)
        {
            if (Connection(Other) is { } id)
            { Reply(id, 2); }
            Finish("Player is busy.");
        }
        else if (Stage == Meeting.Invited && inbox.Received(129) != 0)
        { Answer(false); }
        else if (Stage is Meeting.Requesting or Meeting.Accepted && inbox.Received(129) != 0)
        {
            inbox.ResetCount(129);
            Finish("Negotiation cancelled.");
        }
        else if (Connection(Other) == null || lobby.Handoff)
        { Finish("Player unavailable."); }
        else if (Stage == Meeting.Invited && elapsed >= 1201)
        { Answer(false); }
        else if (Stage is Meeting.Requesting or Meeting.Accepted && elapsed >= lobby.TimeoutSeconds * 60)
        {
            if (Stage == Meeting.Accepted)
            { Compose(); }
            else
            { Finish("No reply."); }
        }
        else
        { ProcessReply(); }
    }

    public void Close()
    {
        if (Stage == Meeting.Invited)
        { Answer(false); return; }
        outgoing = received = null;
        if (Other > 0 && inbox.Received(131) == 0)
        {
            if (inbox.Received(129) != 0)
            {
                inbox.ResetCount(129);
                Finish("Negotiation cancelled.");
                return;
            }
            if (Connection(Other) is { } id)
            { inbox.Header(id, 129); }
        }
        Finish(null);
    }

    private void Finish(string? notice)
    {
        CloseIntelligence();
        Conceal();
        Invitation = "";
        Stage = Meeting.Closed;
        outgoing = received = null;
        Other = -1;
        Notice = notice;
    }
}
