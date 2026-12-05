using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

public sealed record PlayerHutMoveState(string Call, MovementHutGrantState Movement, InteractionSpec Prompt);

public static partial class PlayerMovementCommands
{
    public static void ValidateHutMove(PlayerHutMoveState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        MovementDispatcher.ValidateHutGrant(saved.Movement);
        if (string.IsNullOrEmpty(saved.Call) || saved.Movement.Finish.Call != saved.Call + "/0/finish" || saved.Prompt is null)
        { throw new ArgumentException("Invalid pending hut move"); }
    }
    public sealed partial class Operation
    {
        private PlayerHutMoveState? restoredHut;
        internal bool CanCaptureHut => !disposed && !faulted && current is null && !skip && stage == 0
            && completed is null && (restoredHut is not null || child is MovementOperation { CanCaptureHutGrant: true });
        internal PlayerHutMoveState CaptureHut()
        {
            if (!CanCaptureHut)
            {
                throw new InvalidOperationException("Player move is not at a supported hut grant boundary");
            }

            return restoredHut ?? new(call, movement!.CaptureHutGrant(), ((MovementOperation)child!).CapturePrompt());
        }
        internal static Operation RestoreHut(CommandRequest request, Func<Func<OperationContext>, PlayerMovementBinding> bind, PlayerHutMoveState saved)
        {
            ValidateHutMove(saved);
            return new(request, bind) { restoredHut = saved };
        }
    }
}
