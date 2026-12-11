using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.FoundationCases;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopSinglePlayerFileChecks
{
    private static void NativeContentFiles(string storage)
    {
        var resources = ClassicGameplayResources.WithoutClassicFiles(storage, new(storage, storage, storage), "GAME", storage, storage);
        var view = new SinglePlayerDesktopState(new(10, 11), null, null, null, null, false, null, false, true);
        FoundationSuite.WithBundledGeneratedOwner((game, _) =>
        {
            var saved = new DesktopNativeContentSave(game.CaptureNativeScenarioOwner(), view, resources);
            byte[] image = DesktopNativeContentSaveCodec.Encode(saved);
            Require(image.SequenceEqual(DesktopNativeContentSaveCodec.Encode(DesktopNativeContentSaveCodec.Decode(image))), "native-content canonical envelope");
            foreach (int count in new[] { 0, 7, 40, image.Length - 1 }) Reject(() => DesktopNativeContentSaveCodec.Decode(image.AsSpan(0, count)));
            var corrupt = (byte[])image.Clone(); corrupt[^1] ^= 1; Reject(() => DesktopNativeContentSaveCodec.Decode(corrupt));
            Bad(bytes => bytes[7] = (byte)'2');
            Bad(bytes => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), int.MaxValue));
            int media = 12 + BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(8));
            Bad(bytes => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(media), -1));
            int cursor = media + 4 + BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(media));
            Bad(bytes => bytes[cursor + 8] = 2);
            var faults = new FaultStorage();
            foreach (int failure in new[] { 1, 2, 3 })
            {
                faults.Failure = failure;
                Require(DesktopNativeContentPersistence.Write(saved, "unused", faults) == CoreSaveStatus.Output, "native-content replacement failure reported");
            }
            Require(faults.Opens == 3 && faults.Closes == 2, "native-content failed outputs are closed");
            var display = new SinglePlayerDesktopPresentation();
            using var owner = LoadedGame.StartSelected("", SaveInput(), storage, 999, display, _ => throw new Exception("Unscripted load requested task approval"), CancellationToken.None, null, null, null)!;
            Require(display.Capture() == view && owner.CanSaveNative, "plain launcher restores exact view without original content or seed use");
            Require(owner.Save() == CoreSaveStatus.Success, "native-content loaded owner resaves");
            var again = DesktopNativeContentSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
            Require(NativeScenarioOwnerStateCodec.Encode(saved.Engine).SequenceEqual(NativeScenarioOwnerStateCodec.Encode(again.Engine)), "native-content restoration and resave do not advance the owner");
            using var cancel = new CancellationTokenSource(); cancel.Cancel();
            try { DesktopNativeContentPersistence.Load(image, storage, new(), null, null, cancel.Token, null, null); throw new Exception("Cancelled native content load ran"); }
            catch (OperationCanceledException) { }
            string SaveInput() { string path = Path.Combine(storage, "native-content.oc2save"); File.WriteAllBytes(path, image); return path; }
            void Bad(Action<byte[]> mutate)
            {
                var bytes = (byte[])image.Clone(); mutate(bytes);
                SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
                Reject(() => DesktopNativeContentSaveCodec.Decode(bytes));
            }
        });
        FoundationSuite.WithDeclaredScenarioOwner("scenario.wait()", (game, _) =>
        {
            var submitted = game.Player.Submit(new(SinglePlayerSession.Advance, new([])));
            while (game.AdvanceOne()) { }
            Require(game.Player.Result(submitted.Correlation.Command)!.Status.Terminal(), "script fixture reached a settled engine boundary");
            var engine = game.CaptureNativeScenarioOwner();
            Require(engine.RequiresTaskState && !game.CanCaptureUnscriptedNativeScenarioOwner, "enabled scenario scripts require the task-aware path even before activation");
            var faults = new FaultStorage();
            Reject(() => DesktopNativeContentPersistence.Write(new(engine, view, resources), "unused", faults));
            Require(faults.Opens == 0, "script-bearing owners reject before opening output");
        });
    }
}
