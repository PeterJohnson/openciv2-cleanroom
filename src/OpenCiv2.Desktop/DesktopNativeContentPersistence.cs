using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopNativeContentPersistence
{
    internal static void Attach(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation presentation,
        DesktopClassicGameplayContent content, string path, OpenCiv2.IO.IFileStorage storage)
    {
        owner.ConfigureNativeContentSave(path, engine => Write(new(engine, presentation.Capture(), content.Resources), owner.ManualSave.Resolve(path), storage));
    }
    internal static CoreSaveStatus Write(DesktopNativeContentSave saved, string path, OpenCiv2.IO.IFileStorage storage)
    {
        byte[] bytes = DesktopNativeContentSaveCodec.Encode(saved);
        using var output = storage.Replace(path);
        if (output is null)
        { return CoreSaveStatus.Output; }
        bool written = output.Item(bytes), closed = output.Close();
        return written && closed ? CoreSaveStatus.Success : CoreSaveStatus.Output;
    }
    internal static SinglePlayerDesktopGame? Load(byte[] image, string saveDirectory, SinglePlayerDesktopPresentation presentation,
        GameplayBundle? requested, IRuleHookCompiler? hooks, CancellationToken cancellation,
        IDesktopScenarioPersistence? persistence, DesktopNativeReplay? recording)
    {
        var saved = DesktopNativeContentSaveCodec.Decode(image);
        var bundle = DesktopRuleSelection.Match(saved.Engine.ReadContent().Load().Gameplay.Bundle, requested);
        cancellation.ThrowIfCancellationRequested();
        var resources = saved.Resources;
        var storage = recording?.Initialize(resources, saveDirectory) ?? DesktopGameStorage.Native(saveDirectory);
        var content = new DesktopClassicGameplayContent(resources, restored: true);
        if (recording is not null)
        { content.ResourcesChanged += recording.UseResources; content.SoundPublished += recording.SoundPublished; content.GraphicsPublished += recording.GraphicsPublished; }
        SinglePlayerGame? game = null;
        SinglePlayerDesktopGame? owner = null;
        try
        {
            var services = new LoadedSinglePlayerServices(resources.Context.Home,
                (_, _) => throw new InvalidOperationException("Native scenario restoration must not run F06 loading"), bundle.Values,
                (runtime, files) =>
                {
                    recording?.Bind(runtime, resources.Working);
                    return content.Load(runtime, files.Starts, bundle, files.RecordBytes?.Map ?? new(runtime.World.Map), true, nativeEvents: true);
                }, new(new(false), 0, 0, "", "Diplomat", ""), content, presentation.Create,
                new ClassicPreferenceWriter(storage.Files), new(storage.Files),
                new(storage.Working, new(storage.Files, storage.Rename, storage.ChangeDirectory, () => "Auto")))
            { Bundle = bundle, RuleHooks = hooks };
            var restored = SinglePlayerGame.RestoreNativeScenarioOwner(saved.Engine, services,
                content.PlayNativeWave, content.PlayNativeTrack, new([]),
                new SystemPlatformClock());
            game = restored.Game;
            string path = Path.Combine(storage.Working, "Single-Loaded.oc2save");
            owner = new(game, () => throw new InvalidOperationException("Scenario save binding is not installed"), path, presentation, content.Dispose)
            { Music = content.Music, CosmicRuleEditor = DesktopCosmicRuleEditor.Bind(game), TribeRuleEditor = DesktopTribeRuleEditor.Bind(game), TerrainRuleEditor = DesktopTerrainRuleEditor.Bind(game), UnitRuleEditor = DesktopUnitRuleEditor.Bind(game, content), UnitSoundEditor = DesktopUnitSoundEditor.Bind(game, content), UnitAssetImporter = DesktopUnitAssetImporter.Bind(game, content), RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, content), ImprovementEditor = DesktopImprovementRuleEditor.Bind(game), RuleEditor = DesktopAdvanceRuleEditor.Bind(game), EventEditor = DesktopEventEditor.Bind(game, content), ScenarioModeEditor = DesktopScenarioFolders.Bind(game, content) };
            owner.ConfigureGraphics(() => content.Resources.Graphics, content.Resources.Artwork?.Selection);
            DesktopEncyclopedia.Attach(owner, () => content.Resources);
            presentation.Restore(saved.View);
            owner.FollowOnAttach = saved.Engine.PendingPlayerCommand;
            Attach(owner, presentation, content, path, storage.Files);
            if (resources.Text.Resources.All(resource => resource.Bytes is null))
            { DesktopPackageWorkspace.AttachWorldExport(owner, content); }
            persistence?.Prepare(owner, presentation, bytes => DesktopScenarioResourcesCodec.Encode(bytes, content.Resources, persistence.MaximumBytes));
            recording?.Attach(owner, presentation);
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
