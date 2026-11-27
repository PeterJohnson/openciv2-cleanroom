using Lua;
using Lua.Runtime;

namespace OpenCiv2.Automation;

/// <summary>Deterministic pre-instruction allocation/work charges for pinned Lua-CSharp 0.5.8.
/// Limits include module execution and every nested call; pcall cannot reset or catch them.
/// This bounds admitted Lua work, not process RSS or the .NET heap.</summary>
internal sealed class LuaRuleHookAllocationBudget
{
    private int tables = LuaRuleHook.Tables, closures = LuaRuleHook.Closures, writes = LuaRuleHook.TableWrites;

    public string? ChargeFirst(Prototype prototype) => Charge(prototype, 0, [], 0, 0);

    public string? Charge(LuaState state)
    {
        // The count callback's caller index is the instruction about to execute.
        // Its parent frame owns that instruction's prototype and register base.
        var frames = state.GetCallStackFrames();
        if (frames.Length < 2 || frames[^2].Function is not LuaClosure closure)
        {
            return "resource_instrumentation";
        }

        int pc = frames[^1].CallerInstructionIndex;
        return Charge(closure.Proto, pc, state.GetStackValues(), frames[^2].Base, frames[^1].Base);
    }

    private string? Charge(Prototype prototype, int pc, ReadOnlySpan<LuaValue> stack, int frameBase, int top)
    {
        if ((uint)pc >= (uint)prototype.Code.Length)
        {
            return "resource_instrumentation";
        }

        var instruction = prototype.Code[pc];
        switch (instruction.OpCode)
        {
            case OpCode.NewTable:
                return --tables < 0 ? "table_budget" : null;
            case OpCode.Closure:
                return --closures < 0 ? "closure_budget" : null;
            case OpCode.SetTable:
            case OpCode.SetTabUp:
                if (--writes < 0)
                {
                    return "table_write_budget";
                }

                var key = instruction.B >= 256 ? prototype.Constants[instruction.B - 256]
                    : stack[frameBase + instruction.B];
                // A short sequence of near-capacity integer writes can otherwise grow
                // the runtime's dense array exponentially, well before instruction exhaustion.
                // Negative/fractional keys remain hash entries, bounded by the write count.
                if (key.Type != LuaValueType.Number)
                {
                    return null;
                }

                double number = key.Read<double>();
                return number > LuaRuleHook.MaximumArrayIndex && Math.Truncate(number) == number ? "table_index_budget" : null;
            case OpCode.SetList:
                int count = instruction.B == 0 ? top - (frameBase + instruction.A + 1) : instruction.B;
                int block = instruction.C == 0 ? prototype.Code[pc + 1].Ax : instruction.C;
                if (count < 0 || block < 1)
                {
                    return "resource_instrumentation";
                }

                if ((long)(block - 1) * 50 + count > LuaRuleHook.MaximumArrayIndex)
                {
                    return "table_index_budget";
                }

                writes -= count;
                return writes < 0 ? "table_write_budget" : null;
            default:
                return null;
        }
    }
}
