using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed partial class NetworkParley
{
    public sealed record PeerReport(string Text, EmbassyReport? Embassy);
    public PeerReport? Intelligence { get; private set; }
    private int intelligenceStart;
    private uint intelligenceVisits;

    // P07 §§9,23. An appraisal can change gameplay. Only an admitted opening
    // prepares it. Polling and drawing reuse this visit until it closes.
    public PeerReport? OpenIntelligence()
    {
        if (!InDialogue || Connection(Other) == null || lobby.Handoff)
        { return null; }
        if (Intelligence != null)
        { return Intelligence; }
        var world = runtime.World;
        var rules = runtime.Process.Rules.Definitions;
        var context = runtime.NetworkContext();
        intelligenceStart = ticks();
        bool wonder = BuildingQueries.HasWonder(world, rules, Local, WonderIds.UnitedNations)
            || BuildingQueries.HasWonder(world, rules, Local, WonderIds.MarcoPolo);
        if (!world.Civilizations[Local].Treaties[Other].Embassy && !wonder && !world.Globals.Status.Scored)
        {
            return Intelligence = new(ForeignText.Read(context, ForeignTextKind.NoIntelligence,
                "No intelligence is available for this civilization."), null);
        }
        var report = reports.PrepareEmbassy(Local, Other, $"network/parley/{Local}/{Other}/{++intelligenceVisits}");
        runtime.Publish();
        synchronize();
        return Intelligence = new(SinglePlayerIntelligence.Text(report, context.ForeignText), report);
    }

    private bool browsing;
    public bool BrowseIntelligence()
    {
        if (browsing || Intelligence?.Embassy == null || !InDialogue || Connection(Other) == null || lobby.Handoff)
        { return false; }
        browsing = true;
        return true;
    }

    public IReadOnlyList<string>? BrowseCities()
    {
        if (!BrowseIntelligence())
        { return null; }
        var text = runtime.NetworkContext().ForeignText;
        return reports.IntelligenceCities(Other).Select(city => SinglePlayerIntelligence.CityName(city, text)).ToArray();
    }

    // Cities discards its result. Both child views request one new preparation
    // on return, including an access check against the current relationship.
    public PeerReport? ReturnToIntelligence()
    {
        if (!browsing)
        { return Intelligence; }
        CloseIntelligence();
        return OpenIntelligence();
    }

    public void CloseIntelligence()
    {
        browsing = false;
        Intelligence = null;
    }
}
