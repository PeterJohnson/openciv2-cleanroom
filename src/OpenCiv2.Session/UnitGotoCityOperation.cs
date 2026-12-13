using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

/// <summary>U04 city list. Unlike a coordinate order, selection only assigns the order.</summary>
internal sealed class UnitGotoCityOperation : IContinuation
{
    private const int Toggle = -2;
    private readonly UnitTarget target;
    private readonly ParticipantId recipient;
    private readonly UnitGotoCities cities;
    private bool showAll;
    private InteractionSpec? prompt;

    internal UnitGotoCityOperation(OperationContext context, UnitTarget target, Func<int, ParticipantId> participant)
    {
        this.target = target;
        ref readonly var unit = ref context.World.Entities.Units.At(target.Slot);
        var owner = unit.Owner;
        recipient = participant(owner.Value);
        cities = new(context.World, context.Process.Rules.Definitions, target);
    }

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        var world = context.World;
        var rules = context.Process.Rules.Definitions;
        ref var unit = ref world.Entities.Units.At(target.Slot);
        if (input.Kind is OperationInputKind.Timeout or OperationInputKind.Cancel)
        {
            return new();
        }

        if (prompt is not null && input.Kind == OperationInputKind.Choice && input.Choice is int choice)
        {
            if (choice == Toggle)
            {
                showAll = !showAll;
                prompt = null;
            }
            else
            {
                if (choice < 0)
                {
                    return new();
                }

                unit.Orders = UnitOrder.GoTo;
                unit.Destination = world.Entities.Cities.At(new((ushort)choice)).Position;
                context.Effect("unit.goto-city", new([new("unit", new CommandValue.Unit(target)), new("x", new CommandValue.Integer(unit.Destination.X)), new("y", new CommandValue.Integer(unit.Destination.Y))]));
                return new();
            }
        }
        if (prompt is null)
        {
            var options = cities.Candidates(world, rules, showAll);
            if (options.Count == 0 && !showAll)
            {
                showAll = true;
                options = cities.Candidates(world, rules, showAll);
            }
            if (options.Count == 0)
            {
                return new();
            }

            options.Add(new(Toggle, showAll ? "Show own cities" : "Show all known cities"));
            options.Add(new(-1, "Cancel"));
            var label = RuleText.Display(rules.Units[unit.Type.Value].Identity.Name);
            prompt = new($"Go to city  ·  {label} ({cities.Origin.X}, {cities.Origin.Y})", recipient, new CommandValue.Unit(target),
                new(options.Select(o => o.Value)))
            { Options = new(options), UnitLayout = UnitChoiceLayout.Destination };
        }
        return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
    }

    public void Dispose() { }
}
