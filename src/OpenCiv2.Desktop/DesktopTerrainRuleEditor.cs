using OpenCiv2.Contracts;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

/// <summary>S04 terrain output uses captured qualified home/scenario paths.</summary>
internal static class DesktopTerrainRuleEditor
{
    internal static ITerrainRuleEditor Bind(SinglePlayerGame game) => game.TerrainRuleEditor(
        new(new ClassicStorage(Directory.GetCurrentDirectory())));
}
