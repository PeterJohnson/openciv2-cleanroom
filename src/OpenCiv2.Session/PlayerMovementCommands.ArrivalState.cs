using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

public sealed record PlayerArrivalMoveState(string Call, MovementArrivalState Movement, InteractionSpec Prompt);

public static partial class PlayerMovementCommands
{
    public static void ValidateArrivalMove(PlayerArrivalMoveState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        MovementDispatcher.ValidateArrival(saved.Movement);
        if (string.IsNullOrEmpty(saved.Call) || saved.Movement.Finish.Call != saved.Call + "/0/finish" || saved.Prompt is null)
        { throw new ArgumentException("Invalid pending arrival move"); }
    }
    public sealed partial class Operation
    {
        private PlayerArrivalMoveState? restoredArrival;
        internal bool CanCaptureArrival => !disposed && !faulted && current is null && !skip && stage == 0
            && completed is null && (restoredArrival is not null || child is MovementOperation { CanCaptureArrival: true });
        internal PlayerArrivalMoveState CaptureArrival()
        {
            if (!CanCaptureArrival)
            {
                throw new InvalidOperationException("Player move is not at a supported arrival boundary");
            }

            return restoredArrival ?? new(call, movement!.CaptureArrival(), ((MovementOperation)child!).CapturePrompt());
        }
        internal static Operation RestoreArrival(CommandRequest request, Func<Func<OperationContext>, PlayerMovementBinding> bind, PlayerArrivalMoveState saved)
        {
            ValidateArrivalMove(saved);
            return new(request, bind) { restoredArrival = saved };
        }
    }
}
