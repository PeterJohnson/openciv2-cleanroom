using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Units;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    void INetworkMovement.DrawArea(MapPoint point) =>
        inbox.Send(255, Messages.EncodeArguments(117, [point.X, point.Y, 0, 0, 0, 0], [], 0));

    bool INetworkMovement.Meet(int first, int second) => Parley.Meet(first, second);

    private readonly ParleyTransfers transfers;
    private readonly Queue<ParleyOffer> offers = new();
    private IEnumerator<IContinuation?>? offerSteps;
    private IContinuation? offerChild;
    private OperationStep? offerPrompt;
    private PeerTransport.Flush? offerFlush;
    private bool ExecutingOffer => offerSteps != null || offers.Count != 0;

    private void ExecuteOffer(ParleyOffer offer)
    {
        offers.Enqueue(offer);
        PollOffers();
    }

    private void PollOffers()
    {
        if (!ExecutingOffer || offerPrompt != null || offerFlush != null && offerFlush.Poll(milliseconds()) == null)
        { return; }
        offerFlush?.Dispose();
        offerFlush = null;
        var previous = current;
        current = runtime.NetworkContext();
        try
        { ResumeOffer(current, new()); }
        finally { current = previous; }
    }

    private OperationStep? ResumeOffer(OperationContext context, OperationInput input)
    {
        // A network callback can run before a player command exists. Present its retained
        // decision on the next session segment, without re-entering the child.
        if (offerPrompt != null && input.Kind == OperationInputKind.Begin)
        { return offerPrompt; }
        offerPrompt = null;
        while (ExecutingOffer)
        {
            offerSteps ??= OfferSteps(offers.Dequeue()).GetEnumerator();
            if (offerChild == null)
            {
                if (!offerSteps.MoveNext())
                {
                    offerSteps.Dispose();
                    offerSteps = null;
                    continue;
                }
                offerChild = offerSteps.Current;
                if (offerChild == null)
                {
                    offerFlush = inbox.BeginFlush(milliseconds(), 5000);
                    return null;
                }
            }
            var step = offerChild.Resume(context, input);
            if (step.Status == CommandStatus.AwaitingInteraction)
            { return offerPrompt = step; }
            if (step.Status == CommandStatus.Pending && step.ReadyToContinue)
            { input = new(OperationInputKind.Proceed); continue; }
            offerChild.Dispose();
            offerChild = null;
            if (step.Status != CommandStatus.Completed)
            { RequestStop(); return step; }
            input = new();
        }
        return null;
    }

    private IEnumerable<IContinuation?> OfferSteps(ParleyOffer offer)
    {
        int a = offer.Proposer, b = offer.Counterpart;
        void Refresh(int civilization, uint kind)
        {
            if (civilization == Local)
            { runtime.Publish(); }
            else
            { inbox.Header(checked((ushort)lobby.Players[lobby.Mappings[civilization]].Connection), kind); }
        }
        var life = Gameplay.Lifecycle;
        IEnumerable<IContinuation?> Give(int from, int to, OfferItem item)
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
                case OfferKind.Units:
                    foreach (int companion in transfers.Units(to, item.Words))
                    {
                        yield return new CivilizationEliminationOperation(life.Elimination.BeginEraseCargo(life.Loss, companion, Call + "/offer/cargo", life.Incidents), recipient, presentation.Intelligence);
                    }
                    Synchronize();
                    yield return null;
                    break;
                case OfferKind.Cities:
                    foreach (var id in item.Words.Where((_, i) => i % 2 == 0))
                    {
                        yield return new DiplomaticCitiesOperation(Gameplay.Combat.Cession.Begin(new([new(unchecked((uint)id))]), to, Call + "/offer/city"), recipient, presentation.Intelligence);

                    }
                    break;
                case OfferKind.Advances:
                    foreach (int id in item.Words)
                    {
                        if (!CivilizationKnowledge.KnowsAdvance(World.Civilizations, from, id) ||
                            CivilizationKnowledge.KnowsAdvance(World.Civilizations, to, id))
                        { continue; }
                        yield return new ResearchGrantOperation(Gameplay.Research.Grants.Begin(to, id, 0, true, Call + "/offer/advance"), recipient, presentation.Intelligence);
                    }
                    break;
            }
        }
        if (offer.Mode == OfferMode.Barter)
        {
            foreach (var step in Give(a, b, offer.Left!))
            { yield return step; }
        }
        if (offer.Mode == OfferMode.ExchangeMaps)
        {
            foreach (var step in Give(b, a, offer.Right))
            { yield return step; }
        }
        bool reverse = offer.Mode is OfferMode.Demand or OfferMode.Barter;
        foreach (var step in Give(reverse ? b : a, reverse ? a : b, offer.Right))
        { yield return step; }
        if (offer.Mode == OfferMode.JointWar)
        {
            foreach (var step in Give(b, a, offer.Right))
            { yield return step; }
        }
        Synchronize();
        Refresh(b, 121);
        Refresh(a, 121);
        foreach (int civilization in new[] { b, a })
        {
            if (World.UnitTotals[civilization] == 0 && World.Civilizations[civilization].CityCount == 0)
            {
                yield return new CivilizationEliminationOperation(life.Elimination.Begin(civilization, civilization == b ? a : b, Call + "/offer/elimination", life.Incidents), recipient, presentation.Intelligence);
                Synchronize();
            }
        }
    }
}
