using OpenCiv2.App;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

internal sealed class DesktopScenarioPersistence(PlayerStepSource? player = null) : IDesktopScenarioPersistence
{
    public int MaximumBytes => DesktopScenarioCheckpointCodec.PlayerMaximumBytes;
    public IDesktopScenarioRestore? Read(byte[] bytes) => DesktopScenarioCheckpointCodec.RecognizesPlayer(bytes)
        ? new PlayerRestoration(DesktopScenarioCheckpointCodec.DecodePlayer(bytes))
        : DesktopScenarioCheckpointCodec.Recognizes(bytes) ? new Restoration(DesktopScenarioCheckpointCodec.Decode(bytes)) : null;
    public void Prepare(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation presentation, Func<byte[], byte[]> archive)
    {
        if (player is not null)
        { owner.SetContinuation(new PlayerContinuation(owner, presentation, archive, player)); }
        else if (owner.Game.ScenarioScriptsEnabled)
        { owner.SetContinuation(new Continuation(owner, presentation, archive)); }
    }
    public void PreparePlayer(SinglePlayerDesktopGame owner, DesktopPlayerSave save)
    {
        if (player is not null)
        { owner.SetContinuation(new OrdinaryContinuation(owner, save, player)); }
    }
    public IDesktopPlayerRestore ReadPlayer(byte[] bytes, NativeSinglePlayerOwnerState engine)
        => new OrdinaryRestoration(engine, PlayerScenarioCheckpointCodec.DecodeOrdinary(bytes, engine));

    private sealed class OrdinaryRestoration(NativeSinglePlayerOwnerState engine, OrdinaryPlayerCheckpoint saved) : IDesktopPlayerRestore
    {
        private bool approved;
        public OwnedList<ClientIdentity> PlayerAuthorizations => approved ? engine.PlayerAuthorizations
            : throw new InvalidOperationException("Approve saved player tasks before restoring authority");
        public bool Approve(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation)
        {
            approved = false;
            var reply = ask(new("resume-player-scripts", "Resume saved player script",
                "Load archived script " + saved.Definition.Name + " (state version " + saved.Definition.StateVersion + ", "
                    + (saved.Player?.Status.ToString() ?? "Ready") + "). It can issue commands with your ordinary player access. "
                    + "Ready scripts wait for Start; paused scripts wait for Resume.",
                [new(0, "Resume saved game and script")], CancelLabel: "Cancel loading"))
                .WaitAsync(cancellation).GetAwaiter().GetResult();
            if (reply.Choice < 0)
            { return false; }
            if (reply.Choice != 0)
            { throw new InvalidDataException("Unknown player task resume choice"); }
            approved = true;
            return true;
        }
        public void Attach(SinglePlayerDesktopGame owner, NativeSinglePlayerOwnerRestoration restoration, DesktopPlayerSave save)
        {
            if (!approved)
            { throw new InvalidOperationException("Saved player script was not approved"); }
            var tasks = PlayerScenarioTasks.RestoreOrdinary(restoration, engine, saved, Machine);
            try
            { owner.SetContinuation(new OrdinaryContinuation(owner, save, saved.Definition, tasks, engine.PendingPlayerCommand)); }
            catch { tasks.Dispose(); throw; }
        }
    }
    private sealed class OrdinaryContinuation(SinglePlayerDesktopGame owner, DesktopPlayerSave save,
        PlayerStepSource definition, PlayerScenarioTasks? restored = null, CommandId? restoredCommand = null) : IDesktopGameContinuation
    {
        private PlayerScenarioTasks? tasks = restored;
        private bool attached, disposed;
        public bool CanSave => !disposed && tasks?.CanCapture == true;
        public IDesktopAutomation Attach(SessionPanel panel)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (attached)
            { throw new InvalidOperationException("Player task controls already attached"); }
            tasks ??= new(owner.Game, definition, Machine);
            attached = true;
            if (restoredCommand is { } command)
            { panel.Follow(command); }
            return new DesktopPlayerScenarioScripts(owner.Game, panel, tasks, externalOwner: true);
        }
        public CoreSaveStatus Save()
        {
            if (!CanSave)
            { throw new InvalidOperationException("Wait for a settled player step before saving"); }
            var captured = tasks!.CaptureOrdinary();
            return save(captured.Engine, captured.Task);
        }
        public void Dispose() { if (disposed) { return; } disposed = true; tasks?.Dispose(); tasks = null; }
    }
    private static IScriptMachine Machine(string source, ScriptLimits limits, ScriptProfile profile) => new IsolatedLuaMachine(source, limits, profile);

    private sealed class Restoration(DesktopScenarioCheckpoint saved) : IDesktopScenarioRestore
    {
        public NativeScenarioOwnerState Owner => saved.Engine.Owner;
        public bool SupportsReplay => true;
        public OwnedList<ClientIdentity> PlayerAuthorizations => OwnedList<ClientIdentity>.Empty;
        public bool Approve(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation)
        {
            var reply = ask(new("resume-scenario-scripts", "Resume scenario scripts",
                "Resume " + Owner.ScenarioId + " with its saved tasks: " + string.Join(", ", saved.Engine.Tasks.Select(t => t.Id))
                    + ". These scripts can read granted hidden state and change the game.",
                [new(0, "Resume saved scenario")], CancelLabel: "Cancel loading"))
                .WaitAsync(cancellation).GetAwaiter().GetResult();
            if (reply.Choice < 0)
            { return false; }
            if (reply.Choice != 0)
            { throw new InvalidDataException("Unknown scenario resume choice"); }
            return true;
        }
        public void Attach(SinglePlayerDesktopGame owner, NativeScenarioOwnerRestoration restoration, SinglePlayerDesktopPresentation presentation, Func<byte[], byte[]> archive)
        {
            var tasks = DeclaredScenarioTasks.Restore(owner.Game, restoration.Scenarios, saved.Engine, Machine);
            try
            {
                presentation.Restore(saved.View);
                owner.SetContinuation(new Continuation(owner, presentation, archive, tasks, saved.Engine.Owner.PendingPlayerCommand));
            }
            catch { tasks.Dispose(); throw; }
        }
    }

    private sealed class PlayerRestoration(DesktopPlayerScenarioCheckpoint saved) : IDesktopScenarioRestore
    {
        private bool approved;
        public NativeScenarioOwnerState Owner => saved.Engine.Scenario.Owner;
        public bool SupportsReplay => false;
        public OwnedList<ClientIdentity> PlayerAuthorizations => approved ? Owner.PlayerAuthorizations
            : throw new InvalidOperationException("Approve saved player tasks before restoring authority");
        public bool Approve(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation)
        {
            approved = false;
            string scenario = saved.Engine.Scenario.Tasks.Count == 0 ? ""
                : " Scenario tasks: " + string.Join(", ", saved.Engine.Scenario.Tasks.Select(t => t.Id))
                    + ". These scenario scripts can read granted hidden state and change the game.";
            var reply = ask(new("resume-player-scenario-scripts", "Resume saved scripts",
                "Load " + Owner.ScenarioId + " with archived player script " + saved.Engine.Definition.Name
                    + " (state version " + saved.Engine.Definition.StateVersion + ", " + (saved.Engine.Player?.Status.ToString() ?? "Ready")
                    + "). This player script can issue commands with your ordinary player access. Ready scripts wait for Start; paused scripts wait for Resume."
                    + scenario, [new(0, "Resume saved game and scripts")], CancelLabel: "Cancel loading"))
                .WaitAsync(cancellation).GetAwaiter().GetResult();
            if (reply.Choice < 0)
            { return false; }
            if (reply.Choice != 0)
            { throw new InvalidDataException("Unknown player task resume choice"); }
            approved = true;
            return true;
        }
        public void Attach(SinglePlayerDesktopGame owner, NativeScenarioOwnerRestoration restoration, SinglePlayerDesktopPresentation presentation, Func<byte[], byte[]> archive)
        {
            if (!approved)
            { throw new InvalidOperationException("Saved scripts were not approved"); }
            var tasks = PlayerScenarioTasks.Restore(restoration, saved.Engine, Machine);
            try
            {
                presentation.Restore(saved.View);
                owner.SetContinuation(new PlayerContinuation(owner, presentation, archive, saved.Engine.Definition, tasks, Owner.PendingPlayerCommand));
            }
            catch { tasks.Dispose(); throw; }
        }
    }

    private sealed class PlayerContinuation(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation presentation, Func<byte[], byte[]> archive,
        PlayerStepSource definition, PlayerScenarioTasks? restored = null, CommandId? restoredCommand = null) : IDesktopGameContinuation
    {
        private PlayerScenarioTasks? tasks = restored;
        private bool attached, disposed;
        public bool CanSave => !disposed && tasks?.CanCapture == true;
        public IDesktopAutomation Attach(SessionPanel panel)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (attached)
            { throw new InvalidOperationException("Player task controls already attached"); }
            tasks ??= new(owner.Game, definition, Machine);
            attached = true;
            if (restoredCommand is { } command)
            { panel.Follow(command); }
            return new DesktopPlayerScenarioScripts(owner.Game, panel, tasks, externalOwner: true);
        }
        public CoreSaveStatus Save()
        {
            if (!CanSave)
            { throw new InvalidOperationException("Wait for a settled player and scenario step before saving"); }
            return Write(owner.SavePath, archive(DesktopScenarioCheckpointCodec.EncodePlayer(tasks!.Capture(), presentation.Capture())));
        }
        public void Dispose()
        { if (disposed) { return; } disposed = true; tasks?.Dispose(); tasks = null; }
    }

    private sealed class Continuation(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation presentation, Func<byte[], byte[]> archive,
        DeclaredScenarioTasks? restored = null, CommandId? restoredCommand = null) : IDesktopGameContinuation
    {
        private DeclaredScenarioTasks? tasks = restored;
        private bool attached, disposed;
        public bool CanSave => !disposed && tasks?.AtCheckpoint == true && owner.Game.CanCaptureNativeScenarioOwner;
        public IDesktopAutomation Attach(SessionPanel panel)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (attached)
            { throw new InvalidOperationException("Scenario controls already attached"); }
            tasks ??= new(owner.Game, Machine);
            attached = true;
            if (restoredCommand is { } command)
            { panel.Follow(command); }
            return new DesktopScenarioScripts(owner.Game, panel, tasks, () => CanSave);
        }
        public CoreSaveStatus Save()
        {
            if (!CanSave)
            { throw new InvalidOperationException("Wait for a settled scenario step before saving"); }
            byte[] bytes = DesktopScenarioCheckpointCodec.Encode(tasks!.Capture(), presentation.Capture());
            return Write(owner.SavePath, archive(bytes));
        }
        public void Dispose()
        { if (disposed) { return; } disposed = true; tasks?.Dispose(); tasks = null; }
    }
    private static CoreSaveStatus Write(string destination, byte[] bytes)
    {
        string path = Path.GetFullPath(destination);
        string temporary = Path.Combine(Path.GetDirectoryName(path)!, ".oc2-" + Guid.NewGuid().ToString("N") + ".tmp");
        bool created = false;
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { created = true; file.Write(bytes); file.Flush(flushToDisk: true); }
            File.Move(temporary, path, overwrite: true);
            created = false;
            return CoreSaveStatus.Success;
        }
        finally { if (created) { File.Delete(temporary); } }
    }
}
