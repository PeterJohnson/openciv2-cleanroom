using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

internal static class DesktopHotseatScenarioPersistence
{
    internal sealed class Restoration : IDesktopHotseatRestore
    {
        private readonly NativeHotseatOwnerState engine;
        private readonly HotseatScenarioCheckpoint saved;
        private bool approved;
        internal Restoration(byte[] bytes, NativeHotseatOwnerState engine)
        { this.engine = engine; saved = HotseatScenarioCheckpointCodec.Decode(bytes, engine); }
        public OwnedList<ClientIdentity> PlayerAuthorizations => approved ? engine.PlayerAuthorizations : throw new InvalidOperationException("Approve saved scripts first");
        public OwnedList<ScenarioAuthorization>? ScenarioAuthorizations => approved ? engine.ScenarioAuthorizations : throw new InvalidOperationException("Approve saved scripts first");
        public bool Approve(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation)
        {
            approved = false;
            string scripts = string.Join(", ", engine.ReadScenarioContent()!.Load().Scenarios.Single(s => s.Id == engine.NativeScenarioId).Scripts.Select(s => s.Id));
            var reply = ask(new("resume-hotseat-scenario-scripts", "Resume saved scenario scripts",
                "Resume declared scenario scripts: " + scripts + ". These scripts can read granted hidden state and change the game. "
                + (saved.Players is null ? "" : "Also restore archived player script " + saved.Players.Definition.Name + " for each player. ")
                + "Saved choices and effects remain accepted; paused tasks wait for Resume.",
                [new(0, "Resume saved game and scripts")], CancelLabel: "Cancel loading"))
                .WaitAsync(cancellation).GetAwaiter().GetResult();
            if (reply.Choice < 0)
            { return false; }
            if (reply.Choice != 0)
            { throw new InvalidDataException("Unknown scenario task resume choice"); }
            return approved = true;
        }
        public void Attach(HotseatDesktopGame owner, DesktopHotseatTaskSave save)
        {
            if (!approved)
            { throw new InvalidOperationException("Saved scenario tasks were not approved"); }
            owner.SetContinuation(new Continuation(owner, save, saved.Players?.Definition, restored: saved, pending: engine.PendingPlayerCommand));
        }
    }
    internal sealed class Continuation(HotseatDesktopGame owner, DesktopHotseatTaskSave save, PlayerStepSource? definition,
        string? coroutine = null, string? coroutineName = null, HotseatScenarioCheckpoint? restored = null, CommandId? pending = null) : IHotseatDesktopContinuation
    {
        private DesktopHotseatScenarioScripts? tasks;
        private bool disposed;
        public bool CanSave => !disposed && tasks?.CanCapture == true && owner.CanCaptureNativeScenarioWithPlayers(tasks.PlayerAuthorizations);
        public IHotseatDesktopAutomation Attach(HotseatGame game, SessionPanel panel)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (tasks is not null)
            { throw new InvalidOperationException("Hotseat scenario tasks already attached"); }
            tasks = new(game, panel, definition, coroutine, coroutineName, restored);
            if (pending is { } command)
            { panel.Follow(command); }
            return tasks;
        }
        public CoreSaveStatus Save()
        {
            if (!CanSave)
            { throw new InvalidOperationException("Wait for all scenario and player steps to reach a save boundary"); }
            var snapshot = tasks!.Capture();
            var state = owner.CaptureNativeScenario(tasks.PlayerAuthorizations);
            return save(state, HotseatScenarioCheckpointCodec.Encode(snapshot, state.Engine));
        }
        public void Dispose() { if (disposed) { return; } disposed = true; tasks?.Dispose(); tasks = null; }
    }
}
