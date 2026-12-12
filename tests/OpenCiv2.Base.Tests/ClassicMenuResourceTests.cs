using OpenCiv2.Base;
using OpenCiv2.FoundationCases;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Menus_use_captured_language_rows_after_sources_are_deleted()
    {
        Put("scenario/MENU.FRE", FoundationSuite.ClassicMenuFixture());
        Put("home/MENU.FRE", "@GAME\nNot selected\n");
        var captured = Capture(); Assert.True(captured.Menus.IsCaptured);
        byte[] image = ClassicGameplayResourcesCodec.Encode(captured);
        Directory.Delete(Home, true); Directory.Delete(Scenario, true);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.Equal(captured.Menus.Read(), restored.Menus.Read());
        Assert.Equal("_GAME café", restored.Menus.Read().Groups[0].Label);
        var legacyText = new ClassicTextSnapshot(new(captured.Text.Resources.Where(r => r.Name is not ("MENU.FRE" or "HERALD.FRE" or "HELP.FRE"))));
        var legacy = new ClassicGameplayResources(captured.Working, captured.Context, captured.ScenarioDirectory, captured.MediaHome, legacyText, captured.Waves);
        var old = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(legacy));
        Assert.False(old.Menus.IsCaptured);
        Assert.Null(old.Menus.HeraldWarning());
        Assert.Null(old.Menus.EventHelp("TURN"));
        Assert.Throws<InvalidOperationException>(() => old.Menus.Read());
    }
    [Fact]
    public void Missing_menu_observations_do_not_reread_later_files()
    {
        var absent = Capture();
        Put("home/HERALD.FRE", "@HERALDWARNING\nAdded later\n");
        Put("home/HELP.FRE", "@HELPTURN\nAdded later\n");
        Assert.Null(absent.Menus.HeraldWarning());
        Assert.Null(absent.Menus.EventHelp("TURN"));
        Put("home/MENU.FRE", FoundationSuite.ClassicMenuFixture());
        Assert.True(absent.Menus.IsCaptured); Assert.Empty(absent.Menus.Read().Groups);
        Assert.Equal("GAME", absent.Menus.Read().MissingSection);
        var unselected = ClassicGameplayResources.WithoutClassicFiles(root, Directories, "OPTIONS", Scenario, Home);
        Assert.True(unselected.Menus.IsCaptured); Assert.Empty(unselected.Menus.Read().Groups);
    }
}
