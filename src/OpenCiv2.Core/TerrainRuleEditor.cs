using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

public sealed record TerrainRuleWorkFields(TerrainResult Result, int Bonus, int Time, int Government);
public sealed record TerrainRuleFields(int Movement, int Defense, int Food, int Shields, int Trade,
    TerrainRuleWorkFields Irrigation, TerrainRuleWorkFields Mining, TerrainResult Transformation);
public sealed record TerrainRuleDraft(string Name, TerrainRuleFields Fields);

/// <summary>S04 §§2,6. Definition-only drafts. All 33 basic rows publish, but only
/// base terrain publishes work fields; resource work state and the current map are untouched.</summary>
public sealed class TerrainRuleEditor
{
    private readonly RuleTables rules;
    private readonly TerrainRuleDraft[] rows;
    public bool IsOpen { get; private set; } = true;
    public OwnedList<TerrainRuleDraft> Rows => new(rows);
    public static OwnedList<int> SelectableRows { get; } = new(Enumerable.Range(0, RuleLimits.Terrains).Where(i => i is not (13 or 24)));

    // These are the specified raw conversions, not range clamps. The picker only supplies 0..30.
    public static int RowFromSelection(int selection)
    { if (selection > 12) { ++selection; } if (selection > 23) { ++selection; } return selection; }
    public static int SelectionFromRow(int row)
    { if (row > 23) { --row; } if (row > 12) { --row; } return row; }

    public TerrainRuleEditor(RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        this.rules = rules;
        rows = rules.Terrain.Select((row, i) =>
        {
            var work = i < RuleLimits.BaseTerrains ? row.Work ?? throw new ArgumentException("Base terrain work definitions are required", nameof(rules)) : null;
            // Resource-row auxiliary scratch has no published effect. Do not copy private
            // historical scratch into gameplay; keep editable inert values in the draft.
            var irrigation = Load(work?.Irrigation);
            var mining = Load(work?.Mining);
            var transform = work?.Transformation ?? TerrainResult.NoResult;
            ValidateResult(irrigation.Result, -2);
            ValidateResult(mining.Result, -2);
            ValidateResult(transform, -2);
            return new TerrainRuleDraft(Prefix(row.Identity.Name, 39), new(Signed(row.MovementCost), Signed(row.DefenseFactor),
                Signed(row.Food), Signed(row.Shields), Signed(row.Trade), irrigation, mining, transform));
        }).ToArray();
    }
    private static TerrainRuleWorkFields Load(TerrainWork? work) => work is null ? new(TerrainResult.NoResult, 0, 0, 0)
        : new(work.Result, Signed(work.YieldBonus), Signed(work.WorkTurns), Signed(work.AiGovernmentThreshold));

    public bool SetFields(int row, TerrainRuleFields fields)
    {
        Check(row);
        ArgumentNullException.ThrowIfNull(fields);
        ValidateWork(fields.Irrigation);
        ValidateWork(fields.Mining);
        ValidateResult(fields.Transformation, -1);
        var corrected = fields with
        {
            Movement = Clamp(fields.Movement),
            Defense = Clamp(fields.Defense),
            Food = Clamp(fields.Food),
            Shields = Clamp(fields.Shields),
            Trade = Clamp(fields.Trade),
            Irrigation = Correct(fields.Irrigation),
            Mining = Correct(fields.Mining)
        };
        rows[row] = rows[row] with { Fields = corrected };
        return corrected != fields;
    }
    public void Rename(int row, string name)
    {
        Check(row);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (name.Contains('\0') || name.EnumerateRunes().Count() > 14)
        { throw new ArgumentException("Terrain names admit at most 14 characters without NUL", nameof(name)); }
        rows[row] = rows[row] with { Name = name };
    }
    public void Apply()
    {
        CheckOpen();
        var staged = rules.Terrain.Select((live, i) =>
        {
            var fields = rows[i].Fields;
            return live with
            {
                Identity = live.Identity with { Name = Prefix(rows[i].Name, 14) },
                MovementCost = Byte(fields.Movement),
                DefenseFactor = Byte(fields.Defense),
                Food = Byte(fields.Food),
                Shields = Byte(fields.Shields),
                Trade = Byte(fields.Trade),
                Work = i < RuleLimits.BaseTerrains ? new(Publish(fields.Irrigation), Publish(fields.Mining), fields.Transformation) : live.Work
            };
        }).ToArray();
        staged.CopyTo(rules.Terrain, 0);
        IsOpen = false;
    }
    public void Cancel() { CheckOpen(); IsOpen = false; }
    private void CheckOpen() { if (!IsOpen) { throw new InvalidOperationException("Terrain rule editing is closed"); } }
    private void Check(int row) { CheckOpen(); ArgumentOutOfRangeException.ThrowIfNegative(row); ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, RuleLimits.Terrains); }
    private static int Signed(byte value) => unchecked((sbyte)value);
    private static byte Byte(int value) => unchecked((byte)value);
    private static int Clamp(int value) => Math.Clamp(value, 0, 127);
    private static TerrainRuleWorkFields Correct(TerrainRuleWorkFields fields) => fields with { Bonus = Clamp(fields.Bonus), Time = Clamp(fields.Time) };
    private static TerrainWork Publish(TerrainRuleWorkFields fields) => new(fields.Result, Byte(fields.Bonus), Byte(fields.Time), Byte(fields.Government));
    private static void ValidateWork(TerrainRuleWorkFields fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ValidateResult(fields.Result, -2);
        if (fields.Government is < 0 or >= RuleLimits.Governments)
        { throw new ArgumentException("Terrain government choices require 0..6", nameof(fields)); }
    }
    private static void ValidateResult(TerrainResult result, int minimum)
    { if ((int)result < minimum || (int)result >= RuleLimits.BaseTerrains) { throw new ArgumentException("Terrain result is outside the offered choices", nameof(result)); } }
    private static string Prefix(string value, int length)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Contains('\0'))
        { throw new ArgumentException("Terrain names cannot contain NUL"); }
        return string.Concat(value.EnumerateRunes().Take(length));
    }
}
