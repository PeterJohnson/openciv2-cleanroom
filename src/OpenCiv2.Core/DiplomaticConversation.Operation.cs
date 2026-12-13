using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class DiplomaticConversation
{
    public sealed partial class Operation : IDisposable
    {
        private readonly DiplomaticConversation parent;
        private readonly int a, b;
        private readonly bool player, cleanupOnly;
        private readonly MapPoint? focus;
        private readonly AudienceConclusion opening;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private ConversationPhase phase;
        private int round;
        private bool ended, disposed, faulted, advancing;
        private EmissaryReception.Operation? emissary;
        private DiplomaticGifts.Operation? gift;
        private DiplomaticFavors.Operation? favor;
        private DiplomaticProposals.Operation? proposal;
        private GameState World => parent.World;
        private DiplomacyWorkspace E => parent.E;
        public bool Completed => phase == ConversationPhase.Completed;
        public DiplomaticConversationDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(DiplomaticConversation parent, int a, int b, bool player, MapPoint? focus,
            AudienceConclusion opening, string call, bool cleanupOnly, DiplomaticConversationState? saved = null)
        {
            ArgumentNullException.ThrowIfNull(opening);
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.a = a;
            this.b = b;
            this.player = player;
            this.focus = focus;
            this.opening = opening;
            this.call = call;
            this.cleanupOnly = cleanupOnly;
            ended = opening.Ended;
            if (saved is not null)
            { RestoreSaved(saved); }
        }
        public DiplomaticConversationDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or advancing conversation cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(World);
                if (Pending is not null && answer is null)
                { return Pending; }
                if (Pending is null)
                { answer = null; }
                Pending = null;
                advancing = true;
                return Pending = Advance(answer);
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private DiplomaticConversationDecision? Advance(ResearchReply? answer)
        {
            while (!Completed)
            {
                switch (phase)
                {
                    case ConversationPhase.Initial:
                        if (cleanupOnly || !(E.AskedEmissary || player || !parent.Relation(b, a).Peace
                            && (E.Fear != 0 || parent.Relation(b, a).War || !parent.Relation(b, a).Contact)))
                        { phase = ConversationPhase.Cleanup; break; }
                        if (parent.Distrust(a, b) > 6)
                        {
                            int allies = 0;
                            for (int c = 1; c < EntityLimits.Civilizations; ++c)
                            { if (parent.Relation(b, c).Alliance) { ++allies; } }
                            if (parent.Relation(b, a).Vendetta && (allies != 0 || E.TargetIsLeader || parent.Strength(a) < parent.Strength(b)))
                            { E.DeclareWar = true; }
                        }
                        if (opening.NoContact)
                        {
                            emissary = parent.Emissaries.Begin(a, b, focus, call + "/emissary");
                            phase = ConversationPhase.Emissary;
                        }
                        else
                        { phase = ConversationPhase.Greeting; }
                        break;
                    case ConversationPhase.Emissary:
                        var received = emissary!.Resume(answer?.Selected);
                        answer = null;
                        if (received is not null)
                        { return new DiplomaticConversationDecision.Emissary(received); }
                        if (emissary.Accepted is null)
                        { break; }
                        failures.AddRange(emissary.PresentationFailures);
                        emissary.Dispose();
                        emissary = null;
                        phase = ConversationPhase.Greeting;
                        break;
                    case ConversationPhase.Greeting:
                        if (!player && (!E.AskedEmissary || E.EmissaryResponse == -1))
                        { parent.ForcedTreaty(a, b); phase = ConversationPhase.Cleanup; break; }
                        if (opening.TreatyMade)
                        { parent.Denounce(a, b, player); }
                        else
                        { parent.Greet(a, b, player, opening.Paid); }
                        parent.BorderAndAllies(a, b);
                        phase = ConversationPhase.MenuEntry;
                        break;
                    case ConversationPhase.MenuEntry:
                        if (World.Civilizations[b].DiploRequestCount < 0)
                        { World.Civilizations[b].DiploRequestCount = 0; }
                        phase = ConversationPhase.Menu;
                        return new DiplomaticConversationDecision.Menu(a, parent.Party(b), parent.Proposals.Options(a, b));
                    case ConversationPhase.Menu:
                        int choice = answer!.Value.Selected;
                        answer = null;
                        if (choice == 0)
                        { ended = true; phase = ConversationPhase.Cleanup; break; }
                        string childCall = call + "/round-" + round++;
                        if (choice == 7)
                        {
                            favor = parent.Favors.Begin(a, b, focus ?? throw new InvalidOperationException("The conversation focus is absent"), childCall + "/favor");
                            phase = ConversationPhase.Favor;
                        }
                        else if (choice == 8)
                        {
                            gift = parent.Gifts.Begin(a, b, childCall + "/gift");
                            phase = ConversationPhase.Gift;
                        }
                        else
                        {
                            proposal = parent.Proposals.BeginResponse(a, b, choice, childCall + "/proposal");
                            phase = ConversationPhase.Proposal;
                        }
                        break;
                    case ConversationPhase.Gift:
                        var given = gift!.Resume(answer);
                        answer = null;
                        if (!gift.Completed)
                        { return given is null ? null : new DiplomaticConversationDecision.Gift(given) { Partner = b }; }
                        failures.AddRange(gift.PresentationFailures);
                        gift.Dispose();
                        gift = null;
                        phase = ConversationPhase.AfterChild;
                        break;
                    case ConversationPhase.Favor:
                        var favored = favor!.Resume(answer);
                        answer = null;
                        if (!favor.Completed)
                        { return favored is null ? null : new DiplomaticConversationDecision.Favor(favored) { Partner = b }; }
                        failures.AddRange(favor.PresentationFailures);
                        favor.Dispose();
                        favor = null;
                        phase = ConversationPhase.AfterChild;
                        break;
                    case ConversationPhase.Proposal:
                        var proposed = proposal!.Resume(answer);
                        answer = null;
                        if (!proposal.Completed)
                        { return proposed is null ? null : new DiplomaticConversationDecision.Proposal(proposed); }
                        failures.AddRange(proposal.PresentationFailures);
                        phase = proposal.EndsAudience ? ConversationPhase.Cleanup : ConversationPhase.AfterChild;
                        proposal.Dispose();
                        proposal = null;
                        break;
                    case ConversationPhase.AfterChild:
                        parent.Request(b, 1);
                        int requests = World.Civilizations[b].DiploRequestCount;
                        if (requests < parent.Stance.Patience(a, b))
                        { phase = ConversationPhase.MenuEntry; break; }
                        parent.Show(parent.Relation(b, a).Alliance ? ConversationNoticeKind.PatienceAlly : ConversationNoticeKind.Patience, a, b, 3);
                        phase = ConversationPhase.Cleanup;
                        break;
                    case ConversationPhase.Cleanup:
                        DiplomaticRelations.Clear(World, a, b, new() { Incident = true });
                        var relation = parent.Relation(a, b);
                        World.Civilizations[b].Treaties[a].HostileIntent = E.DeclareWar && !relation.Alliance && !relation.War;
                        if (!ended)
                        { parent.Request(b, 1); }
                        phase = ConversationPhase.CleanupCount;
                        break;
                    case ConversationPhase.CleanupCount:
                        if (opening.Conceded || opening.Hostile)
                        {
                            int steps = 0;
                            while (World.Civilizations[b].DiploRequestCount < unchecked((opening.Hostile ? 1 : 0) + parent.Stance.Patience(a, b)))
                            {
                                parent.Request(b, 1);
                                if (++steps == 64)
                                { return null; }
                            }
                        }
                        phase = ConversationPhase.Reset;
                        break;
                    case ConversationPhase.Reset:
                        if (parent.Emissaries.Reset() is { } error)
                        { failures.Add(error); }
                        var after = parent.Relation(a, b);
                        if (E.HadCeasefire && !parent.Relation(b, a).Ceasefire && !after.Peace && !after.Alliance && !after.War)
                        { parent.Show(ConversationNoticeKind.CeaseExpire, a, b); }
                        int local = World.Multiplayer.LocalHuman;
                        if (World.Globals.Difficulty == Difficulty.Chieftain && !parent.Relation(b, a).War && !parent.Relation(local, b).Embassy
                            && !parent.Wonder(local, WonderIds.UnitedNations) && !parent.Wonder(local, WonderIds.MarcoPolo)
                            && CivilizationKnowledge.KnowsAdvance(World.Civilizations, b, AdvanceIds.Writing))
                        {
                            parent.Show(ConversationNoticeKind.Ambassadors, a, b);
                            World.Civilizations[a].Treaties[b].Embassy = true;
                            phase = ConversationPhase.Intelligence;
                            return new DiplomaticConversationDecision.Intelligence(new(a, b));
                        }
                        phase = ConversationPhase.Tutorial;
                        break;
                    case ConversationPhase.Intelligence:
                        answer = null;
                        phase = ConversationPhase.Tutorial;
                        break;
                    case ConversationPhase.Tutorial:
                        if (World.Globals.GameOptions.Tutorial && opening.EmissarySent && (E.AskedEmissary || player)
                            && E.EmissaryResponse != -1 && World.Civilizations[b].CityCount > 4
                            && parent.Rank(a) + 1 < parent.Rank(b) && parent.Relation(b, a).War)
                        { parent.Show(ConversationNoticeKind.SchismTutorial, a, b); }
                        E.AiMeetingActive = false;
                        phase = ConversationPhase.Completed;
                        break;
                }
            }
            return null;
        }
        private void DisposeChildren() { emissary?.Dispose(); gift?.Dispose(); favor?.Dispose(); proposal?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
