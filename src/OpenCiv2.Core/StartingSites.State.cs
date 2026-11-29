using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public sealed record StartingSiteSearchState(int Civilization, OwnedList<int> CityCounts, string Call,
    int Attempts, uint ChoiceEpoch, StartingSite? Result);

public sealed partial class StartingSiteSearch
{
    public bool CanCapture => !advancing && !faulted;
    public StartingSiteSearchState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Site search has no checkpoint boundary"); }
        return new(civilization, new(capturedCityCounts), call, attempts, choiceEpoch, Result);
    }
    public static void ValidateState(StartingSiteSearchState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Civilization is < 0 or >= EntityLimits.Civilizations || string.IsNullOrEmpty(saved.Call)
            || saved.CityCounts is null || saved.CityCounts.Count != MapLimits.Regions
            || saved.Result is { } result && result.Attempts != saved.Attempts)
        { throw new ArgumentException("Invalid starting-site checkpoint"); }
    }
    public static StartingSiteSearch Restore(GameState world, GameplayRandom random, StartingSiteSearchState saved)
    {
        ValidateState(saved);
        var search = new StartingSiteSearch(world, saved.Civilization, saved.CityCounts.ToArray(), random, saved.Call)
        { attempts = saved.Attempts, choiceEpoch = saved.ChoiceEpoch, Result = saved.Result };
        if (saved.Result is { } result && !world.Map.Geometry.InBounds(result.Position))
        { throw new ArgumentException("Starting-site result has no map backing"); }
        return search;
    }
}
