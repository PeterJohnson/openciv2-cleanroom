using System.ComponentModel;
using OpenCiv2.App;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

/// <summary>Private per-seat script lifetime on the desktop owner lane. Only the
/// authenticated frontend can expose or operate its task; no incoming seat inherits
/// a VM, command subscription or output from the outgoing player.</summary>
internal sealed class DesktopHotseatScripts(HotseatGame game, SessionPanel panel, string source, string name, uint? stateVersion = null)
    : IHotseatDesktopAutomation
{
    private sealed class Seat
    {
        public SeatTask? Task;
        public ClientIdentity? Binding;
        public CommandId? Followed;
        public string Status = "Ready";
        public string? Detail;
    }
    private sealed class SeatTask : IDisposable
    {
        private readonly ScriptTask? coroutine;
        private readonly PlayerStepTask? step;
        private SeatTask(PlayerStepTask restored) { step = restored; }
        public static SeatTask Restore(HotseatGame game, PlayerStepSource source, PlayerStepCheckpoint saved, bool suspended)
            => new(suspended ? PlayerStepTask.RestoreSuspended(source.Source, source.StateVersion, saved, Machine)
                : PlayerStepTask.Restore(game.RestorePlayerBinding(saved.Identity), source.Source, source.StateVersion, saved, Machine));
        private static IScriptMachine Machine(string text, ScriptLimits limits) => new IsolatedLuaMachine(text, limits, ScriptProfile.PlayerSteps);
        public bool AtCheckpoint => step?.AtCheckpoint == true;
        public PlayerStepCheckpoint Capture() => step is null ? throw new InvalidOperationException("Coroutine tasks cannot be saved")
            : step.SuspendedForHandoff ? step.CaptureSuspended() : step.Capture();
        public SeatTask(IPlayerClient client, string source, uint? version)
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
    private readonly Dictionary<ParticipantId, Seat> seats = [];
    private readonly HashSet<CommandId> retiring = [];
    private Seat? current;
    private ClientIdentity? frontend;
    private bool disposed;
    private Seat? Active => !disposed && frontend is not null && game.Player?.Identity == frontend ? current : null;
    private static bool Live(Seat seat) => seat.Task?.Status is ScriptStatus.Running or ScriptStatus.Paused;
    public bool HasLiveTasks => !disposed && seats.Values.Any(Live);
    internal bool CanCapture => Active is not null && stateVersion is not null && retiring.Count == 0
        && seats.Values.All(s => s.Task is null || s.Task.AtCheckpoint);
    internal bool EvaluatingStep => current?.Task is { SuspendedForHandoff: false, AtCheckpoint: false } && stateVersion is not null;
    internal OwnedList<ClientIdentity> PlayerAuthorizations => new(seats.Values
        .Where(s => s.Task is { SuspendedForHandoff: false }).Select(s => s.Binding!)
        .OrderBy(identity => identity.Controller.Value));
    internal HotseatPlayerCheckpoint Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Wait for all player steps to reach a save boundary"); }
        return new(new(name, source, stateVersion!.Value), new(seats.OrderBy(s => s.Key.Value)
            .Select(s => new HotseatPlayerSeat(s.Key, s.Value.Status, s.Value.Detail,
                s.Value.Task?.Capture(), s.Value.Task?.SuspendedForHandoff == true))));
    }
    internal static DesktopHotseatScripts Restore(HotseatGame game, SessionPanel panel, HotseatPlayerCheckpoint saved)
    {
        var host = new DesktopHotseatScripts(game, panel, saved.Definition.Source, saved.Definition.Name, saved.Definition.StateVersion);
        try
        {
            foreach (var row in saved.Seats)
            {
                var seat = new Seat { Status = row.Status, Detail = row.Detail };
                host.seats.Add(row.Participant, seat);
                if (row.Task is { } task)
                {
                    // Keep the claimed identity available for cleanup if reconciliation fails.
                    seat.Binding = row.Suspended ? null : task.Identity;
                    seat.Task = SeatTask.Restore(game, saved.Definition, task, row.Suspended);
                }
            }
            return host;
        }
        catch { host.Dispose(); throw; }
    }
    public DesktopAutomationState State
    {
        get
        {
            if (Active is not { } seat)
            { return new("Concealed", ""); }
            bool suspended = seat.Task?.SuspendedForHandoff == true;
            bool paused = seat.Task?.Status == ScriptStatus.Paused;
            return new(suspended ? "Waiting for your input phase" : seat.Status, seat.Detail ?? name,
                seat.Task is null && game.CanSave, Live(seat) && !suspended, Live(seat), paused);
        }
    }

    public void BindPlayer()
    {
        if (disposed)
        {
            return;
        }

        if (current is not null || frontend is not null)
        { throw new InvalidOperationException("Conceal the previous script seat before rebinding"); }
        if (game.Player is not { } player)
        {
            return;
        }

        frontend = player.Identity;
        if (!seats.TryGetValue(frontend.Participant, out current))
        { seats.Add(frontend.Participant, current = new()); }
    }

    public void Conceal()
    {
        if (disposed)
        {
            return;
        }

        if (current is { } seat && Live(seat) && !seat.Task!.SuspendedForHandoff)
        { seat.Task.SuspendForHandoff(); }
        StopDeparted();
        foreach (var finished in seats.Values.Where(value => value.Task is not null && !Live(value)))
        { Release(finished, revoked: true); }
        current = null;
        frontend = null;
    }

    public void Start()
    {
        if (Active is not { Task: null } seat || !game.CanSave)
        {
            return;
        }

        var client = game.Bind(ControllerKind.Automation);
        seat.Binding = client.Identity;
        try
        {
            seat.Task = new(client, source, stateVersion);
            seat.Status = "Running";
            seat.Detail = name;
        }
        catch (Exception error) when (error is ArgumentException or IOException or InvalidOperationException or Win32Exception)
        {
            Release(seat);
            seat.Status = "Failed";
            seat.Detail = error.Message;
        }
    }

    public void TogglePause()
    {
        if (Active is not { Task: { SuspendedForHandoff: false } task } seat)
        {
            return;
        }

        if (task.Status == ScriptStatus.Paused)
        {
            task.Resume();
        }
        else
        {
            task.Pause();
        }

        Update(seat);
    }

    public void Cancel()
    {
        if (Active is not { } seat)
        {
            return;
        }

        seat.Task?.Cancel();
        Update(seat);
    }

    public void Tick()
    {
        if (Active is not { } seat)
        {
            return;
        }

        StopDeparted();
        if (!game.Busy)
        {
            foreach (var finished in seats.Values.Where(value => value.Task is not null && !Live(value)))
            { Release(finished); }
            retiring.RemoveWhere(game.RetireCommand);
        }
        if (seat.Task is not { } task)
        {
            return;
        }

        if (task.SuspendedForHandoff)
        {
            // Temporary private-decision access cannot acquire gameplay automation.
            // The frontend resolves its prompt; the task resumes at its own input phase.
            if (!game.CanSave)
            {
                return;
            }

            var client = game.Bind(ControllerKind.Automation);
            try
            { task.RebindAfterHandoff(client); }
            catch { game.Revoke(client.Identity); throw; }
            seat.Binding = client.Identity;
            seat.Followed = null;
        }
        task.Tick();
        if (task.SubmittedCommands is { Count: > 0 } commands && seat.Followed != commands[^1])
        {
            seat.Followed = commands[^1];
            panel.Follow(commands[^1]);
        }
        Update(seat);
        if (!Live(seat) && !game.Busy)
        {
            Release(seat);
        }
    }

    public bool Retains(CommandId command) => !disposed && (retiring.Contains(command)
        || seats.Values.Any(seat => seat.Task?.SubmittedCommands.Contains(command) == true));

    private void StopDeparted()
    {
        foreach (var (participant, seat) in seats)
        {
            if (!Live(seat) || game.HasHumanParticipant(participant))
            {
                continue;
            }

            seat.Task!.Cancel();
            seat.Status = "Stopped";
            seat.Detail = "This player left the game.";
        }
    }

    private static void Update(Seat seat)
    {
        if (seat.Task is not { } task)
        {
            return;
        }

        seat.Status = task.Status.ToString();
        seat.Detail = task.Error.Length > 0 ? task.Error : task.Output.Length > 0 ? task.Output.TrimEnd() : null;
    }

    private void Release(Seat seat, bool revoked = false)
    {
        seat.Task?.Dispose();
        foreach (var command in seat.Task?.SubmittedCommands ?? OwnedList<CommandId>.Empty)
        { retiring.Add(command); }
        if (!revoked && !game.Stopped && seat.Binding is { } binding)
        {
            game.Revoke(binding);
        }

        seat.Task = null;
        seat.Binding = null;
        seat.Followed = null;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        try
        {
            foreach (var seat in seats.Values)
            {
                Release(seat);
            }
        }
        finally
        {
            seats.Clear();
            retiring.Clear();
            current = null;
            frontend = null;
        }
    }
}
