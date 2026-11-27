using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void CalculationRuntime()
    {
        var signature = new RuleCalculationSignature("calculation-test", RuleCalculationSite.BuildingUpkeep, "run",
            new([new("size", RuleHookValueKind.Integer), new("unused", RuleHookValueKind.Integer)]));
        LuaRuleCalculation Program(string body, RuleCalculationSite? site = null) => new(signature with { Site = site ?? signature.Site },
            "return {run=function(ctx,builtin) " + body + " end}");
        int reads = 0, builtins = 0;
        RuleHookValue Read(int index)
        {
            Check(index == 0, "Unused input evaluated eagerly"); ++reads;
            return RuleHookValue.Integer(16);
        }
        OwnedList<int> Builtin() { ++builtins; return new([3]); }
        void Fault(Action run, string code)
        {
            try { run(); }
            catch (RuleHookException e) { Check(e.Code == code, $"Expected {code}, got {e.Code}"); return; }
            throw new InvalidOperationException("Missing calculation fault: " + code);
        }
        Check(Program("return ctx.size/8").Invoke(Read, Builtin)[0] == 2);
        Check(reads == 1 && builtins == 0);
        Check(Program("return builtin()+ctx.size/8").Invoke(Read, Builtin)[0] == 5);
        Check(builtins == 1);
        var fresh = new LuaRuleCalculation(signature, "local n=0; return {run=function(ctx,builtin) n=n+1; return n end}");
        for (int i = 0; i < 8; ++i) Check(fresh.Invoke(Read, Builtin)[0] == 1);
        Fault(() => Program("builtin(); pcall(builtin); return 0").Invoke(Read, Builtin), "builtin_call_limit");
        Fault(() => Program("pcall(function() ctx.size=1 end); return 0").Invoke(Read, Builtin), "readonly_input");
        Fault(() => Program("return ctx.unknown").Invoke(Read, Builtin), "undeclared_input");
        Fault(() => Program("pcall(function() while true do end end); return 0").Invoke(Read, Builtin), "instruction_budget");
        Fault(() => Program("pcall(function() local t={}; t[257]=1 end); return 0").Invoke(Read, Builtin), "table_index_budget");
        Fault(() => Program("local t={}; for i=1,1000 do t.x=i end return 0").Invoke(Read, Builtin), "table_write_budget");
        Fault(() => Program("local function f() return f() end return f()").Invoke(Read, Builtin), "call_budget");
        Fault(() => Program("pcall(builtin); return 0").Invoke(Read, () => throw new InvalidOperationException("private data")), "builtin_error");
        Fault(() => Program("pcall(function() return ctx.size end); return 0").Invoke(_ => throw new InvalidOperationException("private data"), Builtin), "input_error");
        Fault(() => Program("pcall(builtin); return 0").Invoke(Read, () => throw new RuleHookException("nested", "child", "provider_result")), "provider_result");
        foreach (string result in new[] { "1.5", "1/0", "0/0", "2147483648" })
            Fault(() => Program("return " + result).Invoke(Read, Builtin), "result_range");
        Fault(() => Program("return {}").Invoke(Read, Builtin), "result_type");
        Fault(() => Program("return 1,2").Invoke(Read, Builtin), "result_shape");
        Fault(() => Program("return {facilities=1}", RuleCalculationSite.CityBuildingContent).Invoke(Read, Builtin), "result_type");
        var happy = new OwnedList<int>([2, 1, 0, 99, 0, 1, 2, 2, 2, 3, 2, 1, 1, 1, 0, 0, 0, 0, 0]);
        Check(Program("return builtin()", RuleCalculationSite.CityHappiness).Invoke(Read, () => happy).SequenceEqual(happy));
        Fault(() => Program("local r=builtin(); r.history_happy[5]=256; return r", RuleCalculationSite.CityHappiness).Invoke(Read, () => happy), "result_range");
        Fault(() => Program("local r=builtin(); r.history_unhappy=nil; return r", RuleCalculationSite.CityHappiness).Invoke(Read, () => happy), "result_shape");
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        Fault(() => Program("return 0").Invoke(Read, Builtin, cancelled.Token), "cancelled");
        // Whole functions exceed the old tiny-expression token cap but remain bounded.
        Check(Program(string.Concat(Enumerable.Repeat("do local x=1 end;", 60)) + "return 1").Invoke(Read, Builtin)[0] == 1);
        Fault(() => Program(new string(' ', 16385)), "source_budget");
        foreach (string name in new[] { "os", "io", "load", "require", "game", "math.random", "coroutine" })
            Check(Program($"assert({name}==nil); return 0").Invoke(Read, Builtin)[0] == 0);
        OpenCiv2.FoundationCases.FoundationSuite.CalculationFailures(new LuaRuleHookCompiler());
    }
}
