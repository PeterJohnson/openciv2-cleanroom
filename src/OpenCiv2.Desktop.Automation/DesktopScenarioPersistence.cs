using OpenCiv2.App;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

internal sealed class DesktopScenarioPersistence : IDesktopScenarioPersistence
{
    public int MaximumBytes => DesktopScenarioCheckpointCodec.MaximumBytes;
    public IDesktopScenarioRestore? Read(byte[] bytes) => DesktopScenarioCheckpointCodec.Recognizes(bytes)
        ? new Restoration(DesktopScenarioCheckpointCodec.Decode(bytes)) : null;
    public void Prepare(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation presentation)
        => owner.SetContinuation(new Continuation(owner, presentation));
    private static IScriptMachine Machine(string source, ScriptLimits limits, ScriptProfile profile) => new IsolatedLuaMachine(source, limits, profile);

    private sealed class Restoration(DesktopScenarioCheckpoint saved) : IDesktopScenarioRestore
    {
        public NativeScenarioOwnerState Owner => saved.Engine.Owner;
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
        public void Attach(SinglePlayerDesktopGame owner, OwnedList<IScenarioClient> clients, SinglePlayerDesktopPresentation presentation)
        {
            var tasks = DeclaredScenarioTasks.Restore(owner.Game, clients, saved.Engine, Machine);
            try
            {
                presentation.Restore(saved.View);
                owner.SetContinuation(new Continuation(owner, presentation, tasks, saved.Engine.Owner.PendingPlayerCommand));
            }
            catch { tasks.Dispose(); throw; }
        }
    }

    private sealed class Continuation(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation presentation,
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
            string path = Path.GetFullPath(owner.SavePath);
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
        public void Dispose()
        { if (disposed) { return; } disposed = true; tasks?.Dispose(); tasks = null; }
    }
}
