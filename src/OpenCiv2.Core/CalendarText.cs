using System.Globalization;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

/// <summary>P04 date meaning from an already converted F04 value. Pure presentation;
/// missing installed labels remain unavailable instead of becoming invented content.</summary>
public static class CalendarText
{
    public static string? Format(int year, bool monthly, Labels labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        int month = Math.Abs(year % 12);
        int label = monthly ? year > 0 ? 420 + month : 431 - month : year < 0 ? 0 : 1;
        if (label >= labels.Entries.Count || labels.Entries[label] is not { } text)
        { return null; }
        string number = Math.Abs(monthly ? (long)(year / 12) : year).ToString(CultureInfo.InvariantCulture);
        return monthly ? text + " " + number : number + " " + text;
    }
}
