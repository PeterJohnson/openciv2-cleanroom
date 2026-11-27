using OpenCiv2.AutomationCases;

if (args is ["--pure-hook-pilot"] or ["--pure-hook-pilot-limited"])
{
    if (args[0] == "--pure-hook-pilot-limited" && GC.GetGCMemoryInfo().TotalAvailableMemoryBytes is <= 0 or > 134217728)
    {
        throw new InvalidOperationException("Pilot worker managed heap limit unavailable");
    }
    Console.WriteLine(RuleHookPilot.Measure(typeof(Program).Assembly).Json());
    return 0;
}
var report = AutomationReport.Run(typeof(Program).Assembly);
Console.WriteLine(report.Json());
return report.Passed ? 0 : 1;
