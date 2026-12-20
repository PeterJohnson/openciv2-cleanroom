using OpenCiv2.Core;
using OpenCiv2.Core.Units;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    bool INetworkMovement.Meet(int first, int second) => Parley.Meet(first, second);

    private void ExecuteOffer(ParleyOffer offer)
    {
        int a = offer.Proposer, b = offer.Counterpart;
        void Refresh(int civilization, uint kind)
        {
            if (civilization == Local)
            { runtime.Publish(); }
            else
            { inbox.Header(checked((ushort)lobby.Players[lobby.Mappings[civilization]].Connection), kind); }
        }
        void Give(int from, int to, OfferItem item)
        {
            switch (item.Kind)
            {
                case OfferKind.Gold:
                    int amount = Math.Min(World.Civilizations[from].Gold, item.Value);
                    unchecked
                    {
                        World.Civilizations[from].Gold -= amount;
                        World.Civilizations[to].Gold += amount;
                        DiplomaticAttitudes.Adjust(World, to, from, -(DiplomaticGifts.GoldValue(amount) * 3 / 2));
                    }
                    break;
                case OfferKind.Treaty or OfferKind.TreatyChoice:
                    if (item.Value == 0)
                    { DiplomaticRelations.Set(World, a, b, new() { Ceasefire = true }); }
                    if (item.Value == 1)
                    { DiplomaticRelations.Set(World, a, b, new() { Peace = true }); }
                    if (item.Value == 2)
                    { DiplomaticRelations.Set(World, a, b, new() { Alliance = true }); }
                    if (item.Value == 3)
                    {
                        var relations = World.Civilizations[a].Treaties;
                        if (relations[b].Ceasefire)
                        { DiplomaticRelations.Clear(World, a, b, new() { Ceasefire = true }); }
                        if (relations[b].Peace)
                        { DiplomaticRelations.Clear(World, a, b, new() { Peace = true }); }
                        if (relations[b].Alliance)
                        { DiplomaticRelations.Clear(World, a, b, new() { Alliance = true }); }
                    }
                    break;
                case OfferKind.War:
                    foreach (int target in item.Words)
                    { DiplomaticRelations.Set(World, from, target, new() { War = true }); }
                    break;
                case OfferKind.Maps:
                    MapOffer.Give(World, to, from, item.Value);
                    Refresh(to, 116);
                    break;
                case OfferKind.Advances:
                    foreach (int id in item.Words)
                    {
                        if (!CivilizationKnowledge.KnowsAdvance(World.Civilizations, from, id) ||
                            CivilizationKnowledge.KnowsAdvance(World.Civilizations, to, id))
                        { continue; }
                        using var grant = Gameplay.Research.Grants.Begin(to, id, 0, true, Call + "/offer/advance");
                        while (!grant.Completed)
                        {
                            if (grant.Resume() != null)
                            { throw new InvalidOperationException("Unexpected technology decision"); }
                        }
                    }
                    break;
            }
        }
        void Check(int civilization, int other)
        {
            if (World.UnitTotals[civilization] == 0 && World.Civilizations[civilization].CityCount == 0)
            { Gameplay.Lifecycle.Elimination.Check(civilization, other, Call + "/offer/elimination"); }
        }
        var previous = current;
        current = new(World, runtime.Process, runtime.GameplayRandom, runtime.PresentationRandom,
            null, default, (_, _) => runtime.Publish(), runtime.Publish);
        try
        {
            if (offer.Mode == OfferMode.Barter)
            { Give(a, b, offer.Left!); }
            if (offer.Mode == OfferMode.ExchangeMaps)
            { Give(b, a, offer.Right); }
            if (offer.Mode is OfferMode.Demand or OfferMode.Barter)
            { Give(b, a, offer.Right); }
            else
            { Give(a, b, offer.Right); }
            if (offer.Mode == OfferMode.JointWar)
            { Give(b, a, offer.Right); }
            Synchronize();
            Refresh(b, 121);
            Refresh(a, 121);
            Check(b, a);
            Check(a, b);
        }
        finally { current = previous; }
    }
}
