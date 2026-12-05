using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopHutMoveFiles
{
    internal static void Create(string path)
    {
        string root = Path.Combine(Path.GetTempPath(), "oc2-hut-content-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            FoundationSuite.WithDesktopHutMove((game, _, unit) =>
            {
                var resources = ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root);
                var view = new SinglePlayerDesktopPresentation { Cursor = new(18, 12) }.Capture() with { SelectedUnit = unit };
                var saved = new DesktopSinglePlayerSave(game.CaptureNativeOwner(), view, resources, false, OwnedList<byte>.Empty);
                File.WriteAllBytes(path, DesktopSinglePlayerSaveCodec.Encode(saved));
                File.WriteAllText(path + ".identity.json", ApplicationIdentity.Read(typeof(DesktopHutMoveFiles).Assembly,
                    typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
            });
        }
        finally { Directory.Delete(root, true); }
    }
    internal static void Compare(string first, string second)
    {
        var a = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(first));
        var b = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(second));
        FoundationSuite.CompareHutMoveOwners(a.Engine, b.Engine);
        Console.WriteLine("World, gameplay/presentation RNG and command state agree.");
    }
}
