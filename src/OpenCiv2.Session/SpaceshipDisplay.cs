using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>Observer-owned P07 display associated with the issued V07 question. No report recalculation on repaint.</summary>
public sealed record SpaceshipDisplay(string Title, SpaceshipReport Ship, OwnedList<short> Previous, string? Arrival)
{
    private static readonly ConditionalWeakTable<InteractionSpec, SpaceshipDisplay> reports = new();
    internal static void Attach(OperationContext context, InteractionSpec prompt, SpaceshipReport ship, OwnedList<short> previous)
    {
        int owner = ship.Civilization;
        reports.Add(prompt, new($"{OutcomeText.Leader(context, owner)}  ·  {OutcomeText.Plural(context, owner)}", ship, previous,
            ship.Launched ? OutcomeText.Date(context.World, ship.ArrivalYear) : null));
    }
    public static SpaceshipDisplay? Read(InteractionSpec prompt) => reports.TryGetValue(prompt, out var display) ? display : null;
}
