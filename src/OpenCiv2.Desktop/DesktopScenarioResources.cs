using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopScenarioResources
{
    internal static SinglePlayerDesktopGame? Load(byte[] image, string saveDirectory, SinglePlayerDesktopPresentation presentation,
        GameplayBundle? requested, IRuleHookCompiler? hooks, CancellationToken cancellation,
        IDesktopScenarioPersistence? persistence, Func<SetupPrompt, Task<SetupReply>>? ask, DesktopNativeReplay? recording)
    {
        if (persistence is null || ask is null)
        { throw new NotSupportedException("Use the desktop automation launcher to approve and resume these saved scenario scripts."); }
        var (checkpoint, resources) = DesktopScenarioResourcesCodec.Decode(image, persistence.MaximumBytes);
        var resume = persistence.Read(checkpoint) ?? throw new InvalidDataException("Unknown desktop scenario checkpoint");
        var bundle = DesktopRuleSelection.Match(resume.Owner.ReadContent().Load().Gameplay.Bundle, requested);
        if (recording is not null && !resume.SupportsReplay)
        { throw new InvalidOperationException("Player step recording is not supported yet"); }
        if (!resume.Approve(ask, cancellation))
        { return null; }
        cancellation.ThrowIfCancellationRequested();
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
            var restored = SinglePlayerGame.RestoreNativeScenarioOwner(resume.Owner, services,
                content.PlayNativeWave, content.PlayNativeTrack, resume.Owner.Authorizations,
                new SystemPlatformClock(), authorizedPlayers: resume.PlayerAuthorizations);
            game = restored.Game;
            string path = Path.Combine(storage.Working, "Single-Loaded.oc2save");
            owner = new(game, () => throw new InvalidOperationException("Scenario save binding is not installed"), path, presentation, content.Dispose)
            { Music = content.Music, CosmicRuleEditor = DesktopCosmicRuleEditor.Bind(game), TribeRuleEditor = DesktopTribeRuleEditor.Bind(game), TerrainRuleEditor = DesktopTerrainRuleEditor.Bind(game), UnitRuleEditor = DesktopUnitRuleEditor.Bind(game, content), UnitSoundEditor = DesktopUnitSoundEditor.Bind(game, content), UnitAssetImporter = DesktopUnitAssetImporter.Bind(game, content), RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, content), ImprovementEditor = DesktopImprovementRuleEditor.Bind(game), RuleEditor = DesktopAdvanceRuleEditor.Bind(game), EventEditor = DesktopEventEditor.Bind(game, content), ScenarioModeEditor = DesktopScenarioFolders.Bind(game, content) };
            owner.ConfigureGraphics(() => content.Resources.Graphics, content.Resources.Artwork?.Selection);
            DesktopEncyclopedia.Attach(owner, () => content.Resources);
            if (resources.Text.Resources.All(resource => resource.Bytes is null))
            { DesktopPackageWorkspace.AttachWorldExport(owner, content); }
            resume.Attach(owner, restored, presentation, bytes => DesktopScenarioResourcesCodec.Encode(bytes, content.Resources, persistence.MaximumBytes));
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
