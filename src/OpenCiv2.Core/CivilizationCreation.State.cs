using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum CivilizationCreationPhase { Initial, Catchup, Search, FirstUnit, SecondUnit, Defender, Completed }
public sealed record CivilizationCreationState(int Civilization, StartingPositions Hints, string Call,
    CivilizationCreationPhase Phase, short OldTribe, int Blocked, bool RestoreAlive, int Advance,
    OwnedList<int>? RegionalCounts, StartingSiteSearchState? Search, StartingSite? Site,
    ResearchGrantState? Grant, UnitCreationState? Unit, int? Result, OwnedList<string> PresentationFailures);

public sealed partial class CivilizationCreation
{
    public bool CanCapture => !faulted && !disposed && !advancing && (search?.CanCapture ?? true)
        && (grant?.CanCapture ?? true) && (unit?.CanCapture ?? true);
    public CivilizationCreationState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Civilization creation has no checkpoint boundary"); }
        var saved = new CivilizationCreationState(civilization, hints, call, phase, oldTribe, blocked, restoreAlive, advance,
            regionalCounts is null ? null : new(regionalCounts), search?.Capture(), Site, grant?.Capture(), unit?.Capture(), Result,
            new(presentationFailures.Select(error => error.Message)));
        ValidateState(saved);
        return saved;
    }
    /// <summary>Bind a saved operation to this factory's world, RNG and services. Does not advance either operation.</summary>
    public CivilizationCreation Restore(CivilizationCreationState saved)
    {
        ValidateState(saved);
        if (saved.Civilization != civilization || saved.Call != call)
        { throw new ArgumentException("Civilization creation identity changed"); }
        var restored = new CivilizationCreation(world, process, civilization, saved.Hints, random, call, services)
        {
            phase = saved.Phase,
            oldTribe = saved.OldTribe,
            blocked = saved.Blocked,
            restoreAlive = saved.RestoreAlive,
            advance = saved.Advance,
            regionalCounts = saved.RegionalCounts?.ToArray(),
            Site = saved.Site,
            Result = saved.Result
        };
        if (saved.Search is { } site)
        { restored.search = StartingSiteSearch.Restore(world, random, site); }
        if (saved.Site is { } placed && !world.Map.Geometry.InBounds(placed.Position))
        { throw new ArgumentException("Creation site has no map backing"); }
        if (saved.Grant is { } research)
        {
            restored.grant = (services.CatchupResearch ?? throw new ArgumentException("Creation needs its retained grant service")).Restore(research);
            restored.Pending = restored.grant.Pending;
        }
        if (saved.Unit is { } creation)
        {
            restored.unit = services.Units.Restore(creation);
            restored.Pending = restored.unit.Pending is { } contact ? new LifecycleContact(contact) : null;
        }
        restored.presentationFailures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
        return restored;
    }
    public static void ValidateState(CivilizationCreationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        bool catchup = saved.Phase == CivilizationCreationPhase.Catchup;
        bool placing = saved.Phase is CivilizationCreationPhase.FirstUnit or CivilizationCreationPhase.SecondUnit or CivilizationCreationPhase.Defender;
        if (saved.Civilization is < 0 or >= EntityLimits.Civilizations || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || saved.Blocked is < 0 or > 255 || saved.Result is not (null or -1 or 0 or 1)
            || (saved.Phase == CivilizationCreationPhase.Completed) != (saved.Result is not null)
            || catchup != (saved.RegionalCounts is not null) || catchup != (saved.Grant is not null) || placing != (saved.Unit is not null)
            || catchup && (saved.RegionalCounts!.Count != MapLimits.Regions || saved.Advance is < 0 or >= RuleLimits.Advances - 1 || saved.Blocked != 0)
            || !catchup && (saved.RestoreAlive || saved.Advance != 0)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase == CivilizationCreationPhase.Initial && (saved.OldTribe != 0 || saved.Blocked != 0 || saved.PresentationFailures.Count != 0)
            || saved.Phase is CivilizationCreationPhase.Initial or CivilizationCreationPhase.Catchup && (saved.Search is not null || saved.Site is not null)
            || (saved.Phase == CivilizationCreationPhase.Search || placing) && saved.Search is null
            || (saved.Search?.Result is not null) != (saved.Site is not null)
            || saved.Phase == CivilizationCreationPhase.Search && saved.Site is not null
            || saved.Phase == CivilizationCreationPhase.Completed && saved.Search is { Result: null })
        { throw new ArgumentException("Invalid civilization creation checkpoint"); }
        if (saved.Search is { } search)
        {
            StartingSiteSearch.ValidateState(search);
            if (search.Civilization != saved.Civilization || search.Call != saved.Call + "/site"
                || saved.Site is { } site && site.Attempts != 0 && site != search.Result)
            { throw new ArgumentException("Creation site search disagrees with its parent"); }
        }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (grant.Civilization != saved.Civilization || grant.Source != saved.Civilization || grant.Advance != saved.Advance
                || grant.SkipPedia || grant.Call != saved.Call + "/catch-up/" + saved.Advance
                || grant.Phase is ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            { throw new ArgumentException("Creation catch-up grant disagrees with its parent"); }
        }
        if (saved.Unit is { } unit)
        {
            UnitCreation.ValidateState(unit);
            if (saved.Site is null || unit.Owner.Value != saved.Civilization || unit.Type.Value != (saved.Phase == CivilizationCreationPhase.Defender ? 3 : 0)
                || unit.Position != saved.Site.Value.Position || unit.Call != saved.Call + "/placement/" + PlacementName(saved.Phase)
                || unit.Phase != UnitCreationPhase.Revelation)
            { throw new ArgumentException("Creation placement child disagrees with its parent"); }
        }
    }
}
