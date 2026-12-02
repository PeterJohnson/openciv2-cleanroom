using OpenCiv2.Contracts;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

/// <summary>S04 tribe output uses captured qualified home/scenario paths.</summary>
internal static class DesktopTribeRuleEditor
{
    internal static ITribeRuleEditor Bind(SinglePlayerGame game)
    {
        var storage = new ClassicStorage(Directory.GetCurrentDirectory());
        return game.TribeRuleEditor(new(storage, storage));
    }
}
