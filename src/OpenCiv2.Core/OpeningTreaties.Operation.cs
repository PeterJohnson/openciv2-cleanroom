using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class OpeningTreaties
{
    public sealed partial class Operation : IDisposable
    {
        private readonly OpeningTreaties parent;
        private readonly int a, b;
        private readonly MapPoint? focus;
        private readonly OpeningTreatyInputs inputs;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private OpeningTreatyPhase phase, resumePhase;
        private EmissaryReception.Operation? emissary;
        private ResearchGrants.Operation? grant;
        private int nextAdvance;
        private IEnumerator<bool>? declaration;
        private bool disposed, faulted, advancing;
        private bool treatyMade, conceded, senateBlocked, endsAudience;
        private GameState World => parent.World;
        private DiplomacyWorkspace E => parent.E;
        public bool Completed => phase == OpeningTreatyPhase.Completed;
        public OpeningTreatyResult? Result => Completed ? Progress : null;
        private OpeningTreatyResult Progress => new(treatyMade, conceded, senateBlocked, endsAudience);
        public OpeningTreatyDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(OpeningTreaties parent, int a, int b, MapPoint? focus, OpeningTreatyInputs inputs,
            string call, OpeningTreatyState? saved = null)
        {
            ArgumentNullException.ThrowIfNull(inputs);
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.a = a;
            this.b = b;
            this.focus = focus;
            this.inputs = inputs;
            this.call = call;
            if (saved is not null)
            { RestoreSaved(saved); }
        }
        private void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public OpeningTreatyDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or advancing opening treaty cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(World);
                if (Pending is not null && answer is null)
                { return Pending; }
                if (Pending is null)
                { answer = null; }
                var previous = Pending;
                Pending = null;
                advancing = true;
                return Pending = Advance(answer, previous);
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private OpeningTreatyDecision? Advance(ResearchReply? answer, OpeningTreatyDecision? previous)
        {
            while (!Completed)
            {
                switch (phase)
                {
                    case OpeningTreatyPhase.Initial:
                        if (parent.AdmitAlliance(a, b, inputs))
                        { Ask(OpeningTreatyPhase.AllianceOffer); }
                        else
                        { phase = OpeningTreatyPhase.Ceasefire; }
                        break;
                    case OpeningTreatyPhase.Emissary:
                        var received = emissary!.Resume(answer?.Selected);
                        answer = null;
                        if (received is not null)
                        { return new OpeningTreatyDecision.Emissary(received); }
                        if (emissary.Accepted is null)
                        { break; }
                        bool accepted = emissary.Accepted.Value;
                        failures.AddRange(emissary.PresentationFailures);
                        emissary.Dispose();
                        emissary = null;
                        phase = accepted ? resumePhase : resumePhase switch
                        {
                            OpeningTreatyPhase.AllianceOffer => OpeningTreatyPhase.Ceasefire,
                            OpeningTreatyPhase.CeasefireOffer => OpeningTreatyPhase.Peace,
                            _ => OpeningTreatyPhase.Completed
                        };
                        resumePhase = default;
                        break;
                    case OpeningTreatyPhase.AllianceOffer:
                        return Offer(OpeningTreatyPhase.AllianceReply, OpeningTreatyOfferKind.Alliance);
                    case OpeningTreatyPhase.AllianceReply:
                        if (answer!.Value.Selected != 0)
                        { phase = OpeningTreatyPhase.Ceasefire; }
                        else if (E.WarTarget is >= 0)
                        { return Offer(OpeningTreatyPhase.SolidarityReply, OpeningTreatyOfferKind.Solidarity, 3, target: E.WarTarget); }
                        else
                        { Alliance(); }
                        answer = null;
                        break;
                    case OpeningTreatyPhase.SolidarityReply:
                        if (declaration != null || answer!.Value.Selected == 1)
                        {
                            declaration ??= parent.War.DeclareSteps(a, Required(E.WarTarget), b).GetEnumerator();
                            if (declaration.MoveNext())
                            { return null; }
                            declaration.Dispose();
                            declaration = null;
                            World.Civilizations[b].Treaties[Required(E.WarTarget)].Aggressor = true;
                            World.Civilizations[b].Treaties[Required(E.WarTarget)].ExtendedAggressor = true;
                            E.WarTarget = null;
                            Alliance();
                        }
                        else
                        {
                            DiplomaticAttitudes.Adjust(World, b, a, 10);
                            if (E.Fear == 0 || parent.Distrust(a, b) > 2 || E.Attitude > 25)
                            { parent.Show(OpeningTreatyNoticeKind.DidNotProve, a, b, 4); }
                            treatyMade = true;
                            phase = OpeningTreatyPhase.Ceasefire;
                        }
                        answer = null;
                        break;
                    case OpeningTreatyPhase.Ceasefire:
                        if (parent.Relation(b, a).War)
                        { Ask(OpeningTreatyPhase.CeasefireOffer); }
                        else
                        { phase = OpeningTreatyPhase.Peace; }
                        break;
                    case OpeningTreatyPhase.CeasefireOffer:
                        return Offer(OpeningTreatyPhase.CeasefireReply, inputs.Paid ? OpeningTreatyOfferKind.GrantCease
                            : E.SuppressedAggression || inputs.Hostile ? OpeningTreatyOfferKind.WallCease : OpeningTreatyOfferKind.Ceasefire);
                    case OpeningTreatyPhase.CeasefireReply:
                        bool cease = answer!.Value.Selected == 0;
                        answer = null;
                        if (!cease)
                        {
                            if (!parent.Wonder(b, WonderIds.GreatWall) && !parent.Wonder(b, WonderIds.UnitedNations))
                            {
                                if (!parent.Senate.SenateBlocks(a, b))
                                { parent.Hawks(a, b); }
                                else
                                {
                                    parent.Show(OpeningTreatyNoticeKind.OverruleCease, a, b);
                                    cease = true;
                                    senateBlocked = true;
                                }
                            }
                            else
                            {
                                parent.Show(parent.Wonder(b, WonderIds.GreatWall) ? OpeningTreatyNoticeKind.WallOverCease : OpeningTreatyNoticeKind.UNOverCease, a, b);
                                cease = true;
                                senateBlocked = true;
                            }
                        }
                        if (cease)
                        { AgreeCeasefire(); }
                        else if (parent.ConcessionRoll(a, b, "ceasefire", call))
                        {
                            if (E.Fear > 3 && E.WantedTechnology is >= 0)
                            { return Offer(OpeningTreatyPhase.TechnologyReply, OpeningTreatyOfferKind.Technology, 4, advance: E.WantedTechnology); }
                            phase = OpeningTreatyPhase.Cash;
                        }
                        else
                        { ContinueWar(); }
                        break;
                    case OpeningTreatyPhase.TechnologyReply:
                        if (answer!.Value.Selected != 0)
                        { Grant(Required(E.WantedTechnology), OpeningTreatyPhase.ConcessionAccepted, call + "/concession"); }
                        else
                        { phase = OpeningTreatyPhase.Cash; }
                        answer = null;
                        break;
                    case OpeningTreatyPhase.Cash:
                        int gold = parent.ConcessionGold(b);
                        if (gold != 0)
                        { return Offer(OpeningTreatyPhase.GoldReply, OpeningTreatyOfferKind.Gold, 4, gold: gold); }
                        phase = OpeningTreatyPhase.Grovel;
                        break;
                    case OpeningTreatyPhase.GoldReply:
                        if (answer!.Value.Selected != 0)
                        {
                            Pay(((OpeningTreatyDecision.Offer)previous!).Value.Gold);
                            phase = OpeningTreatyPhase.ConcessionAccepted;
                        }
                        else
                        { phase = OpeningTreatyPhase.Grovel; }
                        answer = null;
                        break;
                    case OpeningTreatyPhase.Grovel:
                        if (E.Fear != 0 && World.Civilizations[b].CityCount < 2
                            && !parent.Wonder(b, WonderIds.GreatWall) && !parent.Wonder(b, WonderIds.UnitedNations))
                        { return Offer(OpeningTreatyPhase.GrovelReply, OpeningTreatyOfferKind.Grovel, 4, gold: World.Civilizations[b].Gold); }
                        ContinueWar();
                        break;
                    case OpeningTreatyPhase.GrovelReply:
                        if (answer!.Value.Selected != 0)
                        {
                            World.Civilizations[a].Gold = unchecked(World.Civilizations[a].Gold + World.Civilizations[b].Gold);
                            World.Civilizations[b].Gold = 0;
                            Present(parent.Effects.RefreshStatus);
                            conceded = true;
                            phase = OpeningTreatyPhase.GrovelScan;
                        }
                        else
                        { ContinueWar(); }
                        answer = null;
                        break;
                    case OpeningTreatyPhase.GrovelScan:
                        while (nextAdvance < RuleLimits.Advances)
                        {
                            int advance = nextAdvance++;
                            if (!parent.Knows(b, advance) || parent.Knows(a, advance))
                            { continue; }
                            var rule = parent.rules.Advances[advance];
                            if (rule.Prerequisites[0] == AdvanceReference.Never && rule.Prerequisites[1] == AdvanceReference.Never)
                            { continue; }
                            Grant(advance, OpeningTreatyPhase.GrovelScan, call + "/grovel/" + advance);
                            break;
                        }
                        if (grant is null)
                        { nextAdvance = 0; phase = OpeningTreatyPhase.ConcessionAccepted; }
                        break;
                    case OpeningTreatyPhase.Grant:
                        var granted = grant!.Resume(answer?.Selected);
                        answer = null;
                        if (!grant.Completed)
                        { return granted is null ? null : new OpeningTreatyDecision.Grant(granted); }
                        failures.AddRange(grant.PresentationFailures);
                        grant.Dispose();
                        grant = null;
                        phase = resumePhase;
                        resumePhase = default;
                        break;
                    case OpeningTreatyPhase.ConcessionAccepted:
                        conceded = true;
                        E.LastContact = World.Globals.Turn;
                        AgreeCeasefire();
                        break;
                    case OpeningTreatyPhase.Peace:
                        if (parent.AdmitPeace(a, b, inputs))
                        { Ask(OpeningTreatyPhase.PeaceOffer); }
                        else
                        { phase = OpeningTreatyPhase.Completed; }
                        break;
                    case OpeningTreatyPhase.PeaceOffer:
                        return Offer(OpeningTreatyPhase.PeaceReply, OpeningTreatyOfferKind.Peace);
                    case OpeningTreatyPhase.PeaceReply:
                        bool peace = answer!.Value.Selected == 0;
                        answer = null;
                        if (!peace)
                        {
                            bool noWonder = !parent.Wonder(b, WonderIds.GreatWall) && !parent.Wonder(b, WonderIds.UnitedNations);
                            if (noWonder || senateBlocked && parent.Random.PrimaryModulo(new ChoiceKey("V05.opening-peace-wonder", call), 2) == 0)
                            {
                                if (!parent.Senate.SenateBlocks(a, b) || senateBlocked && parent.Random.PrimaryModulo(new ChoiceKey("V05.opening-peace-senate", call), 2) == 0)
                                {
                                    if (!parent.Relation(b, a).ChangedThisTurn)
                                    { parent.Hawks(a, b); }
                                }
                                else
                                { parent.Show(OpeningTreatyNoticeKind.OverrulePeace, a, b); peace = true; }
                            }
                            else
                            {
                                parent.Show(parent.Wonder(b, WonderIds.GreatWall) ? OpeningTreatyNoticeKind.WallOverPeace : OpeningTreatyNoticeKind.UNOverPeace, a, b);
                                peace = true;
                            }
                        }
                        if (!peace && parent.ConcessionRoll(a, b, "peace", call))
                        {
                            int cash = parent.ConcessionGold(b);
                            if (cash != 0)
                            { return Offer(OpeningTreatyPhase.PeaceGoldReply, OpeningTreatyOfferKind.GoldForPeace, gold: cash); }
                        }
                        FinishPeace(peace);
                        break;
                    case OpeningTreatyPhase.PeaceGoldReply:
                        bool paid = answer!.Value.Selected != 0;
                        answer = null;
                        if (paid)
                        { Pay(((OpeningTreatyDecision.Offer)previous!).Value.Gold); }
                        FinishPeace(paid);
                        break;
                    default:
                        throw new InvalidOperationException("Invalid opening treaty phase");
                }
            }
            return null;
        }
        private OpeningTreatyDecision Offer(OpeningTreatyPhase next, OpeningTreatyOfferKind kind, int reaction = 0,
            int? target = null, int? advance = null, int gold = 0)
        {
            phase = next;
            return parent.Offer(kind, a, b, reaction, target, advance, gold);
        }
        private void Ask(OpeningTreatyPhase next)
        {
            emissary = parent.Emissaries.Begin(a, b, focus, call + EmissarySuffix(next));
            resumePhase = next;
            phase = OpeningTreatyPhase.Emissary;
        }
        private void Grant(int advance, OpeningTreatyPhase next, string grantCall)
        {
            grant = parent.Grants.Begin(a, advance, b, false, grantCall);
            resumePhase = next;
            phase = OpeningTreatyPhase.Grant;
        }
        private void Alliance()
        {
            parent.Treaties.FormAlliance(a, b, call + "/alliance");
            treatyMade = true;
            phase = OpeningTreatyPhase.Ceasefire;
        }
        private void AgreeCeasefire()
        {
            treatyMade = true;
            parent.Treaties.AgreeCeasefire(a, b, call + "/ceasefire");
            if (parent.Distrust(a, b) > 6)
            { parent.Show(OpeningTreatyNoticeKind.Worthless, a, b, 4); }
            phase = OpeningTreatyPhase.Peace;
        }
        private void ContinueWar()
        {
            parent.Show(OpeningTreatyNoticeKind.ContinueWar, a, b, 4);
            World.Civilizations[a].LastContactTurn[b] = World.Globals.Turn;
            endsAudience = true;
            phase = OpeningTreatyPhase.Completed;
        }
        private void FinishPeace(bool accepted)
        {
            treatyMade = true;
            if (accepted)
            { parent.Treaties.SignPeace(a, b, call + "/peace"); }
            else
            { parent.Show(OpeningTreatyNoticeKind.NoPeace, a, b, 4); }
            phase = OpeningTreatyPhase.Completed;
        }
        private void Pay(int gold)
        {
            World.Civilizations[a].Gold = unchecked(World.Civilizations[a].Gold + gold);
            World.Civilizations[b].Gold = unchecked(World.Civilizations[b].Gold - gold);
            Present(parent.Effects.RefreshStatus);
            conceded = true;
        }
        private void DisposeChildren() { declaration?.Dispose(); emissary?.Dispose(); grant?.Dispose(); }
        public void Dispose() { if (!disposed) { disposed = true; DisposeChildren(); } }
    }
}
