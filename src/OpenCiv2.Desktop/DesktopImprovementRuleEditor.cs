using OpenCiv2.Contracts;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

/// <summary>S04 improvement/wonder output uses captured qualified home/scenario paths.</summary>
internal static class DesktopImprovementRuleEditor
{
    internal static IImprovementRuleEditor Bind(SinglePlayerGame game) => game.ImprovementRuleEditor(
        new(new ClassicStorage(Directory.GetCurrentDirectory())));
}
