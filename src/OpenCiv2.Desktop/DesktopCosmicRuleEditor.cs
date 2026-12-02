using OpenCiv2.Contracts;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

/// <summary>S04 resource reads and output use the captured content home/scenario paths.</summary>
internal static class DesktopCosmicRuleEditor
{
    internal static ICosmicRuleEditor Bind(SinglePlayerGame game) => game.CosmicRuleEditor(
        new(new ClassicStorage(Directory.GetCurrentDirectory())));
}
