using OpenCiv2.Core;

namespace OpenCiv2.Formats.Content;

/// <summary>V06 native city-mission and revolt option labels. The owning operations
/// retain admission, availability, ordering, prices, numeric replies and effects.</summary>
public static class NativeEspionageText
{
    public static CityMissionText Missions(ResolvedPack pack)
    {
        var labels = NativeLiteralLabels.Read(pack, ["espionage.city.embassy", "espionage.city.investigate", "espionage.city.steal",
            "espionage.city.sabotage", "espionage.city.poison", "espionage.city.plant-nuclear", "espionage.city.incite", "espionage.spy-annotation"]);
        return new(labels["espionage.city.embassy"], labels["espionage.city.investigate"], labels["espionage.city.steal"],
            labels["espionage.city.sabotage"], labels["espionage.city.poison"], labels["espionage.city.plant-nuclear"],
            labels["espionage.city.incite"], labels["espionage.spy-annotation"]);
    }

    public static RevoltOptionText Revolt(ResolvedPack pack)
    {
        var labels = NativeLiteralLabels.Read(pack, ["espionage.revolt.cancel", "espionage.revolt.ordinary", "espionage.revolt.incident", "espionage.revolt.double"]);
        return new(labels["espionage.revolt.cancel"], labels["espionage.revolt.ordinary"],
            labels["espionage.revolt.incident"], labels["espionage.revolt.double"]);
    }

}
