using Lua;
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
    private readonly LuaRuleRuntime runtime;
    public RuleHookSignature Signature { get; }
    public LuaRuleHook(RuleHookSignature signature, string source)
    {
        Signature = signature;
        runtime = new(signature, source);
    }
    public RuleHookValue Invoke(OwnedList<RuleHookValue> inputs, CancellationToken cancellationToken = default)
    {
        if (inputs.Count != Signature.Fields.Count)
        {
            throw Fault("input_shape");
        }

        for (int i = 0; i < inputs.Count; ++i)
        {
            if (inputs[i].Kind != Signature.Fields[i].Kind || inputs[i].Kind == RuleHookValueKind.Boolean && inputs[i].Value is not (0 or 1))
            {
                throw Fault("input_type");
            }
        }

        return runtime.Run(i => inputs[i], result =>
        {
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
            return RuleHookValue.Integer(LuaRuleCalculation.Integer(result[0], Signature.Minimum, Signature.Maximum, Fault));
        }, cancellationToken: cancellationToken);
    }
    private RuleHookException Fault(string code) => new(Signature.Id, Signature.Site, code);
}
