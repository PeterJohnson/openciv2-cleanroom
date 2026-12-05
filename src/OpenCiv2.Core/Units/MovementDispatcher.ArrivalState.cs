using OpenCiv2.Base;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core.Units;

/// <summary>U02 arrival at a retained hut government choice or required capture city window.</summary>
public sealed record MovementArrivalState(MovementCompletionState Finish, OwnedList<string> PresentationFailures);

public sealed partial class MovementDispatcher
{
    public Operation RestoreArrival(MovementArrivalState saved)
    {
        ValidateArrival(saved);
        if (!world.UnitMovementActive)
        {
            throw new ArgumentException("Saved arrival move requires its active movement lease");
        }

        return new(this, saved);
    }
    public static void ValidateArrival(MovementArrivalState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        MovementCompletion.ValidateState(saved.Finish);
        var finish = saved.Finish;
        if (!finish.Inputs.OrdinaryArrival || finish.Inputs.OriginOcean
            || finish.Inputs.Boarding || !finish.Movement.Options.Execute || !finish.Movement.LocalHuman
            || finish.Step.Domain != RuleDomain.Land || finish.Step.Direction is < 0 or >= 8
            || finish.Step.DestinationUnit is not null || finish.Movement.Origin != finish.Step.From
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null))
        { throw new ArgumentException("Invalid retained movement arrival"); }
        if (finish.Phase == MovementCompletionPhase.Hut && finish.Step.City is null
            && finish.Hut is { Phase: HutPhase.Scroll, Grant.Phase: ResearchGrantPhase.Government } hut
            && hut.Grant.Government?.Pending is not null && hut.Actor == finish.Step.Owner
            && hut.Unit == finish.Movement.Unit && hut.Point == finish.Step.To)
        {
            return;
        }

        if (finish.Phase == MovementCompletionPhase.Capture && !finish.Inputs.HasHut
            && finish.Capture is { Phase: CityCapturePhase.Production, Production.Phase: CaptureProductionPhase.Window } capture
            && capture.Production.Window is not null && capture.Center == finish.Step.To
            && capture.OldOwner == finish.Step.DestinationOwner
            && finish.Finishing == finish.Movement.Unit)
        {
            return;
        }

        throw new ArgumentException("Only hut government choices and required capture city windows have arrival checkpoints");
    }
    public sealed partial class Operation
    {
        public bool CanCaptureArrival
        {
            get
            {
                if (disposed || faulted || advancing || Completed || !parent.World.UnitMovementActive || Finish?.CanCapture != true)
                {
                    return false;
                }

                try
                { ValidateArrival(new(Finish.Capture(), new(failures.Select(error => error.Message)))); return true; }
                catch (ArgumentException) { return false; }
            }
        }
        public MovementArrivalState CaptureArrival()
        {
            if (!CanCaptureArrival)
            {
                throw new InvalidOperationException("Movement is not at a supported arrival boundary");
            }

            return new(Finish!.Capture(), new(failures.Select(error => error.Message)));
        }
        internal Operation(MovementDispatcher parent, MovementArrivalState saved)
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
