using OpenCiv2.Base;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core.Units;

/// <summary>U02/W06 supported pending hut government grant after movement charge and relocation.</summary>
public sealed record MovementHutGrantState(MovementCompletionState Finish, OwnedList<string> PresentationFailures);

public sealed partial class MovementDispatcher
{
    public Operation RestoreHutGrant(MovementHutGrantState saved)
    {
        ValidateHutGrant(saved);
        if (!world.UnitMovementActive)
        {
            throw new ArgumentException("Saved hut move requires its active movement lease");
        }

        return new(this, saved);
    }
    public static void ValidateHutGrant(MovementHutGrantState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        MovementCompletion.ValidateState(saved.Finish);
        var finish = saved.Finish;
        if (finish.Phase != MovementCompletionPhase.Hut || !finish.Inputs.OrdinaryArrival || finish.Inputs.OriginOcean
            || finish.Inputs.Boarding || !finish.Movement.Options.Execute || !finish.Movement.LocalHuman
            || finish.Step.Domain != RuleDomain.Land || finish.Step.Direction is < 0 or >= 8
            || finish.Step.City is not null || finish.Step.DestinationUnit is not null
            || finish.Hut is not { Phase: HutPhase.Scroll, Grant.Phase: ResearchGrantPhase.Government } hut
            || hut.Grant.Government?.Pending is null || hut.Actor != finish.Step.Owner || hut.Unit != finish.Movement.Unit
            || hut.Point != finish.Step.To || finish.Movement.Origin != finish.Step.From
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null))
        { throw new ArgumentException("Only a hut government grant has a movement checkpoint"); }
    }
    public sealed partial class Operation
    {
        public bool CanCaptureHutGrant
        {
            get
            {
                if (disposed || faulted || advancing || Completed || !parent.World.UnitMovementActive || Finish?.CanCapture != true)
                {
                    return false;
                }

                try
                { ValidateHutGrant(new(Finish.Capture(), new(failures.Select(error => error.Message)))); return true; }
                catch (ArgumentException) { return false; }
            }
        }
        public MovementHutGrantState CaptureHutGrant()
        {
            if (!CanCaptureHutGrant)
            {
                throw new InvalidOperationException("Movement is not at a supported hut grant boundary");
            }

            return new(Finish!.Capture(), new(failures.Select(error => error.Message)));
        }
        internal Operation(MovementDispatcher parent, MovementHutGrantState saved)
        {
            this.parent = parent;
            Movement = MovementContinuation.Restore(saved.Finish.Movement);
            Finish = parent.Completion.Restore(saved.Finish, Movement);
            Pending = Finish.Pending is { } choice ? new MovementDecision.Finish(choice) : null;
            failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
            restoredFinish = true;
            steps = parent.ResumeFinish(this).GetEnumerator();
        }
    }
    private IEnumerable<MovementDecision?> ResumeFinish(Operation operation)
    {
        using var finish = operation.Finish!;
        try
        {
            while (!finish.Completed)
            {
                if (finish.Resume(operation.TakeReply()) is { } pending)
                {
                    yield return new MovementDecision.Finish(pending);
                }
                else if (!finish.Completed)
                {
                    yield return null;
                }
            }
            operation.Report(finish.PresentationFailures);
            operation.Result = finish.Result;
            operation.Finish = null;
        }
        finally { operation.ReleaseRestoredLease(); }
    }
}
