using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Authored_throne_text_uses_retained_game_file_and_language_after_source_removal()
    {
        Put("scenario/OPTIONS.FRE", "@THRONE\nSelected introduction\n@END\n");
        Put("home/OPTIONS.FRE", "@ADDTOTHRONE\nHome choice, ^ %STRING0\n@END\n");
        var saved = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(Capture()));
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var process = new ProcessContext(); var world = new GameState(process); world.Map.Allocate(new(8, 8));
        var content = new ClassicGameplayContent(new(), saved.Context.Directories(), new(saved.Open), TextCase.Ascii)
            .Load(process.Rules, new(), new(), GameplayContent.Builtin.Values, new(world.Map), new Media(saved),
                lines => lines, "Food", "Spy", saved.Context.MissionFilename);
        var text = content.Throne()!;
        Assert.Equal("Selected introduction ", text.Introduction);
        Assert.Equal("Home choice, ^ %STRING0 ", text.Selection);
        Assert.Equal(text, content.Throne());
    }
}
