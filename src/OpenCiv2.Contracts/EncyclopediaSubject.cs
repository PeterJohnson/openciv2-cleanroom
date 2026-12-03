using System.Globalization;

namespace OpenCiv2.Contracts;

public enum EncyclopediaSubjectKind { Advance, Unit, Improvement }

/// <summary>A rule identity for informational navigation, not a command or observation
/// capability. The canonical target text fits the existing native interaction value codec.</summary>
public sealed record EncyclopediaSubject(EncyclopediaSubjectKind Kind, int Slot)
{
    private const string Prefix = "oc2:encyclopedia:";
    private bool Valid => Kind switch
    {
        EncyclopediaSubjectKind.Advance => Slot is >= 0 and < RuleLimits.Advances,
        EncyclopediaSubjectKind.Unit => Slot is >= 0 and < RuleLimits.UnitTypes,
        EncyclopediaSubjectKind.Improvement => Slot is >= 1 and < RuleLimits.Improvements,
        _ => false
    };
    public CommandValue.Text Target()
    {
        if (!Valid)
        { throw new ArgumentOutOfRangeException(nameof(Slot), "Invalid encyclopedia rule subject"); }
        string kind = Kind switch { EncyclopediaSubjectKind.Advance => "advance", EncyclopediaSubjectKind.Unit => "unit", _ => "improvement" };
        return new(Prefix + kind + ":" + Slot.ToString(CultureInfo.InvariantCulture));
    }
    public static EncyclopediaSubject? FromTarget(CommandValue? target)
    {
        if (target is not CommandValue.Text { Value: { } text } || !text.StartsWith(Prefix, StringComparison.Ordinal))
        { return null; }
        var parts = text[Prefix.Length..].Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int slot))
        { return null; }
        EncyclopediaSubjectKind? kind = parts[0] switch { "advance" => EncyclopediaSubjectKind.Advance, "unit" => EncyclopediaSubjectKind.Unit, "improvement" => EncyclopediaSubjectKind.Improvement, _ => null };
        if (kind is null)
        { return null; }
        var subject = new EncyclopediaSubject(kind.Value, slot);
        return subject.Valid && subject.Target() == target ? subject : null;
    }
}
