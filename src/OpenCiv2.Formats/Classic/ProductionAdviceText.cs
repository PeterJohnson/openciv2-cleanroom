using OpenCiv2.Core.City;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats.Classic;

/// <summary>P06 production advice over P04 fragments. Managed section names are an
/// enlarged-string profile; no original fixed scratch or overflow is reproduced.</summary>
public sealed class ClassicProductionAdviceText(TextReader reader) : IProductionAdviceText
{
    public ProductionAdviceText? Read(bool military, string productionName, bool wonder)
    {
        var parameters = new TextParameters();
        parameters.Strings[0] = productionName;
        var resource = new ClassicDialogResource(reader);
        var heading = resource.Read("ADVICE", military ? "MILITARY" : "DOMESTIC", parameters);
        var content = resource.Read("ADVICE", !military && wonder ? "@WONDER" : "@" + productionName, parameters, append: heading)
            ?? resource.Read("ADVICE", "@DEFAULT", parameters, append: heading) ?? heading;
        return content is null ? null : new(content.Title, string.Join('\n', content.Text));
    }
}
