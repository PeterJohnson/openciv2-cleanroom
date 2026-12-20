using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class DiplomaticFavors
{
    public sealed partial class Operation : IDisposable
    {
        private readonly DiplomaticFavors parent;
        private readonly int a, b;
        private readonly MapPoint focus;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private FavorPhase phase;
        private IEnumerator<bool>? declaration;
        private int iteration;
        private int? target;
        private DiplomaticTechnology.Operation? exchange;
        private ResearchGrants.Operation? grant;
        private bool disposed, faulted, advancing;
        private GameState World => parent.World;
        private DiplomacyWorkspace E => parent.E;
        private string Round => call + "/round-" + iteration;
        public bool Completed => phase == FavorPhase.Completed;
        public DiplomaticFavorDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(DiplomaticFavors parent, int a, int b, MapPoint focus, string call, DiplomaticFavorState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.a = a;
            this.b = b;
            this.focus = focus;
            this.call = call;
            if (saved is not null)
            { RestoreSaved(saved); }
        }
        internal void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public DiplomaticFavorDecision? Resume(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or advancing favor cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(World);
                if (Pending is not null && reply is null)
                { return Pending; }
                if (Pending is null)
                { reply = null; }
                var previous = Pending;
                Pending = null;
                advancing = true;
                return Pending = Advance(reply, previous);
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private DiplomaticFavorDecision? Advance(ResearchReply? reply, DiplomaticFavorDecision? previous)
        {
            while (!Completed)
            {
                if (declaration != null)
                {
                    if (declaration.MoveNext())
                    { return null; }
                    declaration.Dispose();
                    declaration = null;
                    Complete();
                    break;
                }
                switch (phase)
                {
                    case FavorPhase.Initial:
                        phase = FavorPhase.Menu;
                        return new DiplomaticFavorDecision.Menu(a, parent.Party(b));
                    case FavorPhase.Menu:
                        int choice = reply!.Value.Selected;
                        reply = null;
                        if (choice == 0)
                        {
                            World.Civilizations[b].DiploRequestCount = unchecked((sbyte)(World.Civilizations[b].DiploRequestCount - 1));
                            Complete();
                        }
                        else if (choice == 1)
                        {
                            exchange = parent.Technology.Begin(a, b, 0, focus, Round + "/exchange");
                            phase = FavorPhase.Exchange;
                        }
                        else if (choice == 3)
                        {
                            if ((!World.Civilizations[a].Treaties[b].Alliance && E.Attitude > 0 && !parent.Wonder(a, WonderIds.MarcoPolo) && !parent.Wonder(a, WonderIds.Magellan))
                                || E.Attitude > 25 || !parent.Knows(b, AdvanceIds.MapMaking) || !parent.Knows(a, AdvanceIds.MapMaking))
                            { parent.Notice(DiplomaticFavorNoticeKind.MapNo, a, b); }
                            else if (parent.Maps.Exchange(a, b) is { } error)
                            { failures.Add(error); }
                            Complete();
                        }
                        else if (choice == 2)
                        {
                            List<DiplomaticParty> targets = [];
                            for (int c = 1; c < EntityLimits.Civilizations; ++c)
                            { if (c != a && c != b && World.Globals.CivsAlive.Contains(c)) { targets.Add(parent.Party(c)); } }
                            phase = FavorPhase.Target;
                            return new DiplomaticFavorDecision.Target(a, new(targets));
                        }
                        else
                        { Complete(); }
                        break;
                    case FavorPhase.Exchange:
                        var exchanged = exchange!.Resume(reply);
                        reply = null;
                        if (!exchange.Completed)
                        { return exchanged is null ? null : new DiplomaticFavorDecision.Technology(exchanged); }
                        int? result = exchange.Result;
                        failures.AddRange(exchange.PresentationFailures);
                        exchange.Dispose();
                        exchange = null;
                        if (result != 0)
                        {
                            int captured = World.Civilizations[b].DiploRequestCount;
                            if (captured + 1 < parent.Stance.Patience(a, b))
                            {
                                World.Civilizations[b].DiploRequestCount = unchecked((sbyte)(World.Civilizations[b].DiploRequestCount + 1));
                                NextRound();
                                break;
                            }
                        }
                        parent.Effects.Publish();
                        Complete();
                        break;
                    case FavorPhase.Target:
                        int t = reply!.Value.Selected;
                        reply = null;
                        if (t == 0)
                        { NextRound(); break; }
                        if (t < 0 || t >= EntityLimits.Civilizations)
                        { throw new ArgumentOutOfRangeException(nameof(t)); }
                        if (!World.Civilizations[b].Treaties[t].Contact)
                        { parent.Notice(DiplomaticFavorNoticeKind.NoContact, a, b, t); Complete(); break; }
                        if (World.Civilizations[b].Treaties[t].War)
                        { parent.Notice(DiplomaticFavorNoticeKind.AtWar, a, b, t); Complete(); break; }
                        int price = parent.WarPrice(a, b, t), distrust = parent.WarDistrust(a, b, t);
                        if (distrust >= 7 && (World.Civilizations[b].Treaties[t].Alliance || World.Civilizations[b].Treaties[a].Vendetta
                            || !World.Civilizations[a].Treaties[t].War || World.Globals.PowerRank[a] > World.Globals.PowerRank[t]))
                        { parent.Notice(DiplomaticFavorNoticeKind.RefusedWar, a, b, t); Complete(); break; }
                        if (World.Civilizations[b].Treaties[t].Alliance)
                        { parent.Notice(DiplomaticFavorNoticeKind.EternalAllies, a, b, t, 4); Complete(); break; }
                        bool money = World.Civilizations[b].Gold < 1000 || World.Civilizations[b].Gold <= World.Civilizations[a].Gold
                            || E.BestTechnology is null || E.SecondTechnology is null;
                        target = t;
                        phase = FavorPhase.War;
                        return new DiplomaticFavorDecision.War(new(a, parent.Party(b), parent.Party(t), money ? price : null,
                            money ? null : parent.Advance(Required(E.BestTechnology)), money ? null : parent.Advance(Required(E.SecondTechnology))));
                    case FavorPhase.War:
                        int answer = reply!.Value.Selected;
                        reply = null;
                        if (answer == 0)
                        { Complete(); break; }
                        var offer = ((DiplomaticFavorDecision.War)previous!).Offer;
                        if (offer.Gold is { } payment)
                        {
                            if (World.Civilizations[a].Gold < payment)
                            { parent.Notice(DiplomaticFavorNoticeKind.Unaffordable, a, b, target); Complete(); break; }
                            World.Civilizations[a].Gold = unchecked(World.Civilizations[a].Gold - payment);
                            World.Civilizations[b].Gold = unchecked(World.Civilizations[b].Gold + payment);
                            Mercenary();
                        }
                        else
                        { Grant(Required(E.BestTechnology), FavorPhase.FirstGrant); }
                        break;
                    case FavorPhase.FirstGrant:
                    case FavorPhase.SecondGrant:
                        var granted = grant!.Resume(reply?.Selected);
                        reply = null;
                        if (!grant.Completed)
                        { return granted is null ? null : new DiplomaticFavorDecision.Grant(granted); }
                        failures.AddRange(grant.PresentationFailures);
                        grant.Dispose();
                        grant = null;
                        if (phase == FavorPhase.FirstGrant)
                        { Grant(Required(E.SecondTechnology), FavorPhase.SecondGrant); }
                        else
                        {
                            E.BestTechnology = E.SecondTechnology = null;
                            Mercenary();
                        }
                        break;
                }
            }
            return null;
        }
        private void NextRound() { ++iteration; phase = FavorPhase.Initial; }
        private void Complete() { target = null; phase = FavorPhase.Completed; }
        private void Grant(int advance, FavorPhase next)
        {
            grant = parent.Grants.Begin(b, advance, a, false, Round + GrantSuffix(next));
            phase = next;
        }
        private void Mercenary() => declaration = parent.Mercenary(this, a, b, target!.Value, Round);
        private void DisposeChildren() { declaration?.Dispose(); exchange?.Dispose(); grant?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
