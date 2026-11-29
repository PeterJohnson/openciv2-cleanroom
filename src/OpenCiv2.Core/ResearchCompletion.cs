using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class ResearchFlow
{
    public sealed partial class Completion : ResearchOperation
    {
        private readonly ResearchFlow flow;
        private readonly int c, source;
        private readonly string call;
        private ResearchCompletionPhase phase;
        private ResearchSelection? selection;
        private ResearchGrants.Operation? grant;
        private ResearchGovernmentPrompts.Operation? government;
        private int completed;

        protected override ResearchDecision? ResumeCore(ResearchReply? reply)
        {
            MapKnowledge.RequireLocal(flow.World);
            if (Finished)
            {
                return null;
            }

            while (true)
            {
                switch (phase)
                {
                    case ResearchCompletionPhase.Begin:
                        completed = flow.World.Civilizations[c].Researching;
                        if (completed < 0)
                        {
                            selection = flow.Choose(c, call + "/initial");
                            phase = ResearchCompletionPhase.InitialChoice;
                        }
                        else
                        {
                            phase = ResearchCompletionPhase.BeginGrant;
                        }

                        break;
                    case ResearchCompletionPhase.InitialChoice:
                        if (selection!.ResumeDecision(reply) is { } initial)
                        {
                            return initial;
                        }

                        reply = null;
                        completed = flow.World.Civilizations[c].Researching;
                        selection.Dispose();
                        selection = null;
                        phase = completed < 0 ? ResearchCompletionPhase.Done : ResearchCompletionPhase.BeginGrant;
                        break;
                    case ResearchCompletionPhase.BeginGrant:
                        if (flow.Effects.NoticeMode != 2)
                        {
                            flow.World.Civilizations[c].ResearchProgress = 0;
                        }

                        flow.World.Civilizations[c].Researching = -1;
                        grant = flow.Grants.Begin(c, completed, source, false, call + "/grant");
                        phase = ResearchCompletionPhase.Grant;
                        break;
                    case ResearchCompletionPhase.Grant:
                        if (grant!.Resume(reply?.Selected) is { } acquisition)
                        { return new ResearchDecision.Grant(acquisition); }
                        reply = null;
                        if (!grant.Completed)
                        { return null; }
                        Report(grant.PresentationFailures);
                        grant.Dispose();
                        grant = null;
                        if (flow.World.Globals.Turn == 0 || !flow.Human(c))
                        {
                            var selected = flow.Effects.SelectedCity;
                            flow.Production.ResetCivilization(c);
                            if (flow.World.Globals.Turn != 0 && selected is { } slot && slot.Value < flow.World.Entities.Cities.End
                                && flow.World.Entities.Cities.At(slot).Token.Occupied && flow.World.Entities.Cities.At(slot).Owner.Value == c)
                            {
                                flow.Economy.Calculate(slot, false);
                            }
                        }
                        else if (c == flow.World.Multiplayer.LocalHuman && !flow.World.Multiplayer.Saved.AutoplayActive)
                        {
                            flow.LocalNotices(c, completed, call);
                            if (flow.Human(c) && flow.World.Globals.Turn != 0)
                            {
                                selection = flow.Choose(c, call + "/next");
                                phase = ResearchCompletionPhase.FinalChoice;
                                break;
                            }
                        }
                        phase = ResearchCompletionPhase.Done;
                        break;
                    case ResearchCompletionPhase.FinalChoice:
                        if (selection!.ResumeDecision(reply) is { } next)
                        {
                            return next;
                        }

                        reply = null;
                        selection.Dispose();
                        selection = null;
                        government = flow.GovernmentPrompts.Begin(c, completed);
                        phase = ResearchCompletionPhase.Government;
                        break;
                    case ResearchCompletionPhase.Government:
                        if (government!.Resume(reply?.Selected) is { } change)
                        { return new ResearchDecision.Grant(new ResearchGrantDecision.Government(change)); }
                        reply = null;
                        government.Dispose();
                        government = null;
                        phase = ResearchCompletionPhase.Done;
                        break;
                    default:
                        Result = completed;
                        Finished = true;
                        return null;
                }
            }
        }
        protected override void Release() { selection?.Dispose(); grant?.Dispose(); government?.Dispose(); }
    }

}
