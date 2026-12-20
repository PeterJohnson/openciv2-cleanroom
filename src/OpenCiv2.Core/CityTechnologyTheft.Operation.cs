using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class CityTechnologyTheft
{
    public sealed partial class Operation : IDisposable
    {
        private readonly CityTechnologyTheft parent;
        private readonly CityMissionContext mission;
        private readonly string call;
        private CityTechnologyTheftPhase phase;
        private CivilizationElimination.Operation? loss;
        private CapturedTechnology.Operation? selection;
        private ResearchGrants.Operation? grant;
        private readonly List<Exception> presentationFailures = [];
        public IReadOnlyList<Exception> PresentationFailures => presentationFailures.AsReadOnly();
        private int candidate = -1, escapeMode;
        private bool targeted, disposed, faulted, advancing;
        public CityEspionageDecision? Pending { get; private set; }
        public bool Completed => phase == CityTechnologyTheftPhase.Completed;
        public CityMission? Fallback { get; private set; }
        internal Operation(CityTechnologyTheft parent, CityMissionContext mission, string call)
        { this.parent = parent; this.mission = mission; this.call = call; }

        public CityEspionageDecision? Resume(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing theft cannot resume"); }
            if (Completed)
            {
                return null;
            }

            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && reply is null)
                {
                    return Pending;
                }

                var previous = Pending;
                Pending = null;
                return Pending = Advance(reply, previous);
            }
            catch { faulted = true; Release(); throw; }
            finally { advancing = false; }
        }
        private CityEspionageDecision? Ask(CityEspionageQuestion question) => new CityEspionageDecision.Question(question, mission.Actor,
            parent.Target(mission.City), parent.World.Entities.Cities.At(mission.City).Name);
        private void StartCapture()
        { loss = parent.Lifecycle.BeginCaught(mission.Unit, mission.Victim, call + "/capture", parent.Incidents); phase = CityTechnologyTheftPhase.Capture; }
        private void StartEscape(int mode)
        {
            escapeMode = mode;
            loss = parent.Lifecycle.BeginEscape(mission.Unit, mode, mission.Victim, call + "/escape", parent.Incidents);
            phase = CityTechnologyTheftPhase.Escape;
        }
        private void Complete() => phase = CityTechnologyTheftPhase.Completed;
        private CityEspionageDecision? Advance(ResearchReply? reply, CityEspionageDecision? previous)
        {
            var w = parent.World;
            var m = mission;
            ResearchReply? incidentReply = previous is CityEspionageDecision.Lifecycle ? reply : null;
            ResearchReply? selectionReply = selection is not null && previous is CityEspionageDecision.Technology or CityEspionageDecision.Grant or CityEspionageDecision.Goal ? reply : null;
            int? grantReply = grant is not null && previous is CityEspionageDecision.Grant ? reply?.Selected : null;
            while (!Completed)
            {
                switch (phase)
                {
                    case CityTechnologyTheftPhase.Initial:
                        ArgumentException.ThrowIfNullOrEmpty(call);
                        var relation = w.Civilizations[m.Actor].Treaties[m.Victim];
                        if (parent.Human(m.Actor) && (relation.Ceasefire || relation.Peace || relation.Alliance))
                        { phase = CityTechnologyTheftPhase.Treaty; return Ask(CityEspionageQuestion.TreatyBreach); }
                        phase = CityTechnologyTheftPhase.Scan;
                        break;
                    case CityTechnologyTheftPhase.Treaty:
                        if (reply!.Value.Selected != 1)
                        {
                            Complete();
                        }
                        else
                        {
                            phase = CityTechnologyTheftPhase.Scan;
                        }

                        break;
                    case CityTechnologyTheftPhase.Scan:
                        FindCandidate();
                        if (candidate < 0)
                        {
                            if (parent.Human(m.Actor))
                            {
                                ref var unit = ref w.Entities.Units.Storage[m.Unit];
                                unit.MovesUsed = unchecked((byte)(unit.MovesUsed + parent.Rules.Cosmic.RoadMovementMultiplier));
                                if (parent.HumanNotice(m.Actor))
                                {
                                    parent.Notice(m, TechnologyTheftNoticeKind.Unavailable);
                                }
                            }
                            else
                            {
                                var current = w.Civilizations[m.Actor].Treaties[m.Victim];
                                Fallback = current.Ceasefire || current.Peace || current.Alliance ? CityMission.Embassy : CityMission.Sabotage;
                            }
                            Complete();
                        }
                        else if (w.Entities.Cities.At(m.City).Flags.TechnologyStolen)
                        {
                            if (parent.HumanNotice(m.Actor))
                            { phase = CityTechnologyTheftPhase.Hard; return Ask(CityEspionageQuestion.HardTheft); }
                            StartCapture();
                        }
                        else if (parent.HumanNotice(m.Actor) && m.IsSpy)
                        { phase = CityTechnologyTheftPhase.Specific; return Ask(CityEspionageQuestion.SpecificTheft); }
                        else
                        {
                            phase = CityTechnologyTheftPhase.Detection;
                        }

                        break;
                    case CityTechnologyTheftPhase.Specific:
                        if (reply!.Value.Selected < 0)
                        {
                            Complete();
                        }
                        else if (reply.Value.Selected == 1)
                        { targeted = true; StartCapture(); }
                        else
                        {
                            phase = CityTechnologyTheftPhase.Detection;
                        }

                        break;
                    case CityTechnologyTheftPhase.Hard:
                        if (reply!.Value.Selected != 1)
                        {
                            Complete();
                        }
                        else
                        {
                            StartCapture();
                        }

                        break;
                    case CityTechnologyTheftPhase.Capture:
                    case CityTechnologyTheftPhase.Escape:
                        var incident = loss!.ResumeDecision(incidentReply);
                        incidentReply = null;
                        if (incident is not null)
                        {
                            return new CityEspionageDecision.Lifecycle(incident);
                        }

                        if (loss.Result is null)
                        {
                            return null;
                        }

                        bool lost = loss.Result == 1;
                        presentationFailures.AddRange(loss.PresentationFailures);
                        loss.Dispose();
                        loss = null;
                        if (phase == CityTechnologyTheftPhase.Escape)
                        {
                            if (targeted)
                            {
                                w.Entities.Cities.At(m.City).Flags.TechnologyStolen = true;
                            }

                            Complete();
                        }
                        else if (lost)
                        {
                            Complete();
                        }
                        else if (targeted)
                        {
                            if (w.Multiplayer.LocalHuman == m.Actor)
                            {
                                parent.Effects.Sound();
                            }

                            selection = parent.Captured.Begin(m.Actor, m.Victim, call + "/take");
                            phase = CityTechnologyTheftPhase.Selection;
                        }
                        else
                        { escapeMode = 1; phase = CityTechnologyTheftPhase.Detection; }
                        break;
                    case CityTechnologyTheftPhase.Selection:
                        var choice = selection!.Resume(selectionReply);
                        selectionReply = null;
                        if (SelectionDecision(choice) is { } decision)
                        {
                            return decision;
                        }

                        if (!selection.Finished)
                        {
                            return null;
                        }

                        presentationFailures.AddRange(selection.PresentationFailures);
                        selection.Dispose();
                        selection = null;
                        StartEscape(1);
                        break;
                    case CityTechnologyTheftPhase.Detection:
                        DetectOrGrant();
                        break;
                    case CityTechnologyTheftPhase.Grant:
                        var question = grant!.Resume(grantReply);
                        grantReply = null;
                        if (question is not null)
                        {
                            return new CityEspionageDecision.Grant(question);
                        }

                        if (!grant.Completed)
                        {
                            return null;
                        }

                        presentationFailures.AddRange(grant.PresentationFailures);
                        grant.Dispose();
                        grant = null;
                        w.Entities.Cities.At(m.City).Flags.TechnologyStolen = true;
                        StartEscape(escapeMode);
                        break;
                }
            }
            return null;
        }
        private static CityEspionageDecision? SelectionDecision(CapturedTechnologyDecision? choice) => choice switch
        {
            CapturedTechnologyChoice technology => new CityEspionageDecision.Technology(technology),
            CapturedTechnologyDecision.Goal goal => new CityEspionageDecision.Goal(goal.Decision),
            CapturedTechnologyDecision.Grant granted => new CityEspionageDecision.Grant(granted.Decision),
            _ => null
        };
        private void FindCandidate()
        {
            var w = parent.World;
            var r = parent.Rules;
            var m = mission;
            int start = parent.Random.PrimaryModulo(new ChoiceKey("V06.theft.advance-start", call), 100);
            for (int i = 0; i < 100; ++i)
            {
                int a = (start + i) % 100;
                var rule = r.Advances[a];
                if (rule.Prerequisites[0] == AdvanceReference.Never && rule.Prerequisites[1] == AdvanceReference.Never
                    || CivilizationKnowledge.KnowsAdvance(w.Civilizations, m.Actor, a)
                    || !CivilizationKnowledge.KnowsAdvance(w.Civilizations, m.Victim, a))
                {
                    continue;
                }

                candidate = a;
                if (!SpaceshipQueries.RaceActive(w) || w.Globals.Difficulty < Difficulty.Prince && !parent.Human(m.Actor)
                    || (int)r.Improvements[BuildingIds.Structural].Prerequisite == a
                    || (int)r.Improvements[BuildingIds.Component].Prerequisite == a
                    || (int)r.Improvements[BuildingIds.Module].Prerequisite == a || a == AdvanceIds.FusionPower)
                {
                    break;
                }
            }
        }
        private void DetectOrGrant()
        {
            var w = parent.World;
            var r = parent.Rules;
            var m = mission;
            UnitType? detector = null;
            for (int u = parent.Stacks.FirstAt(w.Entities.Cities.At(m.City).Position); u >= 0; u = parent.Stacks.Next(u))
            {
                var defender = w.Entities.Units.Storage[u];
                if (r.Units[defender.Type.Value].Role != RuleRole.Diplomacy)
                {
                    continue;
                }

                int threshold = defender.Type.Value == UnitTypeIds.Spy ? (defender.Flags.Veteran ? 60 : 40) : 20;
                if (parent.Random.PrimaryModulo(new ChoiceKey("V06.theft.detect", call, u), 100) < threshold)
                { detector = defender.Type; break; }
            }
            if (detector is { } type)
            {
                UnitMovement.Exhaust(w, r, ref w.Entities.Units.Storage[m.Unit]);
                parent.Effects.Redraw(w.Entities.Cities.At(m.City).Position);
                if (parent.HumanNotice(m.Actor))
                { parent.Effects.Sound(); parent.Notice(m, TechnologyTheftNoticeKind.Detected, detector: type); }
                w.NetworkDecisions?.CitySpy(m, CitySpyAction.Detected, type.Value);
                Complete();
            }
            else
            {
                w.NetworkDecisions?.CitySpy(m, CitySpyAction.Theft, candidate);
                if (parent.HumanNotice(m.Actor))
                { parent.Effects.Sound(); parent.Notice(m, TechnologyTheftNoticeKind.Stolen, candidate); }
                grant = parent.Grants.Begin(m.Actor, candidate, m.Victim, false, call + "/grant");
                phase = CityTechnologyTheftPhase.Grant;
            }
        }
        private void Release() { loss?.Dispose(); selection?.Dispose(); grant?.Dispose(); }
        public void Dispose() { disposed = true; Release(); }
    }
}
