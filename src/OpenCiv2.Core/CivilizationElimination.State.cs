using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum EliminationCheckPhase { Initial, Units, OwnUnit, ForeignSpy, Creation, Completed }
public abstract record CivilizationEliminationFrame(string Call);
public sealed record EliminationCheckFrame(int Civilization, int Killer, string Call,
    EliminationCheckPhase Phase = EliminationCheckPhase.Initial, int Next = -1, int? Result = null,
    CivilizationCreationState? Creation = null) : CivilizationEliminationFrame(Call);
public sealed record EliminationDeletionFrame(string Call, UnitDeletionCheckpoint Deletion) : CivilizationEliminationFrame(Call);
public sealed record EliminationLossFrame(string Call, UnitLossState Loss) : CivilizationEliminationFrame(Call);
public sealed record EliminationCityFrame(string Call, CityRemovalState City) : CivilizationEliminationFrame(Call);
public sealed record EliminationEscapeFrame(string Call, SpyEscapeState Escape,
    EspionageIncidentState? Incident = null, bool Completed = false) : CivilizationEliminationFrame(Call);
/// <summary>V01 §6: root-to-leaf frames, actual lower children and completed presentation failures.</summary>
public sealed record CivilizationEliminationState(int CandidateBudget, OwnedList<CivilizationEliminationFrame> Frames,
    int? Result, OwnedList<string> PresentationFailures);

public sealed partial class CivilizationElimination
{
    /// <summary>Restore without running accepted effects. A saved recreation requires an inert restore factory;
    /// the ordinary recreation-entry callback is not invoked again. Loss/removal services are needed only by their frames.</summary>
    public Operation Restore(CivilizationEliminationState saved, EspionageIncidents incidents,
        UnitLoss? loss = null, CityRemoval? removal = null,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        return Operation.Restore(this, saved, incidents, loss, removal, restoreCreation);
    }
    public static void ValidateState(CivilizationEliminationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.CandidateBudget <= 0 || saved.Frames is null || saved.Frames.Count == 0 || saved.Result is not (null or 0 or 1)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null))
        {
            throw new ArgumentException("Invalid elimination checkpoint");
        }

        for (int i = 0; i < saved.Frames.Count; ++i)
        {
            var frame = saved.Frames[i];
            ValidateFrame(frame);
            if (i > 0)
            {
                ValidateChild(saved.Frames[i - 1], frame);
            }

            if (FrameResult(frame) is not null && (i != 0 || saved.Frames.Count != 1 || saved.Result != FrameResult(frame)))
            {
                throw new ArgumentException("Completed elimination frame cannot retain descendants");
            }
        }
        var leaf = saved.Frames[^1];
        if (saved.Result != FrameResult(saved.Frames[0])
            || saved.Result is null && !WaitingLeaf(leaf, saved.Frames.Count == 1))
        {
            throw new ArgumentException("Elimination result and leaf boundary disagree");
        }
    }
    private static int? FrameResult(CivilizationEliminationFrame frame) => frame switch
    {
        EliminationCheckFrame check => check.Result,
        EliminationDeletionFrame { Deletion.Phase: UnitDeletionPhase.Completed } => 1,
        EliminationLossFrame { Loss.Phase: UnitLossPhase.Completed } => 1,
        EliminationCityFrame { City.Phase: CityRemovalPhase.Completed } => 1,
        EliminationEscapeFrame { Completed: true } escape => escape.Escape.Result!.Lost ? 1 : 0,
        _ => null
    };
    private static bool WaitingLeaf(CivilizationEliminationFrame frame, bool root) => frame switch
    {
        EliminationCheckFrame { Phase: EliminationCheckPhase.Creation } => true,
        EliminationEscapeFrame { Incident: not null } => true,
        EliminationCheckFrame { Phase: EliminationCheckPhase.Initial } => root,
        EliminationDeletionFrame { Deletion.Phase: UnitDeletionPhase.Initial } => root,
        EliminationLossFrame { Loss.Phase: UnitLossPhase.Initial } => root,
        EliminationCityFrame { City.Phase: CityRemovalPhase.Initial } => root,
        EliminationEscapeFrame { Escape.Phase: SpyEscapePhase.Initial } => root,
        _ => false
    };
    private static void ValidateFrame(CivilizationEliminationFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (frame is not EliminationCheckFrame { Civilization: 0 } && string.IsNullOrEmpty(frame.Call))
        {
            throw new ArgumentException("Elimination frame needs its call identity");
        }

        switch (frame)
        {
            case EliminationCheckFrame check:
                bool waiting = check.Phase is EliminationCheckPhase.OwnUnit or EliminationCheckPhase.ForeignSpy;
                if (check.Civilization is < 0 or >= EntityLimits.Civilizations || !Enum.IsDefined(check.Phase)
                    || check.Phase == EliminationCheckPhase.Units || check.Result is not (null or 0 or 1)
                    || (check.Phase == EliminationCheckPhase.Completed) != (check.Result is not null)
                    || (check.Phase == EliminationCheckPhase.Creation) != (check.Creation is not null)
                    || waiting && (check.Next < -1 || check.Next >= EntityLimits.Units - 1) || !waiting && check.Next != -1
                    || check.Civilization == 0 && (check.Phase is not (EliminationCheckPhase.Initial or EliminationCheckPhase.Completed) || check.Result == 1))
                {
                    throw new ArgumentException("Invalid destruction-check frame");
                }

                if (check.Creation is { } creation)
                {
                    CivilizationCreation.ValidateState(creation);
                    if (creation.Civilization != check.Civilization || creation.Phase is CivilizationCreationPhase.Initial or CivilizationCreationPhase.Completed)
                    {
                        throw new ArgumentException("Elimination recreation child disagrees");
                    }
                }
                break;
            case EliminationDeletionFrame basic:
                UnitDeletion.ValidateState(basic.Deletion);
                break;
            case EliminationLossFrame loss:
                UnitLoss.ValidateState(loss.Loss);
                break;
            case EliminationCityFrame city:
                CityRemoval.ValidateState(city.City);
                break;
            case EliminationEscapeFrame escape:
                SpyEscape.ValidateState(escape.Escape);
                if (escape.Escape.Call != escape.Call || escape.Completed && (escape.Escape.Phase != SpyEscapePhase.Completed || escape.Incident is not null)
                    || !escape.Completed && (escape.Escape.Phase == SpyEscapePhase.Completed) != (escape.Incident is not null))
                {
                    throw new ArgumentException("Elimination escape phase disagrees");
                }

                if (escape.Incident is { } incident)
                {
                    EspionageIncidents.ValidateState(incident);
                    if (escape.Escape.Result?.Incident is not { } request || request.Actor != incident.Actor || request.Victim != incident.Victim
                        || incident.Call != escape.Call + "/incident" || incident.Phase != EspionageIncidentPhase.Pretext)
                    {
                        throw new ArgumentException("Elimination escape incident disagrees");
                    }
                }
                break;
            default:
                throw new ArgumentException("Unknown elimination frame");
        }
    }
    private static CivilizationCheck? PendingCheck(UnitLossState? state) => state?.Deletion?.Check ?? (state?.Child is { } child ? PendingCheck(child) : null);
    private static void ValidateChild(CivilizationEliminationFrame parent, CivilizationEliminationFrame child)
    {
        if (parent is EliminationCheckFrame { Phase: EliminationCheckPhase.OwnUnit } own
            && child is EliminationDeletionFrame basic && basic.Call == own.Call
            && basic.Deletion.Slot == own.Next + 1 && basic.Deletion.Notify)
        {
            return;
        }

        if (parent is EliminationCheckFrame { Phase: EliminationCheckPhase.ForeignSpy } spy
            && child is EliminationEscapeFrame escape && escape.Call == spy.Call + "/spy/" + (spy.Next + 1)
            && escape.Escape.Slot == spy.Next + 1 && escape.Escape.Mode == 0 && !escape.Escape.Caught && escape.Escape.Victim == spy.Civilization)
        {
            return;
        }

        CivilizationCheck? pending = parent switch
        {
            EliminationDeletionFrame deletion => deletion.Deletion.Check,
            EliminationLossFrame loss => PendingCheck(loss.Loss),
            EliminationCityFrame city => PendingCheck(city.City.Loss),
            EliminationEscapeFrame escaped => PendingCheck(escaped.Escape.Loss),
            _ => null
        };
        if (pending is { } check && child is EliminationCheckFrame nested && nested.Civilization == check.Owner && nested.Killer == check.Killer
            && nested.Call == parent.Call + "/unit/" + check.Unit + "/check")
        {
            return;
        }

        throw new ArgumentException("Elimination parent and child frames disagree");
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !synchronous && !disposed && !faulted && !advancing && frames.All(frame => frame.CanCapture);
        public CivilizationEliminationState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Lifecycle operation has no checkpoint boundary");
            }

            var saved = new CivilizationEliminationState(candidateBudget, new(frames.Select(frame => frame.Capture())), Result,
                new(presentationFailures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CivilizationElimination parent, CivilizationEliminationState saved, EspionageIncidents incidents,
            UnitLoss? loss, CityRemoval? removal, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, incidents, saved.CandidateBudget) { Result = saved.Result };
            try
            {
                foreach (var frame in saved.Frames)
                {
                    op.frames.Add(frame switch
                    {
                        EliminationCheckFrame check => new CheckFrame(check, check.Creation is { } creation ? BindCreation(creation, restoreCreation) : null),
                        EliminationDeletionFrame basic => new DeletionFrame(basic.Call, parent.Deletion.Restore(basic.Deletion)),
                        EliminationLossFrame lost => new LossFrame(lost.Call, (loss ?? throw new ArgumentException("Elimination restore needs its loss service")).Restore(lost.Loss)),
                        EliminationCityFrame city => new CityFrame(city.Call, (removal ?? throw new ArgumentException("Elimination restore needs its city service")).Restore(city.City)),
                        EliminationEscapeFrame escape => new EscapeFrame(escape.Call, parent.Escape.Restore(escape.Escape),
                            escape.Incident is { } incident ? incidents.Restore(incident) : null, escape.Completed),
                        _ => throw new ArgumentException("Unknown elimination frame")
                    });
                }
                op.presentationFailures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
        private static CivilizationCreation BindCreation(CivilizationCreationState saved, Func<CivilizationCreationState, CivilizationCreation>? restore)
        {
            var child = (restore ?? throw new ArgumentException("Elimination restore needs its recreation restorer"))(saved)
                ?? throw new ArgumentException("Recreation restorer returned no operation");
            try
            {
                if (!child.CanCapture || child.Capture() != saved)
                {
                    throw new ArgumentException("Restored recreation differs from its saved state");
                }

                return child;
            }
            catch { child.Dispose(); throw; }
        }
    }
}
