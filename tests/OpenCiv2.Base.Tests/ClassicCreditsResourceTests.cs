using OpenCiv2.Base;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Credits_capture_keeps_all_modes_and_absences_after_source_removal()
    {
        Put("scenario/CREDITS.FRE", "@CREDITS\n^Café\n\nLiteral %STRING0\n@END\n");
        Put("home/MPCREDITS.FRE", "@CREDITS\nMultiplayer authors\n");
        Put("home/FCREDITS.FRE", "@CREDITS\n@END\n");
        var captured = Capture(); Assert.True(captured.Credits.IsCaptured);
        var image = ClassicGameplayResourcesCodec.Encode(captured);
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.Equal("Café", restored.Credits.Read("base")!.Blocks[0].Text);
        Assert.Equal(CreditBlockKind.Blank, restored.Credits.Read("base")!.Blocks[1].Kind);
        Assert.Equal("Multiplayer authors", restored.Credits.Read("multiplayer")!.Blocks.Single().Text);
        Assert.Empty(restored.Credits.Read("fantastic-worlds")!.Blocks); Assert.Null(restored.Credits.Read("scenarios"));
        var legacyText = new ClassicTextSnapshot(new(captured.Text.Resources.Where(r => !r.Name.Contains("CREDITS", StringComparison.Ordinal))));
        var legacy = new ClassicGameplayResources(captured.Working, captured.Context, captured.ScenarioDirectory, captured.MediaHome,
            legacyText, captured.Waves, captured.Graphics, captured.CouncilVideos);
        var old = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(legacy));
        Assert.False(old.Credits.IsCaptured);
        Assert.Throws<InvalidOperationException>(() => old.Credits.Read("base"));
        Assert.True(restored.Credits.IsCaptured);
    }
}
