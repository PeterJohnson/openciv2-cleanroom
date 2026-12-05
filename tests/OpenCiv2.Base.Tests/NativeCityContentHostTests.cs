using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Native_city_selection_does_not_read_or_apply_classic_city_resources()
    {
        var process = new ProcessContext(); var world = new GameState(process); world.Map.Allocate(new(8, 8));
        var preferences = new CityPreferences { NoDefend = 7, Count = 1 }; preferences.BuildOrder[0] = 2;
        var content = new ClassicGameplayContent(new(), Directories,
            new((_, _) => throw new InvalidOperationException("Classic text must not be read at native composition")), TextCase.Ascii)
            .Load(process.Rules, preferences, new(), GameplayContent.Builtin.Values, new(world.Map), new Media(Capture()),
                lines => lines, "Food", " (Spy)", loadCityContent: false);
        Assert.Empty(content.Names.Layers); Assert.Same(preferences, content.CityPreferences);
        Assert.Equal(7, preferences.NoDefend); Assert.Equal(1, preferences.Count); Assert.Equal(2, preferences.BuildOrder[0]);
    }
}
