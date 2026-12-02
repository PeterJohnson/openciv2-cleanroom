using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Formats.Classic;

public sealed record ClassicUnitRuleFields(AdvanceReference Prerequisite, AdvanceReference ObsoleteBy,
    RuleRole Role, RuleDomain Domain, int Cost, int Holds, int Movement, int Range,
    int Attack, int Defense, int HitPoints, int Firepower);
public sealed record ClassicUnitRuleDraft(string Name, ClassicUnitRuleFields Fields, uint Flags);
public sealed record ClassicUnitRuleApply(int RenamedReferences, bool? EventsExported, OwnedList<uint> RetainedFlags);

/// <summary>S04 §§2,5. Exclusive unit-rule draft including unassigned classic flags.
/// Retained flag metadata is paired with these live tables and published on Apply.
/// The result also owns a metadata snapshot. Event output precedes rule publication;
/// subsequent RULES output belongs to the host and cannot undo accepted changes.</summary>
public sealed class ClassicUnitRuleEditor
{
    private readonly RuleTables rules;
    private readonly EventState events;
    private readonly ClassicUnitRuleDraft[] rows;
    private readonly bool retainMetadata;
    private bool applying;
    public int MaximumMovement { get; }
    public bool IsOpen { get; private set; } = true;
    public OwnedList<ClassicUnitRuleDraft> Rows => new(rows);

    public ClassicUnitRuleEditor(RuleTables rules, EventState events)
        : this(rules, events, RuleCompatibility.CaptureUnitFlags(rules) ?? new(new uint[RuleLimits.UnitTypes])) { }

    public ClassicUnitRuleEditor(RuleTables rules, EventState events, OwnedList<uint> retainedFlags)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(retainedFlags);
        if (retainedFlags.Count != RuleLimits.UnitTypes || retainedFlags.Any(bits => (bits & StateConversion.UnitAbilitiesMask) != 0))
        { throw new ArgumentException("Unit compatibility metadata requires 62 unassigned flag words", nameof(retainedFlags)); }
        int road = rules.Cosmic.RoadMovementMultiplier;
        if (road == 0)
        { throw new ArgumentException("Unit editing requires a nonzero road movement multiplier", nameof(rules)); }
        this.rules = rules;
        this.events = events;
        retainMetadata = retainedFlags.Any(value => value != 0) || RuleCompatibility.CaptureUnitFlags(rules) is not null;
        MaximumMovement = 127 / road;
        rows = rules.Units.Select((row, i) => new ClassicUnitRuleDraft(Prefix(row.Identity.Name, 39),
            new(row.Prerequisite, row.ObsoleteBy, row.Role, row.Domain,
                Signed(row.CostRows), Signed(row.Capacity), Signed(row.Movement) / road, Signed(row.Range),
                Signed(row.Attack), Signed(row.Defense), Signed(row.HitPoints) / 10, Signed(row.Firepower)),
            StateConversion.EncodeUnitAbilities(row.Abilities) | retainedFlags[i])).ToArray();
        // Unknown imported role/domain bytes remain owned values until the user
        // chooses a nominal replacement. Changing visibility must not erase them.
        foreach (var row in rows)
        { ValidateReferences(row.Fields); }
    }

    /// <summary>S04 §12 reads this draft, including imported signed values and staged abilities.</summary>
    public UnitSoundChoices SoundChoices(int row)
    {
        Check(row);
        var draft = rows[row];
        var fields = draft.Fields;
        return OpenCiv2.Core.Units.UnitRuleSounds.Select(row, fields.Attack, fields.Domain, fields.Range,
            StateConversion.DecodeUnitAbilities(draft.Flags));
    }

    public bool SetFields(int row, ClassicUnitRuleFields fields)
    {
        Check(row);
        ArgumentNullException.ThrowIfNull(fields);
        Validate(fields);
        var corrected = fields with
        {
            Cost = Math.Clamp(fields.Cost, 1, 127),
            Holds = Math.Clamp(fields.Holds, 0, 127),
            Movement = Math.Clamp(fields.Movement, 0, MaximumMovement),
            Range = Math.Clamp(fields.Range, 0, 127),
            Attack = Math.Clamp(fields.Attack, 0, 127),
            Defense = Math.Clamp(fields.Defense, 0, 127),
            HitPoints = Math.Clamp(fields.HitPoints, 0, 12),
            Firepower = Math.Clamp(fields.Firepower, 0, 127)
        };
        rows[row] = rows[row] with { Fields = corrected };
        return corrected != fields;
    }

    public void Rename(int row, string name)
    {
        Check(row);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (name.Contains('\0') || name.EnumerateRunes().Count() > 14)
        { throw new ArgumentException("Unit names admit at most 14 characters without NUL", nameof(name)); }
        rows[row] = rows[row] with { Name = name };
    }

    /// <summary>Exactly reply zero accepts the fifteen named positions and clears
    /// all unassigned bits. Every other reply preserves the entire draft flag word.</summary>
    public void Abilities(int row, int reply, UnitAbilities choices)
    {
        Check(row);
        if (reply == 0)
        { rows[row] = rows[row] with { Flags = StateConversion.EncodeUnitAbilities(choices) }; }
    }

    public ClassicUnitRuleApply Apply(Action exportEvents)
    {
        CheckOpen();
        ArgumentNullException.ThrowIfNull(exportEvents);
        // Allocate and validate owned output before any accepted event edits.
        string[] names = rows.Select(row => Prefix(row.Name, 14)).ToArray();
        var retained = new OwnedList<uint>(rows.Select(row => row.Flags & ~StateConversion.UnitAbilitiesMask));
        applying = true;
        try
        {
            int renamed = 0;
            for (int i = 0; i < RuleLimits.UnitTypes; ++i)
            {
                string previous = rules.Units[i].Identity.Name;
                if (!string.Equals(previous, rows[i].Name, StringComparison.Ordinal))
                { renamed = unchecked(renamed + ScenarioEventUnitNames.Rename(events.Collection, previous, rows[i].Name)); }
            }
            bool? exported = null;
            if (renamed != 0)
            {
                try
                { exportEvents(); exported = true; }
                catch (Exception error) when (error is IOException or InvalidDataException or ContentException or UnauthorizedAccessException or ArgumentException)
                { exported = false; }
            }
            int road = rules.Cosmic.RoadMovementMultiplier;
            for (int i = 0; i < RuleLimits.UnitTypes; ++i)
            {
                var live = rules.Units[i];
                var draft = rows[i];
                var fields = draft.Fields;
                rules.Units[i] = live with
                {
                    Identity = live.Identity with { Name = names[i] },
                    Prerequisite = fields.Prerequisite,
                    ObsoleteBy = fields.ObsoleteBy,
                    Role = fields.Role,
                    Domain = fields.Domain,
                    CostRows = Byte(fields.Cost),
                    Capacity = Byte(fields.Holds),
                    Movement = Byte(fields.Movement * road),
                    Range = Byte(fields.Range),
                    Attack = Byte(fields.Attack),
                    Defense = Byte(fields.Defense),
                    HitPoints = Byte(fields.HitPoints * 10),
                    Firepower = Byte(fields.Firepower),
                    Abilities = StateConversion.DecodeUnitAbilities(draft.Flags)
                };
            }
            RuleCompatibility.RestoreUnitFlags(rules, retainMetadata || retained.Any(value => value != 0) ? retained : null);
            IsOpen = false;
            return new(renamed, exported, retained);
        }
        catch { IsOpen = false; throw; }
        finally { applying = false; }
    }

    public void Cancel() { CheckOpen(); IsOpen = false; }
    private void CheckOpen()
    { if (!IsOpen || applying) { throw new InvalidOperationException("Unit rule editing is closed or applying"); } }
    private void Check(int row)
    { CheckOpen(); ArgumentOutOfRangeException.ThrowIfNegative(row); ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, RuleLimits.UnitTypes); }
    private static void Validate(ClassicUnitRuleFields fields)
    {
        ValidateReferences(fields);
        if (!Enum.IsDefined(fields.Role) || !Enum.IsDefined(fields.Domain))
        { throw new ArgumentException("Unit rule editing requires nominal advance, role and domain choices"); }
    }
    private static void ValidateReferences(ClassicUnitRuleFields fields)
    {
        if ((int)fields.Prerequisite is < -2 or >= RuleLimits.Advances || (int)fields.ObsoleteBy is < -2 or >= RuleLimits.Advances)
        { throw new ArgumentException("Unit rule editing requires nominal advance references"); }
    }
    private static int Signed(byte value) => unchecked((sbyte)value);
    private static byte Byte(int value) => unchecked((byte)value);
    private static string Prefix(string value, int length)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Contains('\0'))
        { throw new ArgumentException("Unit names cannot contain NUL"); }
        return string.Concat(value.EnumerateRunes().Take(length));
    }
}
