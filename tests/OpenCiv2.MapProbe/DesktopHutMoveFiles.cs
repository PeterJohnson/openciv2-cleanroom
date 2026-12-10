using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopHutMoveFiles
{
    internal static void CreateScenario(string path, bool nativeText = false)
    {
        string root = Path.Combine(Path.GetTempPath(), "oc2-scenario-capture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            void Write(SinglePlayerGame game, SessionRuntime runtime, OpenCiv2.Contracts.UnitTarget unit)
            {
                var resources = ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root);
                File.WriteAllBytes(path, NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                File.WriteAllBytes(path + ".resources", ClassicGameplayResourcesCodec.Encode(resources));
                var position = runtime.World.Entities.Units.At(unit.Slot).Position;
                File.WriteAllText(path + ".view.json", System.Text.Json.JsonSerializer.Serialize(new { position.X, position.Y, Slot = unit.Slot.Value, Token = unit.Token.Value }));
                File.WriteAllText(path + ".identity.json", ApplicationIdentity.Read(typeof(DesktopHutMoveFiles).Assembly,
                    typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
            }
            if (nativeText) FoundationSuite.WithDesktopNativeCaptureText((game, runtime, unit, _) => Write(game, runtime, unit));
            else FoundationSuite.WithDesktopScenarioCaptureMove((game, runtime, unit, _) => Write(game, runtime, unit));
        }
        finally { Directory.Delete(root, true); }
    }

    internal static void CompareScenario(string first, string second)
    {
        FoundationSuite.CompareScenarioCaptureOwners(NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(first)),
            NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(second)));
        Console.WriteLine("Scenario world, gameplay/presentation RNG, private notices and command state agree.");
    }

    internal static void Create(string path, bool capture = false)
    {
        string root = Path.Combine(Path.GetTempPath(), "oc2-hut-content-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            void Write(SinglePlayerGame game, SessionRuntime runtime, OpenCiv2.Contracts.UnitTarget unit)
            {
                var resources = ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root);
                var view = new SinglePlayerDesktopPresentation { Cursor = runtime.World.Entities.Units.At(unit.Slot).Position }.Capture() with { SelectedUnit = unit };
                var saved = new DesktopSinglePlayerSave(game.CaptureNativeOwner(), view, resources, false, OwnedList<byte>.Empty);
                File.WriteAllBytes(path, DesktopSinglePlayerSaveCodec.Encode(saved));
                File.WriteAllText(path + ".identity.json", ApplicationIdentity.Read(typeof(DesktopHutMoveFiles).Assembly,
                    typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
            }
            if (capture) FoundationSuite.WithDesktopCaptureMove((game, runtime, unit, _) => Write(game, runtime, unit));
            else FoundationSuite.WithDesktopHutMove(Write);
        }
        finally { Directory.Delete(root, true); }
    }
    internal static void Compare(string first, string second)
    {
        var a = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(first));
        var b = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(second));
        FoundationSuite.CompareArrivalMoveOwners(a.Engine, b.Engine);
        Console.WriteLine("World, gameplay/presentation RNG and command state agree.");
    }
}
