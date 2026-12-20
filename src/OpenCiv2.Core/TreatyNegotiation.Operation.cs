using OpenCiv2.Base.Randomness;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class TreatyNegotiation
{
    public sealed partial class Operation : IDisposable
    {
        private readonly TreatyNegotiation parent;
        private readonly int a, b;
        private readonly bool alliance;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private TreatyNegotiationPhase phase;
        private AllianceReasons allianceReasons;
        private PeaceReasons peaceReasons;
        private IEnumerator<bool>? declaration;
        private bool willing, paid, disposed, faulted, advancing;
        private ResearchGrants.Operation? grant;
        private GameState World => parent.World;
        private DiplomacyWorkspace E => parent.E;
        private bool Dangerous => alliance ? allianceReasons.HasFlag(AllianceReasons.DangerousEnemy) : peaceReasons.HasFlag(PeaceReasons.DangerousEnemy);
        private bool Allied => alliance ? allianceReasons.HasFlag(AllianceReasons.ExistingAlliedTarget) : peaceReasons.HasFlag(PeaceReasons.ExistingAlliedTarget);
        public bool Completed => phase == TreatyNegotiationPhase.Completed;
        public bool EndsAudience { get; private set; }
        public TreatyNegotiationDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(TreatyNegotiation parent, int a, int b, bool alliance, string call, TreatyNegotiationState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.a = a;
            this.b = b;
            this.alliance = alliance;
            this.call = call;
            if (saved is not null)
            { RestoreSaved(saved); }
        }
        private void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public TreatyNegotiationDecision? Resume(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or advancing treaty negotiation cannot resume"); }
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
            catch { faulted = true; declaration?.Dispose(); grant?.Dispose(); throw; }
            finally { advancing = false; }
        }
        private TreatyNegotiationDecision? Advance(ResearchReply? reply, TreatyNegotiationDecision? previous)
        {
            while (!Completed)
            {
                switch (phase)
                {
                    case TreatyNegotiationPhase.Initial:
                        willing = alliance ? parent.Stance.AllianceWilling(a, b, ref allianceReasons)
                            : (peaceReasons = parent.PeaceWillingness(a, b)) != PeaceReasons.None;
                        if (!willing)
                        { parent.Refuse(a, b, alliance); Complete(); break; }
                        if (parent.WantsPayment(a, b, alliance) && ((!Dangerous && !Allied) || alliance && E.DeclareWar) && E.BestTechnology is > 0)
                        {
                            int variant = parent.Random.SecondaryRange(new ChoiceKey("V05.treaty-secret", call), 0, 1);
                            phase = TreatyNegotiationPhase.Technology;
                            return new TreatyNegotiationDecision.Technology(a, parent.Party(b), alliance, parent.Advance(Required(E.BestTechnology)), variant);
                        }
                        phase = TreatyNegotiationPhase.GoldOffer;
                        break;
                    case TreatyNegotiationPhase.Technology:
                        if (reply!.Value.Selected == 0)
                        { Reject(); phase = TreatyNegotiationPhase.GoldOffer; }
                        else
                        {
                            paid = true;
                            grant = parent.Grants.Begin(b, Required(E.BestTechnology), a, false, call + "/technology");
                            phase = TreatyNegotiationPhase.Grant;
                        }
                        reply = null;
                        break;
                    case TreatyNegotiationPhase.Grant:
                        var granted = grant!.Resume(reply?.Selected);
                        reply = null;
                        if (!grant.Completed)
                        { return granted is null ? null : new TreatyNegotiationDecision.Grant(granted); }
                        failures.AddRange(grant.PresentationFailures);
                        grant.Dispose();
                        grant = null;
                        int benefit = unchecked(2 * AdvanceValuation.Value(World, parent.Rules, b, Required(E.BestTechnology)));
                        DiplomaticAttitudes.Adjust(World, b, a, unchecked(-benefit));
                        E.BestTechnology = E.SecondTechnology;
                        E.SecondTechnology = null;
                        phase = TreatyNegotiationPhase.GoldOffer;
                        break;
                    case TreatyNegotiationPhase.GoldOffer:
                        if (parent.WantsPayment(a, b, alliance) && (alliance ? !Dangerous || E.DeclareWar : !Allied) && willing && !paid)
                        {
                            int price = parent.GoldPrice(a, b, alliance);
                            if (price > 0)
                            {
                                int variant = parent.Random.SecondaryRange(new ChoiceKey("V05.treaty-gold", call), 0, 1);
                                phase = TreatyNegotiationPhase.Gold;
                                return new TreatyNegotiationDecision.Gold(a, parent.Party(b), alliance, price, variant);
                            }
                        }
                        phase = TreatyNegotiationPhase.SolidarityOffer;
                        break;
                    case TreatyNegotiationPhase.Gold:
                        if (reply!.Value.Selected == 0)
                        { Reject(); }
                        else
                        {
                            int price = ((TreatyNegotiationDecision.Gold)previous!).Price;
                            World.Civilizations[a].Gold = unchecked(World.Civilizations[a].Gold - price);
                            World.Civilizations[b].Gold = unchecked(World.Civilizations[b].Gold + price);
                            paid = true;
                            DiplomaticAttitudes.Adjust(World, b, a, unchecked(-DiplomaticGifts.GoldValue(price)));
                            Present(parent.Effects.RefreshStatus);
                        }
                        reply = null;
                        phase = TreatyNegotiationPhase.SolidarityOffer;
                        break;
                    case TreatyNegotiationPhase.SolidarityOffer:
                        if (!willing)
                        { parent.Notice(TreatyNegotiationNoticeKind.NoPatience, a, b, alliance); Complete(); break; }
                        if (E.WarTarget is > 0 and var target)
                        {
                            phase = TreatyNegotiationPhase.Solidarity;
                            return new TreatyNegotiationDecision.Solidarity(a, parent.Party(b), alliance, parent.Party(target));
                        }
                        phase = TreatyNegotiationPhase.Agreement;
                        break;
                    case TreatyNegotiationPhase.Solidarity:
                        if (declaration == null && reply!.Value.Selected == 0)
                        {
                            bool abandon = alliance ? allianceReasons != AllianceReasons.None || parent.Rank(a) == 7 || parent.Distrust(a, b) > 2 || E.DeclareWar
                                : Dangerous || Allied || parent.Rank(a) == 7 || parent.Distrust(a, b) > 3;
                            if (abandon)
                            {
                                parent.Request(b);
                                parent.Notice(paid ? TreatyNegotiationNoticeKind.ThanksAnyway : TreatyNegotiationNoticeKind.Goodbye, a, b, alliance);
                                EndsAudience = !paid;
                                Complete();
                                break;
                            }
                        }
                        else
                        {
                            declaration ??= parent.War.DeclareSteps(a, Required(E.WarTarget), b).GetEnumerator();
                            if (declaration.MoveNext())
                            { return null; }
                            declaration.Dispose();
                            declaration = null;
                            if (alliance)
                            {
                                if (allianceReasons.HasFlag(AllianceReasons.NewCommonTarget))
                                {
                                    DiplomaticRelations.Set(World, b, Required(E.WarTarget), new() { Contact = true, War = true });
                                    DiplomaticRelations.Set(World, a, Required(E.WarTarget), new() { Contact = true });
                                }
                                World.Civilizations[b].Treaties[Required(E.WarTarget)].Aggressor = true;
                                World.Civilizations[b].Treaties[Required(E.WarTarget)].ExtendedAggressor = true;
                            }
                            E.WarTarget = null;
                        }
                        reply = null;
                        phase = TreatyNegotiationPhase.Agreement;
                        break;
                    case TreatyNegotiationPhase.Agreement:
                        if (alliance)
                        { parent.Treaties.FormAlliance(a, b, call + "/alliance"); }
                        else
                        { parent.Treaties.SignPeace(a, b, call + "/peace"); }
                        Complete();
                        break;
                    default:
                        throw new InvalidOperationException("Unknown treaty negotiation phase");
                }
            }
            return null;
        }
        private void Reject()
        {
            if (alliance)
            { willing = false; }
            else
            { peaceReasons &= PeaceReasons.Wonder; willing = peaceReasons != PeaceReasons.None; }
        }
        private void Complete() => phase = TreatyNegotiationPhase.Completed;
        public void Dispose() { disposed = true; declaration?.Dispose(); grant?.Dispose(); }
    }
}
