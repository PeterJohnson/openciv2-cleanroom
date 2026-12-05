using OpenCiv2.Core;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Content;

/// <summary>P04 date labels from the selected native locale. F04 remains responsible
/// for converting turns; this provider formats only the resulting calendar value.</summary>
public static class NativeCalendarText
{
    public static string Format(ResolvedPack pack, int year, bool monthly)
    {
        string[] ids = monthly
            ? ["calendar.january", "calendar.february", "calendar.march", "calendar.april",
                "calendar.may", "calendar.june", "calendar.july", "calendar.august",
                "calendar.september", "calendar.october", "calendar.november", "calendar.december"]
            : ["calendar.before", "calendar.after"];
        var values = NativeLiteralLabels.Read(pack, ids);
        var labels = new Labels();
        labels.Entries.AddRange(Enumerable.Repeat<string?>(null, monthly ? 432 : 2));
        for (int i = 0; i < ids.Length; ++i)
        {
            labels.Entries[(monthly ? 420 : 0) + i] = values[ids[i]];
        }

        return CalendarText.Format(year, monthly, labels)!;
    }
}
