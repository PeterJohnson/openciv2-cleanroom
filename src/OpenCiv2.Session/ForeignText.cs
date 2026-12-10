using System.Globalization;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class ForeignText
{
    internal static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    internal static string Read(OperationContext context, ForeignTextKind kind, string stock, ForeignTextValues? values = null)
        => Read(context.ForeignText, kind, stock, values);
    internal static string Read(Func<ForeignTextKind, ForeignTextValues, string>? reader, ForeignTextKind kind, string stock, ForeignTextValues? values = null)
        => reader is null ? stock : reader(kind, values ?? new());
    internal static string Treaty(Func<ForeignTextKind, ForeignTextValues, string>? reader, ReportTreaty value) => Read(reader, value switch
    {
        ReportTreaty.None => ForeignTextKind.TreatyNone,
        ReportTreaty.War => ForeignTextKind.TreatyWar,
        ReportTreaty.Alliance => ForeignTextKind.TreatyAlliance,
        ReportTreaty.Peace => ForeignTextKind.TreatyPeace,
        ReportTreaty.Ceasefire => ForeignTextKind.TreatyCeasefire,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    }, value.ToString());
    internal static string Category(Func<ForeignTextKind, ForeignTextValues, string>? reader, AdvanceCategory value)
    {
        // Raw imported byte values remain displayable, as in the existing report.
        if (!Enum.IsDefined(value))
        {
            return Number((byte)value);
        }

        return Read(reader, value switch
        {
            AdvanceCategory.Military => ForeignTextKind.CategoryMilitary,
            AdvanceCategory.Economic => ForeignTextKind.CategoryEconomic,
            AdvanceCategory.Social => ForeignTextKind.CategorySocial,
            AdvanceCategory.Academic => ForeignTextKind.CategoryAcademic,
            _ => ForeignTextKind.CategoryApplied
        }, value.ToString());
    }
    internal static string Epoch(Func<ForeignTextKind, ForeignTextValues, string>? reader, AdvanceEpoch value)
    {
        if (!Enum.IsDefined(value))
        {
            return Number((byte)value);
        }

        return Read(reader, value switch
        {
            AdvanceEpoch.Ancient => ForeignTextKind.EpochAncient,
            AdvanceEpoch.Renaissance => ForeignTextKind.EpochRenaissance,
            AdvanceEpoch.Industrial => ForeignTextKind.EpochIndustrial,
            _ => ForeignTextKind.EpochModern
        }, value.ToString());
    }
    internal static string Bound(string text)
    {
        if (text.Length > NativeForeignText.MaximumCharacters)
        {
            throw new InvalidDataException("Foreign report exceeds the supported message bound");
        }

        return text;
    }
}
