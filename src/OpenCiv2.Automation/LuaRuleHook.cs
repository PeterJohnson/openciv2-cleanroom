using System.Text;
using Lua;
using Lua.CodeAnalysis.Syntax;
using Lua.Runtime;
using Lua.Standard;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Automation;

/// <summary>
/// Bounded numeric-hook pilot, separate from player tasks and selected through an explicit compiler.
/// Immutable compiled code is reused; all execution state, including module upvalues, is fresh.
/// Profile 2 uses deterministic operation limits; see docs/performance/rule-hooks.md.
/// These limits do not promise a per-invocation managed-heap cap or a wall-clock deadline.
/// </summary>
public sealed class LuaRuleHook : IRuleHookProgram
{
    public const string Profile = RuleHookApi.NumericProfile;
    public const int SourceBytes = 4096, Tokens = 256, Nesting = 16, Instructions = 8192,
        CallDepth = 32, Calls = 128, InputFields = 16, StackSlots = 64, TableLiteralCapacity = 64,
        Tables = 64, Closures = 128, TableWrites = 256, MaximumArrayIndex = 256;
    private readonly Prototype prototype;
    public RuleHookSignature Signature { get; }

    public LuaRuleHook(RuleHookSignature signature, string source)
    {
        ValidateSignature(signature);
        Signature = signature;
        try
        {
            ValidateSource(source);
            using var compiler = LuaState.Create();
            prototype = compiler.Load(source, "rule-hook").Proto;
            ValidatePrototype(prototype);
        }
        catch (Exception error) when (error is LuaParseException or LuaCompileException)
        {
            throw Fault("syntax");
        }
        catch (EncoderFallbackException) { throw Fault("source_encoding"); }
    }

    public RuleHookValue Invoke(OwnedList<RuleHookValue> inputs, CancellationToken cancellationToken = default)
    {
        if (inputs.Count != Signature.Fields.Count)
        {
            throw Fault("input_shape");
        }

        for (int i = 0; i < inputs.Count; ++i)
        {
            if (inputs[i].Kind != Signature.Fields[i].Kind ||
                (inputs[i].Kind == RuleHookValueKind.Boolean && inputs[i].Value is not (0 or 1)))
            {
                throw Fault("input_type");
            }
        }

        using var state = LuaState.Create();
        // Our call hook must fail before the interpreter's catchable Lua depth error.
        state.MaxCallDepth = CallDepth + 2;
        state.ModuleLoader = null;
        // Copy only bounded functions into fresh library tables. No shared mutable library table,
        // load/string/table/coroutine library, nondeterministic iteration, randomness or host services.
        state.OpenBasicLibrary();
        var assert = state.Environment["assert"];
        var error = state.Environment["error"];
        var pcall = state.Environment["pcall"];
        state.OpenMathLibrary();
        var library = state.Environment["math"].Read<LuaTable>();
        var math = new LuaTable();
        foreach (string name in new[] { "abs", "ceil", "floor", "min", "max" })
        {
            math[name] = library[name];
        }

        state.Environment.Clear();
        state.Environment["assert"] = assert;
        state.Environment["error"] = error;
        state.Environment["pcall"] = pcall;
        state.Environment["math"] = math;

        // Lua-CSharp's initial count interval skips the module's first instruction.
        // Charge it explicitly below; subsequent count callbacks precede each opcode.
        int remaining = Instructions - 1, calls = Calls;
        var allocation = new LuaRuleHookAllocationBudget();
        string failure = "script_error";
        void Abort(string code)
        {
            failure = code;
            // Lua pcall catches Lua errors, but cannot turn resource/input violations into success.
            throw new OperationCanceledException();
        }
        var budget = new LuaFunction("rule-budget", (context, _) =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                Abort("cancelled");
            }

            if (context.State.CallStackFrameCount > CallDepth)
            {
                Abort("call_depth_budget");
            }

            string kind = context.GetArgument<string>(0);
            // Pinned Lua-CSharp call instrumentation retains host frames for tail calls.
            // A total call bound also covers that path, which does not grow Lua's frame count.
            if (kind is "call" or "tail call" && --calls < 0)
            {
                Abort("call_budget");
            }

            if (kind == "count")
            {
                if (--remaining < 0)
                {
                    Abort("instruction_budget");
                }

                if (allocation.Charge(context.State) is { } code)
                {
                    Abort(code);
                }
            }

            return new(0);
        });
        state.SetHook(budget, "c", 1);
        var values = new LuaTable();
        for (int i = 0; i < inputs.Count; ++i)
        {
            values[Signature.Fields[i].Name] = inputs[i].Kind == RuleHookValueKind.Boolean
                ? new LuaValue(inputs[i].Value != 0) : new LuaValue(inputs[i].Value);
        }

        var input = new LuaTable
        {
            Metatable = new LuaTable
            {
                ["__index"] = new LuaFunction("rule-input", (context, _) =>
                {
                    var key = context.GetArgument(1);
                    if (key.Type != LuaValueType.String || values[key].Type == LuaValueType.Nil)
                    {
                        Abort("undeclared_input");
                    }

                    return new(context.Return(values[key]));
                }),
                ["__newindex"] = new LuaFunction("rule-input-write", (_, _) =>
                {
                    Abort("readonly_input");
                    return new(0);
                })
            }
        };
        try
        {
            if (cancellationToken.IsCancellationRequested)
            {
                Abort("cancelled");
            }

            if (allocation.ChargeFirst(prototype) is { } initialFailure)
            {
                Abort(initialFailure);
            }

            var module = Call(new LuaClosure(state, prototype, state.Environment), []);
            if (module.Length != 1 || module[0].Type != LuaValueType.Table)
            {
                throw Fault("module_shape");
            }

            var function = module[0].Read<LuaTable>()[Signature.Export];
            if (function.Type != LuaValueType.Function)
            {
                throw Fault("missing_export");
            }

            var result = Call(function, [input]);
            if (result.Length != 1)
            {
                throw Fault("result_shape");
            }

            if (Signature.Result == RuleHookValueKind.Boolean)
            {
                if (result[0].Type != LuaValueType.Boolean)
                {
                    throw Fault("result_type");
                }

                return RuleHookValue.Boolean(result[0].Read<bool>());
            }
            if (result[0].Type != LuaValueType.Number)
            {
                throw Fault("result_type");
            }

            double value = result[0].Read<double>();
            if (!double.IsFinite(value) || Math.Truncate(value) != value || value < Signature.Minimum || value > Signature.Maximum)
            {
                throw Fault("result_range");
            }

            return RuleHookValue.Integer((int)value);
        }
        catch (OperationCanceledException) { throw Fault(failure); }
        catch (LuaRuntimeException) { throw Fault(failure); }

        LuaValue[] Call(LuaValue function, LuaValue[] arguments)
        {
            var invocation = state.CallAsync(function, arguments);
            // No asynchronous capability is installed. Never block the simulation/UI on a task.
            if (!invocation.IsCompleted)
            {
                Abort("unexpected_async_operation");
            }

            return invocation.GetAwaiter().GetResult();
        }
    }

    private RuleHookException Fault(string code) => new(Signature.Id, Signature.Site, code);

    private static void ValidateSignature(RuleHookSignature signature)
    {
        static bool Name(string value, bool identifier) => value.Length is > 0 and <= 96 &&
            (!identifier || char.IsAsciiLetter(value[0]) || value[0] == '_') &&
            value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_' || (!identifier && c is '.' or '-'));
        if (!Name(signature.Id, false) || !Name(signature.Site, false) || !Name(signature.Export, true) ||
            !Enum.IsDefined(signature.Result) || signature.Minimum > signature.Maximum ||
            (signature.Result == RuleHookValueKind.Boolean && (signature.Minimum != 0 || signature.Maximum != 1)) ||
            signature.Fields.Count > InputFields || signature.Fields.Any(f => !Name(f.Name, true) || !Enum.IsDefined(f.Kind)) ||
            signature.Fields.Select(f => f.Name).Distinct(StringComparer.Ordinal).Count() != signature.Fields.Count)
        {
            throw new ArgumentException("Invalid primitive rule-hook signature", nameof(signature));
        }
    }

    private void ValidateSource(string source)
    {
        if (source.Length > SourceBytes || LuaMachine.Utf8.GetByteCount(source) > SourceBytes)
        {
            throw Fault("source_budget");
        }

        var lexer = new Lexer { Source = source.AsMemory(), ChunkName = "rule-hook" };
        int tokens = 0, nesting = 0, unary = 0;
        while (lexer.MoveNext())
        {
            var token = lexer.Current.Type;
            if (++tokens > Tokens)
            {
                throw Fault("source_budget");
            }

            if (token is SyntaxTokenType.Concat or SyntaxTokenType.VarArg)
            {
                throw Fault("source_profile");
            }

            if (token is SyntaxTokenType.LParen or SyntaxTokenType.LCurly or SyntaxTokenType.LSquare or
                SyntaxTokenType.Function or SyntaxTokenType.If or SyntaxTokenType.Do or SyntaxTokenType.Repeat)
            {
                if (++nesting > Nesting)
                {
                    throw Fault("source_budget");
                }
            }
            else if (token is SyntaxTokenType.RParen or SyntaxTokenType.RCurly or SyntaxTokenType.RSquare or
                SyntaxTokenType.End or SyntaxTokenType.Until)
            {
                --nesting;
            }

            if (token is SyntaxTokenType.Not or SyntaxTokenType.Subtraction or SyntaxTokenType.Length)
            {
                if (++unary > Nesting)
                {
                    throw Fault("source_budget");
                }
            }
            else
            {
                unary = 0;
            }
        }
    }

    private void ValidatePrototype(Prototype value)
    {
        if (value.MaxStackSize > StackSlots || value.Code.Length > 1024)
        {
            throw Fault("source_budget");
        }

        foreach (var instruction in value.Code)
        {
            if (instruction.OpCode is OpCode.Concat or OpCode.VarArg)
            {
                throw Fault("source_profile");
            }
            // Lua-CSharp 0.5.8 encodes literal capacities directly, not Lua's floating-byte encoding.
            if (instruction.OpCode == OpCode.NewTable &&
                (instruction.B > TableLiteralCapacity || instruction.C > TableLiteralCapacity))
            {
                throw Fault("source_budget");
            }
        }
        foreach (var child in value.ChildPrototypes)
        {
            ValidatePrototype(child);
        }
    }
}
