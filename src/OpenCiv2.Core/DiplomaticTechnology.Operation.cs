using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class DiplomaticTechnology
{
    /// <summary>V05 §3 ordered sale/exchange with a captured alliance, per-round survey
    /// and benefit, prepared offers and actual reception/grant/capture children.</summary>
    public sealed partial class Operation : IDisposable
    {
        private readonly DiplomaticTechnology parent;
        private readonly int actor, other, mode;
        private readonly MapPoint focus;
        private readonly string call;
        private readonly bool selectionOnly, directSale;
        private readonly List<Exception> failures = [];
        private TechnologyPhase phase;
        private TechnologyGrantPurpose purpose;
        private TechnologySaleReason saleReason;
        private bool allied, faulted, disposed, advancing;
        private int iteration, benefit;
        private TechnologySurvey? survey;
        private EmissaryReception.Operation? reception;
        private ResearchGrants.Operation? grant;
        private CapturedTechnology.Operation? take;
        private Operation? sale;
        private GameState World => parent.World;
        private DiplomacyWorkspace E => parent.E;
        private string Round => call + "/round-" + iteration;
        public bool Completed => phase == TechnologyPhase.Completed;
        public int? Result { get; private set; }
        public TechnologyNegotiationDecision? Pending { get; private set; }
        // An embedded sale is the same public exchange operation. Its status-refresh
        // failures remain observable while its grant is pending, as before extraction.
        public IReadOnlyList<Exception> PresentationFailures => sale is null ? failures.AsReadOnly()
            : failures.Concat(sale.PresentationFailures).ToArray();
        internal Operation(DiplomaticTechnology parent, int actor, int other, int mode, MapPoint focus,
            string call, bool selectionOnly, bool sale, DiplomaticTechnologyState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.actor = actor;
            this.other = other;
            this.mode = mode;
            this.focus = focus;
            this.call = call;
            this.selectionOnly = selectionOnly;
            directSale = sale;
            if (saved is not null)
            {
                RestoreSaved(saved);
            }
        }
        private void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public TechnologyNegotiationDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("A failed or advancing diplomatic exchange cannot resume");
            }

            if (Completed)
            {
                return null;
            }

            try
            {
                MapKnowledge.RequireLocal(World);
                if (Pending is not null && answer is null)
                {
                    return Pending;
                }

                if (Pending is null)
                {
                    answer = null;
                }

                var previous = Pending;
                Pending = null;
                advancing = true;
                return Pending = Advance(answer, previous);
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private TechnologyNegotiationDecision? Advance(ResearchReply? answer, TechnologyNegotiationDecision? previous)
        {
            while (!Completed)
            {
                switch (phase)
                {
                    case TechnologyPhase.Initial:
                        if (directSale)
                        {
                            Result = 0;
                            if (parent.SaleOffer(actor, other, mode) is not { } offer)
                            { Complete(); break; }
                            phase = TechnologyPhase.SaleReply;
                            return new TechnologyNegotiationDecision.Sale(offer);
                        }
                        allied = World.Civilizations[other].Treaties[actor].Alliance;
                        phase = TechnologyPhase.Survey;
                        break;
                    case TechnologyPhase.Survey:
                        PrepareRound();
                        break;
                    case TechnologyPhase.Emissary:
                        var received = reception!.Resume(answer?.Selected);
                        answer = null;
                        if (received is not null)
                        {
                            return new TechnologyNegotiationDecision.Emissary(received);
                        }

                        if (reception.Accepted is null)
                        {
                            break;
                        }

                        bool accepted = reception.Accepted.Value;
                        failures.AddRange(reception.PresentationFailures);
                        reception.Dispose();
                        reception = null;
                        if (!accepted)
                        { Complete(); break; }
                        phase = TechnologyPhase.ExchangeReply;
                        return new TechnologyNegotiationDecision.Exchange(new(actor, parent.Party(other), parent.Technology(Required(E.WantedTechnology)),
                            parent.Technology(Required(E.BestTechnology)), E.SecondTechnology is { } second && second != E.BestTechnology ? parent.Technology(second) : null,
                            mode == 0 && !E.Aggressive && parent.Category < 5));
                    case TechnologyPhase.ExchangeReply:
                        ExchangeReply(answer!.Value.Selected);
                        answer = null;
                        break;
                    case TechnologyPhase.SaleReply:
                        if (answer!.Value.Selected != 1)
                        { Complete(1); break; }
                        int price = ((TechnologyNegotiationDecision.Sale)previous!).Offer.Price;
                        World.Civilizations[actor].Gold = unchecked(World.Civilizations[actor].Gold - price);
                        Present(parent.Effects.RefreshStatus);
                        Give(TechnologyGrantPurpose.Sale, actor, Required(E.WantedTechnology), other, call + "/grant");
                        answer = null;
                        previous = null;
                        break;
                    case TechnologyPhase.SaleChild:
                        var offered = sale!.Resume(answer);
                        answer = null;
                        if (!sale.Completed)
                        {
                            return offered;
                        }

                        failures.AddRange(sale.PresentationFailures);
                        int? shown = sale.Result;
                        sale.Dispose();
                        sale = null;
                        if (shown == 1)
                        {
                            Complete(mode);
                        }
                        else
                        {
                            if (mode == 0)
                            {
                                parent.Notice(saleReason switch
                                {
                                    TechnologySaleReason.Medium => TechnologyNegotiationNoticeKind.RefusedMedium,
                                    TechnologySaleReason.NotNow => TechnologyNegotiationNoticeKind.NotNow,
                                    _ => TechnologyNegotiationNoticeKind.Unavailable
                                }, actor, other, mode, saleReason == TechnologySaleReason.Medium ? 3 : 0);
                            }

                            Complete();
                        }
                        break;
                    case TechnologyPhase.Grant:
                        var granted = grant!.Resume(answer?.Selected);
                        answer = null;
                        if (!grant.Completed)
                        {
                            return granted is null ? null : new TechnologyNegotiationDecision.Grant(granted);
                        }

                        failures.AddRange(grant.PresentationFailures);
                        grant.Dispose();
                        grant = null;
                        var completedPurpose = purpose;
                        purpose = TechnologyGrantPurpose.None;
                        if (completedPurpose == TechnologyGrantPurpose.Sale)
                        {
                            Complete(1);
                        }
                        else if (completedPurpose == TechnologyGrantPurpose.Gift)
                        {
                            E.WantedTechnology = null;
                            if (mode < 2)
                            {
                                World.Civilizations[other].DiploRequestCount = unchecked((sbyte)(World.Civilizations[other].DiploRequestCount + 2));
                            }

                            Complete(mode < 2 ? 0 : 1);
                        }
                        else
                        { take = parent.Captured.Begin(actor, other, Round + "/take"); phase = TechnologyPhase.Take; }
                        break;
                    case TechnologyPhase.Take:
                        var captured = take!.Resume(answer);
                        answer = null;
                        if (!take.Finished)
                        {
                            return captured is null ? null : new TechnologyNegotiationDecision.Captured(captured);
                        }

                        failures.AddRange(take.PresentationFailures);
                        take.Dispose();
                        take = null;
                        E.BestTechnology = E.SecondTechnology;
                        E.SecondTechnology = null;
                        DiplomaticAttitudes.Adjust(World, other, actor, unchecked(-benefit));
                        World.Civilizations[actor].Flags.TradedTechnology = World.Civilizations[other].Flags.TradedTechnology = true;
                        E.Aggressive = false;
                        if (mode == 0)
                        {
                            Complete(1);
                        }
                        else
                        { iteration = unchecked(iteration + 1); benefit = 0; phase = TechnologyPhase.Survey; }
                        break;
                }
            }
            return null;
        }
        private void Complete(int result = 0) { Result = result; saleReason = TechnologySaleReason.None; phase = TechnologyPhase.Completed; }
        private void Sell(TechnologySaleReason reason)
        {
            saleReason = reason;
            sale = parent.BeginSale(actor, other, mode, Round + "/sale");
            phase = TechnologyPhase.SaleChild;
        }
        private void Give(TechnologyGrantPurpose why, int receiver, int advance, int source, string childCall)
        {
            purpose = why;
            grant = parent.Grants.Begin(receiver, advance, source, false, childCall);
            phase = TechnologyPhase.Grant;
        }
        private void PrepareRound()
        {
            survey = parent.Survey(actor, other);
            Result = 0;
            if (selectionOnly)
            { Complete(); return; }
            var relation = World.Civilizations[other].Treaties[actor];
            if (!allied && (relation.Vendetta || World.Civilizations[actor].Treaties[other].SneakAttack
                || E.CapturedCities != 0 || relation.Fighting || E.Aggressive && survey.OtherKnown > 5 || parent.Category > 5))
            {
                if (mode == 0)
                {
                    bool medium = parent.Random.SecondaryRange(new ChoiceKey("V05.exchange-refusal", Round), 0, 2) == 0;
                    parent.Notice(medium ? TechnologyNegotiationNoticeKind.RefusedMedium : TechnologyNegotiationNoticeKind.RefusedMad,
                        actor, other, mode, medium ? 3 : 4);
                }
                Complete();
                return;
            }
            if (survey.BlockingWonder is { } blocked && World.Globals.Difficulty > Difficulty.King)
            {
                if (mode == 0)
                {
                    parent.Notice(TechnologyNegotiationNoticeKind.WonderBlocked, actor, other, mode, wonder: blocked);
                }

                Complete();
                return;
            }
            if (survey.ActorKnown < survey.OtherKnown)
            {
                if (mode == 1)
                { Complete(); return; }
                if (parent.Category > 5 - (relation.Peace ? 0 : 1) && !allied)
                { Sell(TechnologySaleReason.Medium); return; }
            }
            if (World.Globals.PowerRank[actor] == 7 && World.Civilizations[actor].CityCount > 4 && !allied
                && parent.Category > (World.Globals.Turn < 201 ? 4 : 3) - (relation.Peace ? 0 : 1)
                && !parent.MilitaryPrerequisite(E.BestTechnology))
            {
                if (mode != 1)
                {
                    Sell(TechnologySaleReason.NotNow);
                }
                else
                {
                    Complete();
                }

                return;
            }
            if (E.BestTechnology is null && E.WantedTechnology is not null && World.Civilizations[other].Treaties[actor].Alliance
                && World.Civilizations[actor].NumAdvances + 6 - parent.Rules.Leaders[World.Civilizations[other].Tribe].Civilize
                    - Arithmetic.ClampAB(World.Civilizations[other].NumAdvances / 12, 0, 5) < World.Civilizations[other].NumAdvances
                && (World.Civilizations[other].DiploRequestCount < 2 || mode == 3))
            {
                parent.Notice(TechnologyNegotiationNoticeKind.Gift, actor, other, mode, 3, E.WantedTechnology);
                Give(TechnologyGrantPurpose.Gift, actor, Required(E.WantedTechnology), other, Round + "/gift");
                return;
            }
            if (E.WantedTechnology is null || E.BestTechnology is null)
            {
                if (mode != 1)
                {
                    Sell(TechnologySaleReason.Unavailable);
                }
                else
                {
                    Complete();
                }

                return;
            }
            if (mode > 1)
            { Complete(); return; }
            reception = parent.Emissaries.Begin(actor, other, focus, Round + "/emissary");
            phase = TechnologyPhase.Emissary;
        }
        private void ExchangeReply(int reply)
        {
            if (reply == 0)
            { Complete(); return; }
            benefit = unchecked(2 * survey!.BestScore);
            if (reply == 2)
            {
                if (parent.Knows(other, Required(E.SecondTechnology)) || BuildingQueries.HasWonder(World, parent.Rules.Definitions, other, WonderIds.MarcoPolo)
                    || World.Globals.PowerRank[actor] == 7 && World.Civilizations[actor].CityCount > 4
                    || survey.SecondScore < survey.BestScore && (survey.ActorKnown < survey.OtherKnown || parent.Category > 4))
                {
                    parent.Notice(TechnologyNegotiationNoticeKind.Petty, actor, other, mode, 3);
                    World.Civilizations[other].DiploRequestCount = unchecked((sbyte)(World.Civilizations[other].DiploRequestCount + 1));
                    Complete();
                    return;
                }
                (E.BestTechnology, E.SecondTechnology) = (E.SecondTechnology, E.BestTechnology);
                benefit = survey.SecondScore;
            }
            Give(TechnologyGrantPurpose.Exchange, other, Required(E.BestTechnology), actor, Round + "/give");
        }
        private void DisposeChildren() { reception?.Dispose(); grant?.Dispose(); take?.Dispose(); sale?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
