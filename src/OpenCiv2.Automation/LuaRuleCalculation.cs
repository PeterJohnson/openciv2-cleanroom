using Lua;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Automation;

/// <summary>Whole calculations use the same guarded interpreter, with a versioned larger
/// source/execution profile, lazy inputs and one explicit call to the built-in calculation.</summary>
public sealed class LuaRuleCalculation : IRuleCalculationProgram
{
    private readonly LuaRuleRuntime runtime;
    public RuleCalculationSignature Signature { get; }
    public LuaRuleCalculation(RuleCalculationSignature signature, string source)
    {
        Signature = signature;
        runtime = new(new(signature.Id, RuleCalculationApi.Name(signature.Site), signature.Export,
            RuleHookValueKind.Integer, int.MinValue, int.MaxValue, signature.Fields), source, calculation: true);
    }

    public OwnedList<int> Invoke(Func<int, RuleHookValue> read, Func<OwnedList<int>> builtin,
        CancellationToken cancellationToken = default) => runtime.Run(read, result =>
        {
            if (result.Length != 1)
            {
                throw Fault("result_shape");
            }

            if (Signature.Site == RuleCalculationSite.BuildingUpkeep)
            {
                return new OwnedList<int>([Integer(result[0], int.MinValue, int.MaxValue, Fault)]);
            }

            if (result[0].Type != LuaValueType.Table)
            {
                throw Fault("result_type");
            }

            var table = result[0].Read<LuaTable>();
            var values = new int[RuleCalculationApi.ResultCount(Signature.Site)];
            var names = Names(Signature.Site);
            for (int i = 0; i < names.Length; ++i)
            {
                values[i] = Integer(table[names[i]], int.MinValue, int.MaxValue, Fault);
            }

            if (Signature.Site == RuleCalculationSite.CityHappiness)
            {
                for (int group = 0; group < 3; ++group)
                {
                    var value = table[Histories[group]];
                    if (value.Type != LuaValueType.Table)
                    {
                        throw Fault("result_shape");
                    }

                    var stages = value.Read<LuaTable>();
                    for (int stage = 0; stage < 5; ++stage)
                    {
                        values[4 + group * 5 + stage] = Integer(stages[stage + 1], 0, 255, Fault);
                    }
                }
            }
            return new(values);
        }, () => ToLua(builtin()), cancellationToken);

    private LuaValue ToLua(OwnedList<int> result)
    {
        if (result.Count != RuleCalculationApi.ResultCount(Signature.Site))
        {
            throw Fault("builtin_result");
        }

        if (Signature.Site == RuleCalculationSite.BuildingUpkeep)
        {
            return result[0];
        }

        var table = new LuaTable();
        var names = Names(Signature.Site);
        for (int i = 0; i < names.Length; ++i)
        {
            table[names[i]] = result[i];
        }

        if (Signature.Site == RuleCalculationSite.CityHappiness)
        {
            for (int group = 0; group < 3; ++group)
            {
                var history = new LuaTable();
                for (int stage = 0; stage < 5; ++stage)
                {
                    history[stage + 1] = result[4 + group * 5 + stage];
                }

                table[Histories[group]] = history;
            }
        }

        return table;
    }
    private static readonly string[] Content = ["facilities", "wonders"];
    private static readonly string[] Mood = ["happy", "unhappy", "excess_unhappy", "martial_law"];
    private static readonly string[] Histories = ["history_happy", "history_unhappy", "history_excess"];
    private static string[] Names(RuleCalculationSite site) => site == RuleCalculationSite.CityBuildingContent ? Content : Mood;
    internal static int Integer(LuaValue value, int minimum, int maximum, Func<string, RuleHookException> fault)
    {
        if (value.Type != LuaValueType.Number)
        {
            throw fault("result_type");
        }

        double number = value.Read<double>();
        if (!double.IsFinite(number) || Math.Truncate(number) != number || number < minimum || number > maximum)
        {
            throw fault("result_range");
        }

        return (int)number;
    }
    private RuleHookException Fault(string code) => new(Signature.Id, RuleCalculationApi.Name(Signature.Site), code);
}
