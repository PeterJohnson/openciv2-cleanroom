using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public sealed partial class AdvisorReports
{
    private CasualtyReport Casualties(AdvisorHeading heading)
    {
        var log = world.Casualties[heading.Actor.Value];
        if (log.First is < 0 or >= CasualtyLog.Capacity || log.Next is < 0 or >= CasualtyLog.Capacity
            || log.Count is < 0 or >= CasualtyLog.Capacity
            || (log.Next - log.First + CasualtyLog.Capacity) % CasualtyLog.Capacity != log.Count)
        { throw new InvalidOperationException("Invalid casualty history ring"); }
        bool monthly = world.Globals.Status.Scenario && world.Scenario.YearIncrement < 0;
        List<CasualtyRow> rows = [];
        for (int ordinal = 0; ordinal < log.Count; ++ordinal)
        {
            int index = (log.Next - 1 - ordinal + CasualtyLog.Capacity) % CasualtyLog.Capacity;
            var record = log.At(index);
            string name = record.Type is >= 0 and < RuleLimits.UnitTypes
                ? RuleText.Display(rules.Units[record.Type].Identity.Name) : $"Unit type {record.Type}";
            string? date = formatCalendar is null ? CalendarText.Format(record.Year, monthly, names.Labels)
                : formatCalendar(record.Year, monthly);
            rows.Add(new(index, record.Type, name, record.Year, date, record.Position, record.OpponentColor, record.OpponentName));
        }
        return new(heading, new(rows));
    }
}
