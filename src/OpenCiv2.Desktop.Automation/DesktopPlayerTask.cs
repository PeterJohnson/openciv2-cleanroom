using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

internal sealed class DesktopPlayerTask : IDisposable
{
    private readonly ScriptTask? coroutine;
    private readonly PlayerStepTask? step;
    private DesktopPlayerTask(PlayerStepTask restored) { step = restored; }
    public static DesktopPlayerTask Restore(HotseatGame game, PlayerStepSource source, PlayerStepCheckpoint saved, bool suspended)
        => new(suspended ? PlayerStepTask.RestoreSuspended(source.Source, source.StateVersion, saved, Machine)
            : PlayerStepTask.Restore(game.RestorePlayerBinding(saved.Identity), source.Source, source.StateVersion, saved, Machine));
    private static IScriptMachine Machine(string text, ScriptLimits limits) => new IsolatedLuaMachine(text, limits, ScriptProfile.PlayerSteps);
    public bool AtCheckpoint => step?.AtCheckpoint == true;
    public PlayerStepCheckpoint Capture() => step is null ? throw new InvalidOperationException("Coroutine tasks cannot be saved")
        : step.SuspendedForHandoff ? step.CaptureSuspended() : step.Capture();
    public DesktopPlayerTask(IPlayerClient client, string source, uint? version)
    {
        if (version is { } schema)
        { step = new(client, source, schema, new(Ticks: 10000), (text, limits) => new IsolatedLuaMachine(text, limits, ScriptProfile.PlayerSteps)); }
        else
        { coroutine = new(client, source, new(Ticks: 10000), (text, limits) => new IsolatedLuaMachine(text, limits)); }
    }
    public ScriptStatus Status => coroutine?.Status ?? step!.Status;
    public string Error => coroutine?.Error ?? step!.Error;
    public string Output => coroutine?.Output ?? "";
    public bool SuspendedForHandoff => coroutine?.SuspendedForHandoff ?? step!.SuspendedForHandoff;
    public OwnedList<CommandId> SubmittedCommands => coroutine?.SubmittedCommands ?? step!.SubmittedCommands;
    public void Tick() { if (step is not null) { step.Tick(); } else { coroutine!.Tick(); } }
    public void Pause() { if (step is not null) { step.Pause(); } else { coroutine!.Pause(); } }
    public void Resume() { if (step is not null) { step.Resume(); } else { coroutine!.Resume(); } }
    public void Cancel() { if (step is not null) { step.Cancel(); } else { coroutine!.Cancel(); } }
    public void SuspendForHandoff() { if (step is not null) { step.SuspendForHandoff(); } else { coroutine!.SuspendForHandoff(); } }
    public void RebindAfterHandoff(IPlayerClient client) { if (step is not null) { step.RebindAfterHandoff(client); } else { coroutine!.RebindAfterHandoff(client); } }
    public void Dispose() { step?.Dispose(); coroutine?.Dispose(); }
}
