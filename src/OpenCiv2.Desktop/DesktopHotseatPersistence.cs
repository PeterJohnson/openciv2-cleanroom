using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopHotseatPersistence
{
    internal static DesktopHotseatTaskSave Attach(HotseatDesktopGame owner, ClassicGameplayResources resources, bool prepareScenarioText,
        string path, IFileStorage storage, bool primary = false, IDesktopHotseatPersistence? persistence = null)
    {
        owner.ConfigureGraphics(() => resources.Graphics, resources.Artwork?.Selection);
        DesktopEncyclopedia.Attach(owner, () => resources);
        CoreSaveStatus Save(HotseatDesktopState state, byte[] tasks)
            => Write(new(state, resources, prepareScenarioText) { Tasks = new(tasks) }, owner.ManualSave.Resolve(path), storage);
        owner.ConfigureNativeSave(path, state => Save(state, []), primary);
        persistence?.Prepare(owner, Save);
        return Save;
    }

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

    internal static HotseatDesktopGame? Load(string path, string saveDirectory, SinglePlayerDesktopPresentation presentation,
        GameplayBundle? requested, IRuleHookCompiler? hooks, CancellationToken cancellation, byte[]? image = null,
        IDesktopHotseatPersistence? persistence = null, Func<SetupPrompt, Task<SetupReply>>? ask = null, DesktopHotseatReplay? recording = null)
    {
        cancellation.ThrowIfCancellationRequested();
        var saved = DesktopHotseatSaveCodec.Decode(image ?? DesktopRuleSelection.ReadContinuation(path, DesktopHotseatSaveCodec.MaximumBytes));
        var bundle = DesktopRuleSelection.Match(saved.State.Engine.ReadGameplay(), requested);
        IDesktopHotseatRestore? tasks = null;
        if (saved.Tasks.Count != 0)
        {
            if (persistence is null || ask is null)
            { throw new NotSupportedException("Use the desktop automation launcher to approve and resume these saved scripts."); }
            tasks = persistence.Read(saved.Tasks.ToArray(), saved.State.Engine);
            if (!tasks.Approve(ask, cancellation))
            { return null; }
        }
        cancellation.ThrowIfCancellationRequested();
        var storage = recording?.Initialize(saveDirectory) ?? DesktopGameStorage.Native(saveDirectory);
        var content = new DesktopClassicGameplayContent(saved.Resources, restored: true);
        var services = new LoadedSinglePlayerServices(saved.Resources.Context.Home,
            (_, _) => throw new InvalidOperationException("Native hotseat restoration must not run F06 loading"), bundle.Values,
            (runtime, files) =>
            {
                recording?.Bind(runtime);
                return content.Load(runtime, files.Starts, bundle, files.RecordBytes?.Map ?? new(runtime.World.Map), saved.PrepareScenarioText, saved.State.Engine.NativeScenarioId is not null);
            },
            new(new(false), 0, 0, "", "Diplomat", ""), content, presentation.Create,
            new ClassicPreferenceWriter(storage.Files), new(storage.Files),
            new(storage.Working, new(storage.Files, storage.Rename, storage.ChangeDirectory, () => "Auto")))
        { Bundle = bundle, RuleHooks = hooks };
        string destination = Path.Combine(storage.Working, "Hotseat-Loaded.oc2save");
        // The desktop factory owns release once invoked, including construction failure.
        var owner = HotseatDesktopGame.RestoreNative(saved.State, services, presentation, destination,
            _ => throw new InvalidOperationException("Native save binding is not installed"), content.Dispose, tasks?.PlayerAuthorizations,
            content.PlayNativeWave, content.PlayNativeTrack, tasks?.ScenarioAuthorizations);
        try
        {
            cancellation.ThrowIfCancellationRequested();
            owner.Music = content.Music;
            owner.StopEffects = content.StopEffects;
            owner.StartEffects = content.ActivateEffects;
            var save = Attach(owner, saved.Resources, saved.PrepareScenarioText, destination, storage.Files, primary: true);
            if (tasks is not null)
            { tasks.Attach(owner, save); }
            else
            { persistence?.Prepare(owner, save); }
            recording?.Attach(owner, saved.Resources, saved.PrepareScenarioText, presentation);
            return owner;
        }
        catch { owner.Dispose(); throw; }
    }
}
