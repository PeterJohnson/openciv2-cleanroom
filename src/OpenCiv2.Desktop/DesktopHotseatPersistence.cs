using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopHotseatPersistence
{
    internal static void Attach(HotseatDesktopGame owner, ClassicGameplayResources resources, bool prepareScenarioText,
        string path, IFileStorage storage, bool primary = false) =>
        owner.ConfigureNativeSave(path, state => Write(new(state, resources, prepareScenarioText), path, storage), primary);

    internal static CoreSaveStatus Write(DesktopHotseatSave saved, string path, IFileStorage storage)
    {
        // Capture/admission/encoding completes before opening the atomic replacement.
        byte[] bytes = DesktopHotseatSaveCodec.Encode(saved);
        using var output = storage.Replace(path);
        if (output is null)
        { return CoreSaveStatus.Output; }
        bool written = output.Item(bytes), closed = output.Close();
        return written && closed ? CoreSaveStatus.Success : CoreSaveStatus.Output;
    }

    internal static HotseatDesktopGame Load(string path, string saveDirectory, SinglePlayerDesktopPresentation presentation,
        GameplayBundle? requested, IRuleHookCompiler? hooks, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var saved = DesktopHotseatSaveCodec.Decode(DesktopRuleSelection.ReadContinuation(path, DesktopHotseatSaveCodec.MaximumBytes));
        var bundle = DesktopRuleSelection.Match(saved.State.Engine.ReadGameplay(), requested);
        if (bundle.CustomMode)
        { throw new NotSupportedException("Custom-rule hotseat games are not available yet."); }
        var storage = DesktopGameStorage.Native(saveDirectory);
        var content = new DesktopHotseatContent(saved.Resources);
        var services = new LoadedSinglePlayerServices(saved.Resources.Context.Home,
            (_, _) => throw new InvalidOperationException("Native hotseat restoration must not run F06 loading"), bundle.Values,
            (runtime, files) => content.Load(runtime, files.Starts, bundle, files.RecordBytes?.Map ?? new(runtime.World.Map), saved.PrepareScenarioText),
            new(new(false), 0, 0, "", "Diplomat", ""), content, presentation.Create,
            new ClassicPreferenceWriter(storage.Files), new(storage.Files),
            new(storage.Working, new(storage.Files, storage.Rename, storage.ChangeDirectory, () => "Auto")))
        { Bundle = bundle, RuleHooks = hooks };
        string destination = Path.Combine(storage.Working, "Loaded.oc2save");
        // The desktop factory owns release once invoked, including construction failure.
        var owner = HotseatDesktopGame.RestoreNative(saved.State, services, presentation, destination,
            _ => throw new InvalidOperationException("Native save binding is not installed"), content.Dispose);
        try
        {
            cancellation.ThrowIfCancellationRequested();
            Attach(owner, saved.Resources, saved.PrepareScenarioText, destination, storage.Files, primary: true);
            return owner;
        }
        catch { owner.Dispose(); throw; }
    }
}
