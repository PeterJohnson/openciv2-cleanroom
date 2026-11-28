using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

public static partial class NativeProcessCodec
{
    private static void Node(int depth, ref int nodes)
    {
        if (depth > MaximumConditionDepth || ++nodes > MaximumConditionNodes)
        { throw new InvalidDataException("Native condition tree exceeds its budget"); }
    }
    private static void Conditions(ByteWriter output, OwnedList<BoundRuleCondition>? values, int depth, ref int nodes)
    {
        Count(output, values?.Count ?? -1);
        if (values is not null)
        { foreach (var value in values) { Condition(output, value, depth, ref nodes); } }
    }
    private static OwnedList<BoundRuleCondition>? Conditions(ref ByteReader input, int depth, ref int nodes, bool extended)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        if (count > MaximumConditionNodes - nodes)
        { throw new InvalidDataException("Native condition count exceeds budget"); }
        var values = new BoundRuleCondition[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Condition(ref input, depth, ref nodes, extended); }
        return new(values);
    }
    private static void Condition(ByteWriter output, BoundRuleCondition? value, int depth, ref int nodes)
    {
        Node(depth, ref nodes);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32((int)value.Fact);
        output.I32(value.Reference);
        Text(output, value.Identity);
        Conditions(output, value.Children, depth + 1, ref nodes);
        if (value.Fact is RuleFact.ScenarioEquals or RuleFact.ScenarioAtLeast)
        {
            if (value.ScenarioValue is null)
            { throw new InvalidDataException("Scenario condition requires a scalar"); }
            value.ScenarioValue.Validate();
            NativeScenarioVariableCodec.WriteValue(output, value.ScenarioValue);
        }
    }
    private static BoundRuleCondition Condition(ref ByteReader input, int depth, ref int nodes, bool extended)
    {
        Node(depth, ref nodes);
        if (!Flag(ref input))
        { return null!; }
        var fact = (RuleFact)input.I32();
        int reference = input.I32();
        string? identity = Text(ref input);
        var children = Conditions(ref input, depth + 1, ref nodes, extended)!;
        if (fact is RuleFact.ScenarioEquals or RuleFact.ScenarioAtLeast)
        {
            if (!extended)
            { throw new InvalidDataException("Scenario conditions require native process version 2"); }
            return new(fact, reference, identity, children) { ScenarioValue = NativeScenarioVariableCodec.ReadValue(ref input) };
        }
        return new(fact, reference, identity, children);
    }
    private static void WriteBehaviors(ByteWriter output, BoundRuleBehaviors? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        int nodes = 0;
        Conditions(output, value.Requirements, 1, ref nodes);
        Count(output, value.Buildings?.Count ?? -1);
        if (value.Buildings is not null)
        {
            foreach (var building in value.Buildings)
            {
                Flag(output, building is not null);
                if (building is null)
                { continue; }
                Condition(output, building.Location, 1, ref nodes);
                Condition(output, building.Dependencies, 1, ref nodes);
                Condition(output, building.Plant, 1, ref nodes);
            }
        }
        Count(output, value.Modifiers?.Count ?? -1);
        if (value.Modifiers is not null)
        {
            foreach (var modifier in value.Modifiers)
            {
                Flag(output, modifier is not null);
                if (modifier is null)
                { continue; }
                Condition(output, modifier.When, 1, ref nodes);
                output.I32(modifier.Then);
                output.I32(modifier.Otherwise);
            }
        }
    }
    private static BoundRuleBehaviors ReadBehaviors(ref ByteReader input, bool extended)
    {
        if (!Flag(ref input))
        { return null!; }
        int nodes = 0;
        var requirements = Conditions(ref input, 1, ref nodes, extended);
        int count = Count(ref input);
        BoundBuildingBehavior[]? buildings = count == -1 ? null : new BoundBuildingBehavior[count];
        if (buildings is not null)
        {
            for (int i = 0; i < buildings.Length; ++i)
            {
                if (!Flag(ref input))
                { buildings[i] = null!; continue; }
                buildings[i] = new(Condition(ref input, 1, ref nodes, extended), Condition(ref input, 1, ref nodes, extended), Condition(ref input, 1, ref nodes, extended));
            }
        }
        count = Count(ref input);
        BoundRuleOperand[]? modifiers = count == -1 ? null : new BoundRuleOperand[count];
        if (modifiers is not null)
        {
            for (int i = 0; i < modifiers.Length; ++i)
            {
                if (!Flag(ref input))
                { modifiers[i] = null!; continue; }
                modifiers[i] = new(Condition(ref input, 1, ref nodes, extended), input.I32(), input.I32());
            }
        }
        return new(requirements!, buildings is null ? null! : new(buildings), modifiers is null ? null! : new(modifiers));
    }
}
