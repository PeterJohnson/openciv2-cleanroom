using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopSinglePlayerPersistence
{
    internal static DesktopPlayerSave Attach(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation presentation,
        DesktopClassicGameplayContent content, bool prepareScenarioText, string path, IFileStorage storage, bool primary = false)
    {
        owner.ConfigureGraphics(() => content.Resources.Graphics, content.Resources.Artwork?.Selection);
        DesktopEncyclopedia.Attach(owner, () => content.Resources);
        CoreSaveStatus Save(NativeSinglePlayerOwnerState engine, byte[] task)
            => Write(new(engine, presentation.Capture(), content.Resources, prepareScenarioText, new(task)), owner.ManualSave.Resolve(path), storage);
        owner.ConfigureNativeSave(path, engine => Save(engine, []), primary);
        return Save;
    }
    internal static CoreSaveStatus Write(DesktopSinglePlayerSave saved, string path, IFileStorage storage)
    {
        byte[] bytes = DesktopSinglePlayerSaveCodec.Encode(saved);
        using var output = storage.Replace(path);
        if (output is null)
        { return CoreSaveStatus.Output; }
        bool written = output.Item(bytes), closed = output.Close();
        return written && closed ? CoreSaveStatus.Success : CoreSaveStatus.Output;
    }
    internal static SinglePlayerDesktopGame? Load(byte[] image, string saveDirectory, SinglePlayerDesktopPresentation presentation,
        GameplayBundle? requested, IRuleHookCompiler? hooks, CancellationToken cancellation,
        IDesktopScenarioPersistence? persistence, Func<SetupPrompt, Task<SetupReply>>? ask)
    {
        cancellation.ThrowIfCancellationRequested();
        var saved = DesktopSinglePlayerSaveCodec.Decode(image);
        var bundle = DesktopRuleSelection.Match(saved.Engine.ReadGameplay(), requested);
        IDesktopPlayerRestore? tasks = null;
        if (saved.PlayerTask.Count != 0)
        {
            if (persistence is null || ask is null)
            { throw new NotSupportedException("Use the desktop automation launcher to approve and resume this saved player script."); }
            tasks = persistence.ReadPlayer(saved.PlayerTask.ToArray(), saved.Engine);
            if (!tasks.Approve(ask, cancellation))
            { return null; }
        }
        var storage = DesktopGameStorage.Native(saveDirectory);
        var content = new DesktopClassicGameplayContent(saved.Resources, restored: true);
        SinglePlayerGame? game = null;
        SinglePlayerDesktopGame? owner = null;
        try
        {
            var services = new LoadedSinglePlayerServices(saved.Resources.Context.Home,
                (_, _) => throw new InvalidOperationException("Native single-player restoration must not run F06 loading"), bundle.Values,
                (runtime, files) => content.Load(runtime, files.Starts, bundle, files.RecordBytes?.Map ?? new(runtime.World.Map), saved.PrepareScenarioText),
                new(new(false), 0, 0, "", "Diplomat", ""), content, presentation.Create,
                new ClassicPreferenceWriter(storage.Files), new(storage.Files),
                new(storage.Working, new(storage.Files, storage.Rename, storage.ChangeDirectory, () => "Auto")))
            { Bundle = bundle, RuleHooks = hooks };
            var restored = SinglePlayerGame.RestoreNativeOwner(saved.Engine, services, new SystemPlatformClock(), tasks?.PlayerAuthorizations);
            game = restored.Game;
            presentation.Restore(saved.View);
            string path = Path.Combine(storage.Working, "Single-Loaded.oc2save");
            owner = new(game, () => throw new InvalidOperationException("Native save binding is not installed"), path, presentation, content.Dispose)
            { Music = content.Music, CosmicRuleEditor = DesktopCosmicRuleEditor.Bind(game), TribeRuleEditor = DesktopTribeRuleEditor.Bind(game), TerrainRuleEditor = DesktopTerrainRuleEditor.Bind(game), UnitRuleEditor = DesktopUnitRuleEditor.Bind(game, content), UnitSoundEditor = DesktopUnitSoundEditor.Bind(game, content), UnitAssetImporter = DesktopUnitAssetImporter.Bind(game, content), RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, content), ImprovementEditor = DesktopImprovementRuleEditor.Bind(game), RuleEditor = DesktopAdvanceRuleEditor.Bind(game), EventEditor = DesktopEventEditor.Bind(game, content), ScenarioModeEditor = DesktopScenarioFolders.Bind(game, content) };
            var save = Attach(owner, presentation, content, saved.PrepareScenarioText, path, storage.Files, primary: true);
            if (tasks is not null)
            { tasks.Attach(owner, restored, save); }
            else
            {
                owner.FollowOnAttach = saved.Engine.PendingPlayerCommand;
                persistence?.PreparePlayer(owner, save);
            }
            cancellation.ThrowIfCancellationRequested();
            owner.Installed += content.ActivateEffects;
            return owner;
        }
        catch
        {
            if (owner is not null)
            { owner.Dispose(); }
            else
            { game?.Dispose(); content.Dispose(); }
            throw;
        }
    }
}
