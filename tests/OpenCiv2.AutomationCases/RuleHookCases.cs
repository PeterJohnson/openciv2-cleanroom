using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.AutomationCases;

// Specification-derived pilot cases: rule-customization.md, Pure Lua hooks.
// These do not qualify ordinary-game binding, replay or the final resource model.
public static partial class AutomationSuite
{
    private static RuleHookSignature NumericHook => new("test-bonus", "city.colosseum", "run", RuleHookValueKind.Integer,
        int.MinValue, int.MaxValue, new([new("size", RuleHookValueKind.Integer), new("known", RuleHookValueKind.Boolean)]));
    private static OwnedList<RuleHookValue> HookInputs(int size = 16, bool known = true) =>
        new([RuleHookValue.Integer(size), RuleHookValue.Boolean(known)]);
    private static LuaRuleHook Hook(string body, RuleHookSignature? signature = null) =>
        new(signature ?? NumericHook, "return { run=function(ctx) " + body + " end }");
    private static void HookFault(Action run, string code)
    {
        try { run(); }
        catch (RuleHookException error)
        {
            Check(error.Code == code, $"Expected {code}, got {error.Code}");
            Check(error.Hook == "test-bonus" && error.Site == "city.colosseum" && error.InnerException is null);
            Check(error.Message == $"Rule hook 'test-bonus' at 'city.colosseum': {code}");
            return;
        }
        throw new InvalidOperationException("Expected hook fault: " + code);
    }

    private static void PureHookValues()
    {
        var modifier = Hook("if not ctx.known then return 0 end return math.max(0, math.min(2, math.floor(ctx.size / 8)))");
        Check(modifier.Invoke(HookInputs()).Value == 2);
        Check(modifier.Invoke(HookInputs(7)).Value == 0);
        Check(modifier.Invoke(HookInputs(15)).Value == 1);
        Check(modifier.Invoke(HookInputs(16, false)).Value == 0);
        var predicate = Hook("return ctx.known and ctx.size >= 8", NumericHook with
        { Result = RuleHookValueKind.Boolean, Minimum = 0, Maximum = 1 });
        Check(predicate.Invoke(HookInputs()) == RuleHookValue.Boolean(true));
        Check(predicate.Invoke(HookInputs(7)) == RuleHookValue.Boolean(false));
        Check(predicate.Invoke(HookInputs(16, false)) == RuleHookValue.Boolean(false));
        Check(Hook("return ctx.size").Invoke(HookInputs(int.MinValue)).Value == int.MinValue);
        Check(Hook("return ctx.size").Invoke(HookInputs(int.MaxValue)).Value == int.MaxValue);
    }

    private static void PureHookIsolation()
    {
        const string source = "local count=0; local t={n=0}; return { run=function(ctx) " +
            "count=count+1; t.n=t.n+1; global=(global or 0)+1; math.n=(math.n or 0)+1; " +
            "local answer=count+t.n+global+math.n+math.floor(ctx.size/8); math.floor=nil; return answer end }";
        var hook = new LuaRuleHook(NumericHook, source);
        for (int i = 0; i < 64; ++i)
        {
            Check(hook.Invoke(HookInputs()).Value == 6, "Upvalue/global/library state leaked between invocations");
            if (i % 8 == 0) GC.Collect();
        }
        Check(new LuaRuleHook(NumericHook, source).Invoke(HookInputs()).Value == 6);
        HookFault(() => Hook("error(ctx.size)").Invoke(HookInputs(123456789)), "script_error");
        Check(hook.Invoke(HookInputs()).Value == 6, "A previous failure changed a later call");
        var mutable = new[] { RuleHookValue.Integer(16), RuleHookValue.Boolean(true) };
        var owned = new OwnedList<RuleHookValue>(mutable);
        mutable[0] = RuleHookValue.Integer(0);
        Check(hook.Invoke(owned).Value == 6);
    }

    private static void PureHookInputs()
    {
        HookFault(() => Hook("ctx.size=0; return 1").Invoke(HookInputs()), "readonly_input");
        HookFault(() => Hook("ctx.other=0; return 1").Invoke(HookInputs()), "readonly_input");
        HookFault(() => Hook("pcall(function() ctx.known=false end); return 1").Invoke(HookInputs()), "readonly_input");
        HookFault(() => Hook("return ctx.unknown").Invoke(HookInputs()), "undeclared_input");
        HookFault(() => Hook("return ctx[1]").Invoke(HookInputs()), "undeclared_input");
        HookFault(() => Hook("return ctx.size").Invoke(OwnedList<RuleHookValue>.Empty), "input_shape");
        HookFault(() => Hook("return ctx.size").Invoke(new([RuleHookValue.Boolean(true), RuleHookValue.Integer(1)])), "input_type");
        HookFault(() => Hook("return 1").Invoke(new([RuleHookValue.Integer(1), new(RuleHookValueKind.Boolean, 2)])), "input_type");
        foreach (string name in new[] { "io", "os", "package", "require", "load", "loadfile", "dofile", "collectgarbage", "debug",
            "coroutine", "print", "pairs", "next", "tostring", "rawset", "rawget", "getmetatable", "setmetatable", "string", "table",
            "_G", "_ENV.io", "math.random", "math.randomseed", "game" })
            Check(Hook($"assert({name} == nil); return 1").Invoke(HookInputs()).Value == 1, "Exposed capability: " + name);
    }

    private static void PureHookOutputs()
    {
        foreach (string result in new[] { "true", "false", "'1'", "nil", "{}", "function() end", "ctx" })
            HookFault(() => Hook("return " + result).Invoke(HookInputs()), "result_type");
        foreach (string result in new[] { "0/0", "1/0", "-1/0", "1.5", "2147483648", "-2147483649" })
            HookFault(() => Hook("return " + result).Invoke(HookInputs()), "result_range");
        HookFault(() => Hook("return").Invoke(HookInputs()), "result_shape");
        HookFault(() => Hook("return 1,2").Invoke(HookInputs()), "result_shape");
        HookFault(() => Hook("return 3", NumericHook with { Minimum = 0, Maximum = 2 }).Invoke(HookInputs()), "result_range");
        HookFault(() => Hook("return 1", NumericHook with { Result = RuleHookValueKind.Boolean, Minimum = 0, Maximum = 1 })
            .Invoke(HookInputs()), "result_type");
        HookFault(() => new LuaRuleHook(NumericHook, "return 1").Invoke(HookInputs()), "module_shape");
        HookFault(() => new LuaRuleHook(NumericHook, "return {}").Invoke(HookInputs()), "missing_export");
        HookFault(() => new LuaRuleHook(NumericHook, "error('private module text')").Invoke(HookInputs()), "script_error");
    }

    private static void PureHookBudgets()
    {
        HookFault(() => Hook("while true do end").Invoke(HookInputs()), "instruction_budget");
        HookFault(() => Hook("pcall(function() while true do end end); return 1").Invoke(HookInputs()), "instruction_budget");
        HookFault(() => new LuaRuleHook(NumericHook, "while true do end").Invoke(HookInputs()), "instruction_budget");
        HookFault(() => Hook("local function f() return 1+f() end return f()").Invoke(HookInputs()), "call_depth_budget");
        HookFault(() => Hook("local function f() pcall(f); return 1 end return f()").Invoke(HookInputs()), "call_depth_budget");
        HookFault(() => Hook("local function f() return f() end return f()").Invoke(HookInputs()), "call_budget");
        HookFault(() => Hook("local function f() return f() end pcall(f); return 1").Invoke(HookInputs()), "call_budget");
        HookFault(() => Hook("for i=1,1000 do math.floor(i) end return 1").Invoke(HookInputs()), "call_budget");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        HookFault(() => Hook("return 1").Invoke(HookInputs(), cancellation.Token), "cancelled");
        HookFault(() => Hook("return 'a' .. 'b'"), "source_profile");
        HookFault(() => new LuaRuleHook(NumericHook, "return {run=function(...) return 1 end}"), "source_profile");
        HookFault(() => Hook("return 1 " + new string(' ', LuaRuleHook.SourceBytes)), "source_budget");
        HookFault(() => Hook(string.Concat(Enumerable.Repeat("local x=1;", 100)) + "return 1"), "source_budget");
        HookFault(() => Hook("return " + new string('(', 20) + "1" + new string(')', 20)), "source_budget");
        HookFault(() => Hook("return " + string.Concat(Enumerable.Repeat("not ", 20)) + "true"), "source_budget");
        HookFault(() => Hook("local t={" + string.Join(",", Enumerable.Repeat("1", 65)) + "}; return 1"), "source_budget");
        HookFault(() => Hook("this is not lua"), "syntax");
        HookFault(() => Hook("return '\ud800'"), "source_encoding");
        // Allocation adversaries have deterministic pre-instruction limits;
        // tables/closures cannot escape the primitive result.
        HookFault(() => Hook("local t={}; t[2147483647]=1; return 1").Invoke(HookInputs()), "table_index_budget");
        HookFault(() => Hook("local t={}; while true do t={t,t,t,t} end").Invoke(HookInputs()), "table_budget");
        HookFault(() => Hook("local t={}; local n=0; while true do n=n+1; t[n]=function() return n end end")
            .Invoke(HookInputs()), "closure_budget");
        Check(Hook("return 1").Invoke(HookInputs()).Value == 1, "Resource failure poisoned subsequent calls");
    }

    private static void PureHookAdmission()
    {
        foreach (var signature in new[]
        {
            NumericHook with { Id = "private\ntext" }, NumericHook with { Site = "bad site" },
            NumericHook with { Export = "1invalid" }, NumericHook with { Minimum = 2, Maximum = 1 },
            NumericHook with { Result = (RuleHookValueKind)99 },
            NumericHook with { Result = RuleHookValueKind.Boolean },
            NumericHook with { Fields = new([new("n", RuleHookValueKind.Integer), new("n", RuleHookValueKind.Integer)]) },
            NumericHook with { Fields = new([new("n", (RuleHookValueKind)99)]) },
            NumericHook with { Fields = new(Enumerable.Range(0, 17).Select(i => new RuleHookField("n" + i, RuleHookValueKind.Integer))) }
        })
        {
            bool rejected = false;
            try { Hook("return 1", signature); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, "Invalid hook signature was admitted");
        }
        // Deep valid syntax near the admitted nesting bound exercises both native and WASM parsers.
        Check(Hook("return " + new string('(', 12) + "1" + new string(')', 12)).Invoke(HookInputs()).Value == 1);
        Check(Hook("return " + string.Join("+", Enumerable.Repeat("1", 100))).Invoke(HookInputs()).Value == 100);
    }

    private static void PureHookAllocationBounds()
    {
        // Exact boundaries include the module's table/export write/closure.
        Check(Hook("local t; for i=1,63 do t={} end return 1").Invoke(HookInputs()).Value == 1);
        HookFault(() => Hook("local t; for i=1,64 do t={} end return 1").Invoke(HookInputs()), "table_budget");
        Check(Hook("local f; for i=1,127 do f=function() return i end end return 1").Invoke(HookInputs()).Value == 1);
        HookFault(() => Hook("local f; for i=1,128 do f=function() return i end end return 1").Invoke(HookInputs()), "closure_budget");
        Check(Hook("local t={}; for i=1,255 do t[1]=i end return 1").Invoke(HookInputs()).Value == 1);
        HookFault(() => Hook("local t={}; for i=1,256 do t[1]=i end return 1").Invoke(HookInputs()), "table_write_budget");
        Check(Hook("local t={}; t[256]=1; return t[256]").Invoke(HookInputs()).Value == 1);
        foreach (string index in new[] { "257", "2147483647", "1e100", "1/0" })
            HookFault(() => Hook($"local t={{}}; t[{index}]=1; return 1").Invoke(HookInputs()), "table_index_budget");
        HookFault(() => Hook("local t={}; t[1]=1; local n=8; for i=1,30 do t[n+1]=1; n=n*2 end return 1")
            .Invoke(HookInputs()), "table_index_budget");
        // Dynamic keys, upvalues, globals and pcall use the same pre-write guard.
        HookFault(() => Hook("local t={}; t[ctx.size]=1; return 1").Invoke(HookInputs(257)), "table_index_budget");
        HookFault(() => new LuaRuleHook(NumericHook, "local t={}; return {run=function(ctx) t[257]=1; return 1 end}")
            .Invoke(HookInputs()), "table_index_budget");
        HookFault(() => Hook("_ENV[257]=1; return 1").Invoke(HookInputs()), "table_index_budget");
        HookFault(() => new LuaRuleHook(NumericHook, "_ENV[257]=1; return {run=function(ctx) return 1 end}")
            .Invoke(HookInputs()), "table_index_budget");
        HookFault(() => Hook("pcall(function() local t={}; t[257]=1 end); return 1").Invoke(HookInputs()), "table_index_budget");
        HookFault(() => new LuaRuleHook(NumericHook, "local t; for i=1,65 do t={} end return {run=function(ctx) return 1 end}")
            .Invoke(HookInputs()), "table_budget");
        // Array-list writes include multiple returns. These count values, not opcodes.
        Check(Hook("local function f() return 1,2,3 end local t={f()}; return t[3]").Invoke(HookInputs()).Value == 3);
        HookFault(() => Hook("local function f() return 1,2,3,4,5 end local t; for i=1,52 do t={f()} end return 1")
            .Invoke(HookInputs()), "table_write_budget");
        // Fractional and negative keys remain valid. Collision work is bounded by writes.
        Check(Hook("local t={}; t[-1e100]=1; t[256.5]=2; return t[-1e100]+t[256.5]").Invoke(HookInputs()).Value == 3);
        HookFault(() => Hook("local t={}; for i=1,300 do t[1+i*(2^-20+2^-52)]=i end return 1")
            .Invoke(HookInputs()), "table_write_budget");
        // Repeated reads of the oldest/newest colliding keys consume instructions
        // even when the script performs no further writes or allocations.
        HookFault(() => Hook("local t={}; local d=2^-20+2^-52; for i=1,250 do t[1+i*d]=i end " +
            "local a,b; while true do a=t[1+d]; b=t[1+250*d] end").Invoke(HookInputs()), "instruction_budget");
        Check(Hook("return 1").Invoke(HookInputs()).Value == 1);
    }
}
