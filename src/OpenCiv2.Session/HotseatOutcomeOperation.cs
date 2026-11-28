using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

/// <summary>N04 §4 outcome transition around the actual V08 report sequence.
/// Capture the human count before reports, then remove the live local human only
/// when another human remains. Quit is a decision for the enclosing loop; this
/// operation neither restores the participant roster nor stops the runtime.</summary>
public sealed class HotseatOutcomeOperation(HallOfFame hall, GameReportServices? reports = null) : IContinuation
{
    private PendingOutcomeOperation? child;
    private OperationStep? completed;
    private int humanCount;
    private bool faulted, disposed;
    public bool Quit { get; private set; }

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        { throw new InvalidOperationException("A failed hotseat outcome cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            var world = context.World;
            if (world.Globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat))
            { throw new InvalidOperationException("Local outcome transition requires single-player or hotseat mode"); }
            if (child is null)
            {
                humanCount = world.Globals.HumanPlayers.Count;
                child = new(hall, reports);
            }
            var result = child.Resume(context, input);
            if (!result.Status.Terminal())
            { return result; }
            bool returnedQuit = child.Quit;
            child.Dispose();
            child = null;
            if (world.Globals.Multiplayer == GameMode.Hotseat)
            {
                int local = world.Multiplayer.LocalHuman;
                if (local is < 0 or >= EntityLimits.Civilizations)
                { throw new InvalidOperationException("Hotseat outcome has no local civilization"); }
                var others = world.Globals.HumanPlayers.With(local, false);
                if (others.Count != 0)
                { world.Globals.HumanPlayers = others; }
            }
            Quit = returnedQuit && (world.Globals.Multiplayer == GameMode.SinglePlayer
                || world.Globals.Multiplayer == GameMode.Hotseat && humanCount < 2);
            context.Publish();
            return completed = result with
            {
                Result = new([new("quit", new CommandValue.Boolean(Quit))])
            };
        }
        catch { faulted = true; child?.Dispose(); child = null; context.Publish(); throw; }
    }
    public void Dispose() { disposed = true; child?.Dispose(); child = null; }
}
