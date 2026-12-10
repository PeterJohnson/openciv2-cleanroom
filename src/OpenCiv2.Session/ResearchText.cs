using System.Globalization;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class ResearchText
{
    internal static string Information(OperationContext context, ResearchInformationKind kind, string stock, ResearchInformationValues? values = null)
        => context.ResearchInformationText is { } authored ? authored(kind, values ?? new()) : stock;
    internal static string Read(OperationContext context, ResearchTextKind kind, string stock, ResearchTextValues? values = null)
        => context.ResearchText is { } authored ? authored(kind, values ?? new()) : stock;
    internal static string Label(OperationContext context, ResearchOption option) => option.FutureNumber is { } future
        ? Read(context, ResearchTextKind.FutureOption, $"{option.Name} {future}", new(Name: option.Name, Number: future.ToString(CultureInfo.InvariantCulture)))
        : option.PrerequisiteName is { } prerequisite
            ? Read(context, ResearchTextKind.PrerequisiteOption, $"{option.Name} ({prerequisite})", new(Name: option.Name, Prerequisite: prerequisite))
            : option.Name;
    internal static string Help(OperationContext context, ResearchOption option)
    {
        string label = Label(context, option);
        return Read(context, ResearchTextKind.HelpOption, "Help: " + label, new(Name: label));
    }
}
