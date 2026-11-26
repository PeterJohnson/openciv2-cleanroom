using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Owner-side replay inputs, including controller lifetime and persistence. These
/// are not script capabilities or classic file fields.</summary>
public abstract record SinglePlayerReplayInput
{
    private protected SinglePlayerReplayInput() { }
    public sealed record Command(ControllerId? Controller, LocalReplayStep Step) : SinglePlayerReplayInput;
    public sealed record Bind(ControllerId Controller, ControllerKind Kind) : SinglePlayerReplayInput;
    public sealed record Revoke(ControllerId Controller) : SinglePlayerReplayInput;
    public sealed record Save(string Path, CoreSaveStatus Status, string? AttemptedSha256) : SinglePlayerReplayInput;
    public sealed record Stop : SinglePlayerReplayInput;
}

/// <summary>Execution audit, not a restorable world checkpoint. Initial content/setup/storage
/// must be reconstructed by the owner from the initialization manifest bound by the tape.</summary>
public sealed record SinglePlayerReplayBoundary(ulong Session, byte Observer, ulong Revision,
    ulong NextCommand, ulong NextInteraction, ulong NextController, string GameplaySha256,
    string PresentationSha256, string CommandsSha256, bool Ready, bool NeedsInput, bool Stopped, long CompletedRounds);
public sealed record SinglePlayerReplayFrame(SinglePlayerReplayInput Input, SinglePlayerReplayBoundary After);
public sealed record SinglePlayerReplayTape(string InitializationSha256, string ScriptSha256,
    SinglePlayerReplayBoundary Initial, OwnedList<SinglePlayerReplayFrame> Frames);

/// <summary>Replays an already reconstructed generated/loaded game. The caller verifies and
/// supplies the complete initialization manifest, isolated external services and storage.
/// No script executes; deadlines use recorded decisions. The caller owns the game lifetime.</summary>
public static class SinglePlayerReplay
{
    public static void Run(SinglePlayerReplayTape tape, SinglePlayerGame game, string initializationSha256,
        Func<string, IFileStorage> saveStorage)
    {
        ArgumentNullException.ThrowIfNull(tape);
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(saveStorage);
        if (tape.Frames.Count > 65536)
        {
            throw new InvalidDataException("Replay frame limit exceeded.");
        }

        if (tape.InitializationSha256 != initializationSha256)
        {
            throw new InvalidDataException("Replay initialization identity does not match.");
        }

        var observed = game.BeginReplayRecording(initializationSha256, tape.ScriptSha256,
            new ManualPlatformClock(DateTimeOffset.UnixEpoch));
        if (observed.Initial != tape.Initial)
        {
            throw new InvalidDataException("Replay initial execution boundary does not match.");
        }

        var clients = new Dictionary<ControllerId, IPlayerClient> { [game.Player.Identity.Controller] = game.Player };
        IPlayerClient Client(ControllerId? id) => id is { } controller && clients.TryGetValue(controller, out var client)
            ? client : throw new InvalidDataException("Replay controller is unavailable.");
        for (int i = 0; i < tape.Frames.Count; ++i)
        {
            var expected = tape.Frames[i];
            switch (expected.Input)
            {
                case SinglePlayerReplayInput.Bind bind:
                    var client = game.Bind(bind.Kind);
                    if (client.Identity.Controller != bind.Controller || !clients.TryAdd(bind.Controller, client))
                    {
                        throw new InvalidDataException("Replay binding diverged.");
                    }

                    break;
                case SinglePlayerReplayInput.Revoke revoke:
                    game.Revoke(Client(revoke.Controller).Identity);
                    clients.Remove(revoke.Controller);
                    break;
                case SinglePlayerReplayInput.Save save:
                    game.SaveClassic(save.Path, saveStorage(save.Path));
                    break;
                case SinglePlayerReplayInput.Stop:
                    game.RequestStop();
                    break;
                case SinglePlayerReplayInput.Command input:
                    switch (input.Step)
                    {
                        case LocalReplayStep.Submit submit:
                            Client(input.Controller).Submit(submit.Request);
                            break;
                        case LocalReplayStep.Reply reply:
                            Client(input.Controller).Reply(reply.Interaction, reply.Choice);
                            break;
                        case LocalReplayStep.TextReply reply:
                            Client(input.Controller).Reply(reply.Interaction, reply.Choice, reply.Text);
                            break;
                        case LocalReplayStep.Cancel cancel:
                            Client(input.Controller).Cancel(cancel.Command);
                            break;
                        case LocalReplayStep.Advance:
                            game.AdvanceOne();
                            break;
                        case LocalReplayStep.Timeout timeout:
                            game.ReplayTimeout(timeout.Interaction);
                            break;
                        case LocalReplayStep.Retire retire:
                            foreach (var bound in clients.Values)
                            {
                                bound.Updates();
                            }

                            game.RetireCommand(retire.Command);
                            break;
                        default:
                            throw new InvalidDataException("Unsupported full-session replay input.");
                    }
                    break;
                default:
                    throw new InvalidDataException("Unknown full-session replay input.");
            }
            if (observed.Count != i + 1 || observed.Last != expected)
            {
                throw new InvalidDataException($"Replay diverged at frame {i + 1} ({expected.Input.GetType().Name}).");
            }

            foreach (var bound in clients.Values)
            {
                bound.Updates();
            }
        }
        _ = observed.Capture(); // No pending operation, overflow or unrecorded trailing mutation.
    }
}
