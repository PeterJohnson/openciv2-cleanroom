using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
namespace OpenCiv2.Formats;
/// <summary>Unassigned ability bits stay in adapter-owned metadata. Live metadata is
/// tied to the table lifetime, so RuleState swaps/reset cannot inherit another game's bits.</summary>
public static class RuleCompatibility
{
    private static readonly ConditionalWeakTable<RuleInput, OwnedList<uint>> retained = new();
    private static readonly ConditionalWeakTable<RuleTables, OwnedList<uint>> installed = new();
    internal static RuleInput Attach(RuleInput input, IEnumerable<uint> bits)
    {
        retained.Add(input, new(bits.Select(v => v & ~StateConversion.UnitAbilitiesMask)));
        return input;
    }
    public static uint RetainedUnitFlags(RuleInput input, int slot) => retained.TryGetValue(input, out var bits) ? bits[slot] : 0;

    /// <summary>Owned starting metadata for an editor/session, independent of later
    /// ability changes. The editor returns replacement metadata on successful Apply.</summary>
    public static OwnedList<uint> CaptureUnitFlags(RuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return new(Enumerable.Range(0, RuleLimits.UnitTypes).Select(i => RetainedUnitFlags(input, i)));
    }

    public static RuleInput PreserveUnitFlags(RuleInput source, RuleInput replacement)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(replacement);
        return ReferenceEquals(source, replacement) ? replacement : Attach(replacement, CaptureUnitFlags(source));
    }

    public static void InstallUnitFlags(RuleTables tables, RuleInput input)
    {
        var flags = CaptureUnitFlags(input);
        RestoreUnitFlags(tables, flags.Any(value => value != 0) ? flags : null);
    }

    /// <summary>Null denotes absent metadata; a present all-zero value is an explicit
    /// override (for example, accepting abilities after importing unassigned bits).</summary>
    public static OwnedList<uint>? CaptureUnitFlags(RuleTables tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        return installed.TryGetValue(tables, out var flags) ? new(flags) : null;
    }

    public static void RestoreUnitFlags(RuleTables tables, OwnedList<uint>? flags)
    {
        ArgumentNullException.ThrowIfNull(tables);
        if (flags is not null && (flags.Count != RuleLimits.UnitTypes || flags.Any(value => (value & StateConversion.UnitAbilitiesMask) != 0)))
        { throw new ArgumentException("Expected 62 unassigned unit flag words", nameof(flags)); }
        var owned = flags is null ? null : new OwnedList<uint>(flags);
        installed.Remove(tables);
        if (owned is not null)
        { installed.Add(tables, owned); }
    }

    public static void ApplyUnitFlags(RuleTables tables, OwnedList<uint> flags)
    {
        ArgumentNullException.ThrowIfNull(flags);
        // Keep an explicit zero override when an editor cleared imported bits.
        bool retain = installed.TryGetValue(tables, out _) || flags.Any(value => value != 0);
        RestoreUnitFlags(tables, flags); // Validate before changing the old metadata.
        if (!retain)
        { installed.Remove(tables); }
    }
}
