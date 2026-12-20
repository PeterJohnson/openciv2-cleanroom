using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class DiplomaticAudience
{
    /// <summary>V05 §6 ordered audience cursor. Offers retain their presentation while reply
    /// effects read the specified live workspace; actual children own their nested choices.</summary>
    public sealed partial class Operation : IDisposable
    {
        private readonly DiplomaticAudience parent;
        private readonly int a, b;
        private readonly bool player;
        private readonly MapPoint focus;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private ScenarioPermissionActions.Operation? permission;
        private EmissaryReception.Operation? emissary;
        private DiplomaticTechnology.Operation? exchange;
        private ResearchGrants.Operation? grant;
        private OpeningTreaties.Operation? opening;
        private DiplomaticConversation.Operation? conversation;
        private AudiencePhase phase, resumePhase;
        private IEnumerator<bool>? dismissal;
        private IEnumerator<bool>? declaration;
        private bool disposed, faulted, advancing;
        internal bool DeclaredWar, Paid, Propose, Hostile, TechGap, NoContact, EmissarySent, Ended, Stop, Accepted;
        public bool Completed => phase == AudiencePhase.Completed;
        public bool ScenarioDenied { get; private set; }
        public DiplomaticAudienceDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        private GameState World => parent.World;
        private DiplomacyWorkspace E => parent.E;
        internal Operation(DiplomaticAudience parent, int a, int b, bool player, MapPoint focus, string call,
            DiplomaticAudienceState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.a = a;
            this.b = b;
            this.player = player;
            this.focus = focus;
            this.call = call;
            if (saved is not null)
            {
                RestoreSaved(saved);
            }
        }
        private void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public DiplomaticAudienceDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or advancing audience cannot resume"); }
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

                Pending = null;
                advancing = true;
                return Pending = Advance(answer);
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private DiplomaticAudienceDecision? Advance(ResearchReply? answer)
        {
            while (!Completed)
            {
                switch (phase)
                {
                    case AudiencePhase.Initial:
                        E.AiMeetingActive = true;
                        phase = AudiencePhase.Setup;
                        if (World.Events.Loaded)
                        {
                            if (parent.retainedEvents is not null)
                            { permission = parent.retainedEvents.BeginNegotiation(a, b, call + "/permission"); phase = AudiencePhase.Permission; }
                            else if (!parent.AllowNegotiation(a, b))
                            {
                                DenyScenario();
                            }
                        }
                        break;
                    case AudiencePhase.Permission:
                        var permitted = permission!.Resume(answer);
                        answer = null;
                        if (permission.Allowed is null)
                        {
                            return permitted is null ? null : new DiplomaticAudienceDecision.Scenario(permitted);
                        }

                        failures.AddRange(permission.PresentationFailures);
                        bool allowed = permission.Allowed.Value;
                        permission.Dispose();
                        permission = null;
                        if (allowed)
                        {
                            phase = AudiencePhase.Setup;
                        }
                        else
                        {
                            DenyScenario();
                        }

                        break;
                    case AudiencePhase.Setup:
                        Initialize();
                        if (Stop)
                        {
                            phase = AudiencePhase.Treaties;
                        }
                        else
                        {
                            Ask(AudiencePhase.AfterOpeningEmissary);
                        }

                        break;
                    case AudiencePhase.Emissary:
                        var received = emissary!.Resume(answer?.Selected);
                        answer = null;
                        if (received is not null)
                        {
                            return new DiplomaticAudienceDecision.Emissary(received);
                        }

                        if (emissary.Accepted is null)
                        {
                            break;
                        }

                        Accepted = emissary.Accepted.Value;
                        failures.AddRange(emissary.PresentationFailures);
                        emissary.Dispose();
                        emissary = null;
                        phase = resumePhase;
                        resumePhase = AudiencePhase.Initial;
                        break;
                    case AudiencePhase.AfterOpeningEmissary:
                        DiplomaticRelations.Set(World, a, b, new() { MetThisTurn = true });
                        EmissarySent = true;
                        Hostile = parent.Relation(b, a).CityCaptured;
                        DiplomaticRelations.Clear(World, a, b, new() { CityCaptured = true });
                        if (parent.Historical && (a == 3 && b is 6 or 1 || b == 3 && a is 6 or 1))
                        {
                            E.WarTarget = 0;
                            E.BestTechnology = null;
                            Hostile = false;
                            if (a == 6 || b == 6)
                            {
                                E.Demand = 0;
                            }
                        }
                        exchange = parent.Technology.Begin(a, b, 1, focus, call + "/exchange");
                        phase = AudiencePhase.Exchange;
                        break;
                    case AudiencePhase.Exchange:
                        var traded = exchange!.Resume(answer);
                        answer = null;
                        if (!exchange.Completed)
                        {
                            return traded is null ? null : new DiplomaticAudienceDecision.Technology(traded);
                        }

                        failures.AddRange(exchange.PresentationFailures);
                        exchange.Dispose();
                        exchange = null;
                        if (!E.Aggressive && !player && (parent.Relation(b, a).Ceasefire || parent.Relation(b, a).Peace) && E.Fear > 2)
                        { Stop = true; phase = AudiencePhase.Treaties; }
                        else
                        {
                            if (E.WarTarget is > 0 and < EntityLimits.Civilizations and var target && !World.Globals.CivsAlive.Contains(target))
                            {
                                E.WarTarget = null;
                            }

                            if (parent.Relation(b, a).Alliance && E.RaceThreat && E.OutranksTarget)
                            {
                                E.WarTarget = null;
                            }

                            phase = AudiencePhase.WarRequest;
                        }
                        break;
                    case AudiencePhase.WarRequest:
                        if (E.WarTarget is > 0 && (E.RequestMode != 0 || parent.Relation(b, a).Alliance))
                        {
                            Ask(AudiencePhase.WarOffer);
                        }
                        else
                        {
                            phase = AudiencePhase.AllianceRequests;
                        }

                        break;
                    case AudiencePhase.WarOffer:
                        if (!Accepted)
                        { phase = AudiencePhase.AllianceRequests; break; }
                        int targetCiv = Required(E.WarTarget);
                        var relation = parent.Relation(a, targetCiv);
                        phase = AudiencePhase.WarReply;
                        return parent.Offer(AudienceOfferKind.JoinWar, a, b, relation.Alliance ? 0 : relation.Peace ? 1 : 2, target: targetCiv);
                    case AudiencePhase.WarReply:
                        int warAnswer = declaration == null ? answer!.Value.Selected : 1;
                        if (warAnswer != 0)
                        {
                            declaration ??= parent.War.DeclareSteps(a, Required(E.WarTarget), b).GetEnumerator();
                            if (declaration.MoveNext())
                            { return null; }
                            declaration.Dispose();
                            declaration = null;
                        }
                        WarReply(warAnswer);
                        answer = null;
                        phase = AudiencePhase.AllianceRequests;
                        break;
                    case AudiencePhase.AllianceRequests:
                        PrepareRequests();
                        phase = AudiencePhase.TributeRequest;
                        break;
                    case AudiencePhase.TributeRequest:
                        if (E.Demand > 0 && (E.RequestMode == 2 || Propose) && E.Demand <= World.Civilizations[a].Gold)
                        {
                            Ask(AudiencePhase.TributeOffer);
                        }
                        else
                        {
                            phase = AudiencePhase.TechnologyRequest;
                        }

                        break;
                    case AudiencePhase.TributeOffer:
                        if (!Accepted)
                        { phase = AudiencePhase.TechnologyRequest; break; }
                        phase = AudiencePhase.TributeReply;
                        return TributeOffer();
                    case AudiencePhase.TributeReply:
                        TributeReply(answer!.Value.Selected);
                        answer = null;
                        E.Demand = 999;
                        phase = AudiencePhase.TechnologyRequest;
                        break;
                    case AudiencePhase.TechnologyRequest:
                        if (parent.Relation(b, a).Alliance && parent.Category > 3)
                        {
                            Propose = true;
                        }

                        if ((E.RequestMode != 0 || Propose) && E.BestTechnology is >= 0 && E.Demand != 999)
                        {
                            Ask(AudiencePhase.TechnologyOffer);
                        }
                        else
                        {
                            phase = AudiencePhase.Threats;
                        }

                        break;
                    case AudiencePhase.TechnologyOffer:
                        if (!Accepted)
                        { phase = AudiencePhase.Threats; break; }
                        int variant = parent.Random.SecondaryRange(new ChoiceKey("V05.audience-technology", call), 0, 2);
                        if (variant < 2 && TechGap)
                        {
                            variant = 8;
                        }

                        if (parent.Relation(b, a).Alliance)
                        {
                            variant = 9;
                        }

                        phase = AudiencePhase.TechnologyReply;
                        return parent.Offer(AudienceOfferKind.Technology, a, b, variant, E.BestTechnology);
                    case AudiencePhase.TechnologyReply:
                        if (answer!.Value.Selected == 1)
                        {
                            Give(AudiencePhase.AfterTechnologyGrant);
                        }
                        else
                        {
                            if (parent.Relation(b, a).Alliance)
                            { DiplomaticAttitudes.Adjust(World, b, a, unchecked(parent.Distrust(a, b) + 2)); parent.Request(b, 1); }
                            E.Demand = 999;
                            phase = AudiencePhase.Threats;
                        }
                        answer = null;
                        break;
                    case AudiencePhase.Grant:
                        var granted = grant!.Resume(answer?.Selected);
                        answer = null;
                        if (!grant.Completed)
                        {
                            return granted is null ? null : new DiplomaticAudienceDecision.Grant(granted);
                        }

                        failures.AddRange(grant.PresentationFailures);
                        grant.Dispose();
                        grant = null;
                        phase = resumePhase;
                        resumePhase = AudiencePhase.Initial;
                        break;
                    case AudiencePhase.AfterTechnologyGrant:
                        parent.ValueGift(a, b);
                        E.BestTechnology = E.SecondTechnology;
                        E.SecondTechnology = null;
                        if (E.NearbyUnits == 0 || !E.Aggressive || E.BestTechnology is null)
                        { Paid = true; phase = AudiencePhase.TechnologyPaid; break; }
                        phase = AudiencePhase.SecondTechnologyReply;
                        return parent.Offer(AudienceOfferKind.OverABarrel, a, b, advance: E.BestTechnology);
                    case AudiencePhase.SecondTechnologyReply:
                        if (answer!.Value.Selected == 1)
                        {
                            Give(AudiencePhase.AfterSecondGrant);
                        }
                        else
                        {
                            phase = AudiencePhase.TechnologyPaid;
                        }

                        answer = null;
                        break;
                    case AudiencePhase.AfterSecondGrant:
                        parent.ValueGift(a, b);
                        E.BestTechnology = null;
                        Paid = true;
                        phase = AudiencePhase.TechnologyPaid;
                        break;
                    case AudiencePhase.TechnologyPaid:
                        if (Paid)
                        {
                            E.Aggressive = false;
                            parent.RestoreCeasefire(a, b);
                            if (World.Civilizations[b].DiploRequestCount != 0)
                            {
                                parent.Request(b, -1);
                            }
                        }
                        E.Demand = 999;
                        phase = AudiencePhase.Threats;
                        break;
                    case AudiencePhase.Threats:
                        PrepareThreats();
                        break;
                    case AudiencePhase.AfterDismiss:
                        if (dismissal == null)
                        {
                            parent.Show(AudienceNoticeKind.Begone, a, b, variant: E.Demand == 999 ? 0 : 1);
                            dismissal = parent.War.CancelAllianceSteps(b, a).GetEnumerator();
                        }
                        if (dismissal.MoveNext())
                        { return null; }
                        dismissal.Dispose();
                        dismissal = null;
                        World.Civilizations[a].LastContactTurn[b] = World.Globals.Turn;
                        if (E.RaceThreat && World.Globals.Difficulty > Difficulty.King)
                        {
                            E.DeclareWar = true;
                        }

                        Stop = true;
                        phase = AudiencePhase.Treaties;
                        break;
                    case AudiencePhase.AfterProvoke:
                        Threat(AudienceNoticeKind.Provoke, parent.Random.SecondaryRange(new ChoiceKey("V05.audience-provoke", call), 0, 2));
                        break;
                    case AudiencePhase.AfterRid:
                        Threat(AudienceNoticeKind.Rid);
                        break;
                    case AudiencePhase.AfterSuppressed:
                        if (Accepted)
                        {
                            parent.Show(parent.Wonder(a, WonderIds.GreatWall) ? AudienceNoticeKind.AccursedWall : AudienceNoticeKind.AccursedUN, a, b);
                        }

                        phase = AudiencePhase.Treaties;
                        break;
                    case AudiencePhase.Treaties:
                        OpeningTreatyResult result = new(false, false, false, false);
                        if (!Stop)
                        {
                            opening ??= parent.Treaties.Begin(a, b, focus, new(DeclaredWar, Paid, NoContact, Hostile), call + "/treaties");
                            var offered = opening.Resume(answer);
                            answer = null;
                            if (!opening.Completed)
                            {
                                return offered is null ? null : new DiplomaticAudienceDecision.Treaty(offered);
                            }

                            failures.AddRange(opening.PresentationFailures);
                            result = opening.Result!;
                            Stop = result.EndsAudience;
                            opening.Dispose();
                            opening = null;
                        }
                        var conclusion = new AudienceConclusion(result.TreatyMade, Paid, NoContact, result.Conceded, Hostile, EmissarySent, Ended);
                        conversation = Stop ? parent.Conversation.BeginCleanup(a, b, player, conclusion, call + "/conversation")
                            : parent.Conversation.Begin(a, b, player, focus, conclusion, call + "/conversation");
                        phase = AudiencePhase.Conversation;
                        break;
                    case AudiencePhase.Conversation:
                        var talked = conversation!.Resume(answer);
                        answer = null;
                        if (!conversation.Completed)
                        {
                            return talked is null ? null : new DiplomaticAudienceDecision.Conversation(talked);
                        }

                        failures.AddRange(conversation.PresentationFailures);
                        conversation.Dispose();
                        conversation = null;
                        phase = AudiencePhase.Completed;
                        break;
                }
            }
            return null;
        }
        private void DenyScenario() { E.AiMeetingActive = false; ScenarioDenied = true; phase = AudiencePhase.Completed; }
        private void Ask(AudiencePhase next)
        {
            resumePhase = next;
            phase = AudiencePhase.Emissary;
            emissary = parent.Emissaries.Begin(a, b, focus, call + EmissarySuffix(next));
        }
        private void Give(AudiencePhase next)
        {
            resumePhase = next;
            phase = AudiencePhase.Grant;
            grant = parent.Grants.Begin(b, Required(E.BestTechnology), a, false, call + GrantSuffix(next));
        }
        private void Initialize()
        {
            E.SelectedPair = (b, a);
            E.GiftsThisMeeting = 0;
            if (!player)
            {
                World.Civilizations[b].DiploRequestCount = 0;
            }

            E.InitialEvaluationDone = false;
            E.OpeningEvaluationActive = true;
            parent.Stance.Evaluate(a, b, call + "/stance");
            E.InitialEvaluationDone = true;
            E.OpeningEvaluationActive = false;
            E.HadCeasefire = parent.Relation(b, a).Ceasefire;
            NoContact = !parent.Relation(b, a).Contact;
            if (!player)
            {
                World.Civilizations[a].LastContactTurn[b] = World.Globals.Turn;
                DiplomaticRelations.Clear(World, a, b, new() { Ceasefire = true, Tribute = true });
            }
            else
            {
                if (World.Civilizations[b].DiploRequestCount < 0)
                {
                    World.Civilizations[b].DiploRequestCount = 0;
                }

                if (parent.Relation(a, b).Aggressor)
                {
                    World.Civilizations[b].DiploRequestCount = unchecked((sbyte)parent.Stance.Patience(a, b));
                }

                if (parent.Relation(a, b).Incident)
                { World.Civilizations[b].DiploRequestCount = 0; DiplomaticRelations.Clear(World, a, b, new() { WarThisTurn = true }); }
                else if (World.Globals.Difficulty > Difficulty.King && World.Civilizations[a].SpaceshipFlags.Launched
                    && World.Civilizations[b].SpaceshipFlags.Launched && World.Civilizations[a].SpaceshipArrivalYear < World.Civilizations[b].SpaceshipArrivalYear
                    && parent.Relation(b, a).War)
                {
                    DiplomaticRelations.Set(World, a, b, new() { WarThisTurn = true });
                }
            }
            E.EmissaryResponse = player ? 1 : 0;
            int requests = World.Civilizations[b].DiploRequestCount;
            if (player && (parent.Relation(b, a).WarThisTurn || requests >= parent.Stance.Patience(a, b) && parent.Relation(a, b).MetThisTurn))
            {
                bool allied = !parent.Relation(b, a).WarThisTurn && parent.Relation(b, a).Alliance;
                parent.Show(allied ? AudienceNoticeKind.OutaHereAlly : AudienceNoticeKind.OutaHere, a, b, allied ? 3 : 4);
                Ended = Stop = true;
            }
        }
        private void WarReply(int reply)
        {
            if (reply == 0)
            {
                if (!parent.Relation(b, a).Alliance)
                {
                    DiplomaticAttitudes.Adjust(World, b, a, 5);
                }
                else
                { if (E.RequestMode != 0) { DiplomaticAttitudes.Adjust(World, b, a, 20); } Propose = true; }
                parent.Request(b, 1);
            }
            else
            {
                DeclaredWar = true;
                E.Aggressive = false;
                E.StrongestEnemy = E.WarTarget = null;
                if (!parent.Relation(b, a).Alliance)
                {
                    if (parent.Random.PrimaryModulo(new ChoiceKey("V05.audience-war-payment", call), 2) != 0)
                    { E.Demand = 0; parent.RestoreCeasefire(a, b); }
                }
                else
                { E.Demand = 0; Paid = true; }
            }
        }
        private void PrepareRequests()
        {
            if (parent.Relation(a, b).Alliance)
            {
                if (parent.Distrust(a, b) > 4 && !Paid)
                {
                    Propose = true;
                }

                if (E.BestTechnology is >= 0)
                {
                    bool fewer = World.Civilizations[b].NumAdvances < World.Civilizations[a].NumAdvances;
                    bool poorer = World.Civilizations[a].Gold < World.Civilizations[b].Gold;
                    if (parent.Rank(b) < parent.Rank(a) ? fewer || poorer : fewer && poorer)
                    {
                        E.Demand = 0;
                    }
                }
                if (E.RaceThreat && E.OutranksTarget)
                { Propose = true; E.Demand = 0; }
                if (parent.Historical && b == 6 && a == 7)
                { E.BestTechnology = null; Propose = true; }
            }
            TechGap = parent.TechnologyGap(a, b);
        }
        private DiplomaticAudienceDecision TributeOffer()
        {
            if (parent.Relation(b, a).Alliance)
            {
                int cap = Math.Max(World.Civilizations[a].Gold / 2, 100);
                if (cap <= E.Demand)
                {
                    E.Demand = cap;
                }
            }
            int variant = parent.Random.SecondaryRange(new ChoiceKey("V05.audience-tribute", call), 0, 3);
            if (variant == 3 && parent.Strength(b) < parent.Strength(a))
            {
                variant = 2;
            }

            if (variant == 2 && World.Globals.FirstDiscoverer[AdvanceIds.Invention] == 0)
            {
                variant = 1;
            }

            if (TechGap)
            {
                variant = 8;
            }

            if (parent.Relation(b, a).Alliance)
            {
                variant = 9;
            }

            return parent.Offer(AudienceOfferKind.Tribute, a, b, variant, gold: E.Demand);
        }
        private void TributeReply(int reply)
        {
            if (reply != 1)
            {
                return;
            }

            World.Civilizations[a].Gold = unchecked(World.Civilizations[a].Gold - E.Demand);
            World.Civilizations[b].Gold = unchecked(World.Civilizations[b].Gold + E.Demand);
            E.Aggressive = false;
            Paid = true;
            Present(parent.Effects.RefreshStatus);
            if (World.Civilizations[b].DiploRequestCount != 0)
            {
                parent.Request(b, -1);
            }

            DiplomaticAttitudes.Adjust(World, b, a, unchecked(-DiplomaticGifts.GoldValue(E.Demand)));
            parent.RestoreCeasefire(a, b);
        }
        private void PrepareThreats()
        {
            if (parent.Relation(b, a).Alliance && !Paid && (E.Aggressive || E.Attitude > 49 || E.RaceThreat && E.OutranksTarget))
            { Ask(AudiencePhase.AfterDismiss); return; }
            Hostile = Hostile && E.Aggressive;
            if (Hostile)
            {
                E.Aggressive = false;
            }

            if (NoContact && !Paid && E.Demand == 999 && !E.Aggressive && parent.Category > (E.InitiallyAggressive ? 2 : 4)
                && !parent.Wonder(a, WonderIds.GreatWall) && !parent.Wonder(a, WonderIds.UnitedNations))
            {
                int roll = parent.Random.PrimaryModulo(new ChoiceKey("V05.audience-reconsider", call), 2);
                if (unchecked((byte)World.Civilizations[b].Government) < 6 - roll)
                {
                    E.Aggressive = true;
                }
            }
            if (E.Aggressive && E.Demand > 50 && (parent.Relation(b, a).Peace
                || !DiplomaticAttitudes.Hostile(World, b, a) && E.LastContact > 0 && !parent.Relation(b, a).Incident))
            { Ask(AudiencePhase.AfterProvoke); return; }
            if (E.Aggressive && E.Demand == 999)
            { Threat(AudienceNoticeKind.Reject); return; }
            if (E.Aggressive && (E.LastContact < 0 || parent.Relation(b, a).Incident || player))
            { Ask(AudiencePhase.AfterRid); return; }
            if (E.Aggressive)
            { Stop = true; phase = AudiencePhase.Treaties; return; }
            if (E.SuppressedAggression && !parent.Relation(b, a).Alliance)
            {
                Ask(AudiencePhase.AfterSuppressed);
            }
            else
            {
                phase = AudiencePhase.Treaties;
            }
        }
        private void Threat(AudienceNoticeKind kind, int variant = 0)
        {
            DiplomaticRelations.Set(World, a, b, new() { War = true });
            if (DiplomaticAttitudes.Get(World, b, a) < 75)
            {
                DiplomaticAttitudes.Set(World, b, a, 75);
            }

            parent.Show(kind, a, b, variant: variant);
            World.Civilizations[a].LastContactTurn[b] = World.Globals.Turn;
            Stop = true;
            phase = AudiencePhase.Treaties;
        }
        private void DisposeChildren()
        { declaration?.Dispose(); dismissal?.Dispose(); permission?.Dispose(); emissary?.Dispose(); exchange?.Dispose(); grant?.Dispose(); opening?.Dispose(); conversation?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
