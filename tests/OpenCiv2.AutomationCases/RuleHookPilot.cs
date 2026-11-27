using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.AutomationCases;

public sealed record RuleHookMeasurement(string Name, int Calls, double Milliseconds, long AllocatedBytes, int Outcomes);
public sealed record RuleHookPilotReport(string Format, string Profile, RuleHookMeasurement[] Measurements, CompiledInputs[] Build)
{
    public string Json() => JsonSerializer.Serialize(this, RuleHookPilotJson.Default.RuleHookPilotReport);
}

/// <summary>Runtime-only pilot measurements; deliberately not a full-turn/AI/UI qualification.</summary>
public static class RuleHookPilot
{
    public static RuleHookPilotReport Measure(Assembly host)
    {
        var signature = new RuleHookSignature("pilot", "city.colosseum", "run", RuleHookValueKind.Integer, 0, 2,
            new([new("size", RuleHookValueKind.Integer), new("known", RuleHookValueKind.Boolean)]));
        const string source = "return {run=function(ctx) if not ctx.known then return 0 end " +
            "return math.max(0,math.min(2,math.floor(ctx.size/8))) end}";
        var inputs = new OwnedList<RuleHookValue>([RuleHookValue.Integer(16), RuleHookValue.Boolean(true)]);
        var rows = new List<RuleHookMeasurement>();
        LuaRuleHook? hook = null;
        Measure("cold-compile", 1, () => { hook = new(signature, source); return 1; });
        Measure("cold-invoke", 1, () => hook!.Invoke(inputs).Value);
        Measure("repeated-invoke", 1000, () => hook!.Invoke(inputs).Value);
        // Same deterministic limits as ordinary pilot calls, including module execution.
        foreach (var (name, body, code) in new[]
        {
            ("nested-table-budget", "local t={}; while true do t={t,t,t,t} end", "table_budget"),
            ("closure-table-budget", "local t={}; local n=0; while true do n=n+1; t[n]=function() return n end end", "closure_budget"),
            ("caught-error-budget", "while true do pcall(function() error('bounded') end) end", "call_budget"),
            ("collision-read-budget", "local t={}; local d=2^-20+2^-52; for i=1,250 do t[1+i*d]=i end " +
                "local a,b; while true do a=t[1+d]; b=t[1+250*d] end", "instruction_budget")
        })
        {
            var adversary = new LuaRuleHook(signature, "return {run=function(ctx) " + body + " end}");
            Measure(name, 8, () =>
            {
                try { adversary.Invoke(inputs); }
                catch (RuleHookException error) when (error.Code == code) { return 1; }
                throw new InvalidOperationException("Allocation adversary did not stop at its resource bound");
            });
        }
        // Bounded probes for host work that a simple instruction count underestimates.
        // The growth probe deliberately stops at 131,072 slots even before a guard exists.
        foreach (var (name, body) in new[]
        {
            ("array-growth", "local t={}; t[1]=1; local n=8; for i=1,14 do t[n+1]=1; n=n*2 end return 1"),
            ("numeric-hash-collisions", "local t={}; for i=1,250 do t[1+i*(2^-20+2^-52)]=i end return 1")
        })
        {
            var adversary = new LuaRuleHook(signature, "return {run=function(ctx) " + body + " end}");
            Measure(name, 8, () =>
            {
                try { return adversary.Invoke(inputs).Value; }
                catch (RuleHookException error) when (name == "array-growth" && error.Code == "table_index_budget") { return 1; }
            });
        }
        return new("openciv2-rule-hook-pilot/1", LuaRuleHook.Profile, rows.ToArray(),
            new[] { typeof(OwnedList<>).Assembly, typeof(RuleHookSignature).Assembly, typeof(LuaRuleHook).Assembly,
                typeof(RuleHookPilot).Assembly, host }.Select(BuildIdentity.Read).ToArray());

        void Measure(string name, int calls, Func<int> invoke)
        {
            long allocated = GC.GetAllocatedBytesForCurrentThread(), started = Stopwatch.GetTimestamp();
            int outcomes = 0;
            for (int i = 0; i < calls; ++i) outcomes += invoke();
            rows.Add(new(name, calls, Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                GC.GetAllocatedBytesForCurrentThread() - allocated, outcomes));
        }
    }
}

[JsonSerializable(typeof(RuleHookPilotReport))]
internal partial class RuleHookPilotJson : JsonSerializerContext;
