using OpenCiv2.Contracts;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

/// <summary>S04 uses qualified captured home/scenario paths; native publication never changes cwd.</summary>
internal static class DesktopAdvanceRuleEditor
{
    internal static IAdvanceRuleEditor Bind(SinglePlayerGame game) => game.AdvanceRuleEditor(
        new(new ClassicStorage(Directory.GetCurrentDirectory())));
}
