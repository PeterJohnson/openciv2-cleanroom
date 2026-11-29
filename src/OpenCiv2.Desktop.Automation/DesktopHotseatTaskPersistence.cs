using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

internal sealed class DesktopHotseatTaskPersistence(PlayerStepSource? selected = null, string? coroutine = null, string? coroutineName = null) : IDesktopHotseatPersistence
{
    public bool SupportsScenarioTasks => true;
    public void Prepare(HotseatDesktopGame owner, DesktopHotseatTaskSave save)
    {
        if (owner.ScenarioScriptsEnabled)
        { owner.SetContinuation(new DesktopHotseatScenarioPersistence.Continuation(owner, save, selected, coroutine, coroutineName)); }
        else if (selected is not null)
        { owner.SetContinuation(new Continuation(owner, save, selected)); }
    }
    public IDesktopHotseatRestore Read(byte[] bytes, NativeHotseatOwnerState engine)
        => engine.ScenarioScriptsEnabled ? new DesktopHotseatScenarioPersistence.Restoration(bytes, engine)
            : new Restoration(engine, HotseatPlayerCheckpointCodec.Decode(bytes, engine));

    private sealed class Restoration(NativeHotseatOwnerState engine, HotseatPlayerCheckpoint saved) : IDesktopHotseatRestore
    {
        private bool approved;
        public OwnedList<ClientIdentity> PlayerAuthorizations => approved ? engine.PlayerAuthorizations
            : throw new InvalidOperationException("Approve the saved hotseat scripts before restoring authority");
        public bool Approve(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation)
        {
            approved = false;
            var reply = ask(new("resume-hotseat-scripts", "Resume saved hotseat scripts",
                "Load archived script " + saved.Definition.Name + " (state version " + saved.Definition.StateVersion
                    + ") and its saved state for each player. Each script can issue commands only for its authenticated player. "
                    + "Ready scripts wait for Start; paused scripts wait for Resume.",
                [new(0, "Resume saved game and scripts")], CancelLabel: "Cancel loading"))
                .WaitAsync(cancellation).GetAwaiter().GetResult();
            if (reply.Choice < 0)
            { return false; }
            if (reply.Choice != 0)
            { throw new InvalidDataException("Unknown hotseat task resume choice"); }
            approved = true;
            return true;
        }
        public void Attach(HotseatDesktopGame owner, DesktopHotseatTaskSave save)
        {
            if (!approved)
            { throw new InvalidOperationException("Saved hotseat scripts were not approved"); }
            owner.SetContinuation(new Continuation(owner, save, saved.Definition, saved, engine.PendingPlayerCommand));
        }
    }

    private sealed class Continuation(HotseatDesktopGame owner, DesktopHotseatTaskSave save,
        PlayerStepSource definition, HotseatPlayerCheckpoint? restored = null, CommandId? pending = null) : IHotseatDesktopContinuation
    {
        private DesktopHotseatScripts? tasks;
        private bool disposed;
        public bool CanSave => !disposed && tasks?.CanCapture == true && owner.CanCaptureNativeWithPlayers(tasks.PlayerAuthorizations);
        public IHotseatDesktopAutomation Attach(HotseatGame game, SessionPanel panel)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (tasks is not null)
            { throw new InvalidOperationException("Hotseat task controls already attached"); }
            tasks = restored is null ? new(game, panel, definition.Source, definition.Name, definition.StateVersion)
                : DesktopHotseatScripts.Restore(game, panel, restored);
            if (pending is { } command)
            { panel.Follow(command); }
            return tasks;
        }
        public CoreSaveStatus Save()
        {
            if (!CanSave)
            { throw new InvalidOperationException("Wait for a settled hotseat player step before saving"); }
            var snapshot = tasks!.Capture();
            var state = owner.CaptureNative(tasks.PlayerAuthorizations);
            return save(state, HotseatPlayerCheckpointCodec.Encode(snapshot, state.Engine));
        }
        public void Dispose()
        { if (disposed) { return; } disposed = true; tasks?.Dispose(); tasks = null; }
    }
}
