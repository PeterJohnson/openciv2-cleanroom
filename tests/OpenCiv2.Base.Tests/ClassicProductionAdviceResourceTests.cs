using OpenCiv2.Core.City;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Production_advice_capture_preserves_sections_and_absences_without_sources()
    {
        Put("scenario/ADVICE.FRE", "@MILITARY\n@TITLE=Scenario counsel\nRecommended %STRING0\n\n\n@@Guard\nScenario guard\n");
        Put("home/ADVICE.FRE", "@DOMESTIC\nDomestic %STRING0\n\n\n@@DEFAULT\nHome default %STRING0\n");
        var captured = Capture();
        var bytes = ClassicGameplayResourcesCodec.Encode(captured);
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var saved = ClassicGameplayResourcesCodec.Decode(bytes);
        Assert.Equal(bytes, ClassicGameplayResourcesCodec.Encode(saved));
        using var reader = Reader(saved); var advice = new ClassicProductionAdviceText(reader);
        Assert.Equal(new ProductionAdviceText("Scenario counsel", "Recommended Guard\nScenario guard"), advice.Read(true, "Guard", false));
        Assert.Equal(new ProductionAdviceText(null, "Domestic Renamed\nHome default Renamed"), advice.Read(false, "Renamed", false));
        var legacy = new ClassicGameplayResources(captured.Working, captured.Context, captured.ScenarioDirectory, captured.MediaHome,
            new(new(captured.Text.Resources.Where(r => r.Name != "ADVICE.FRE"))), captured.Waves, captured.Graphics, captured.CouncilVideos);
        using var oldReader = Reader(ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(legacy)));
        Assert.Throws<InvalidDataException>(() => new ClassicProductionAdviceText(oldReader).Read(true, "Guard", false));
    }

    [Fact]
    public void Missing_production_advice_remains_missing_after_capture()
    {
        var captured = Capture(); Put("home/ADVICE.FRE", "@MILITARY\nLate source\n");
        using var reader = Reader(ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(captured)));
        Assert.Null(new ClassicProductionAdviceText(reader).Read(true, "Guard", false));
    }
}
