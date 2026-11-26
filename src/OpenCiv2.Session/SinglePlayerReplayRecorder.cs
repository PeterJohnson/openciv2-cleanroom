using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

/// <summary>Bounded, owner-only input journal for one generated/loaded game. Exhaustion
/// invalidates export while ordinary play continues. Capture requires a settled live owner.</summary>
public sealed class SinglePlayerReplayRecorder
{
    private readonly RuntimeState state;
    private readonly SinglePlayerGame game;
    private readonly string initialization, script;
    private readonly int maximumFrames;
    private long remaining;
    private readonly List<SinglePlayerReplayFrame> frames = [];
    private bool invalid;
    private readonly Func<SinglePlayerReplayView>? captureView;
    public SinglePlayerReplayBoundary Initial { get; }
    internal int Count => frames.Count;
    internal SinglePlayerReplayFrame Last => frames[^1];

    internal SinglePlayerReplayRecorder(RuntimeState state, SinglePlayerGame game, string initialization, string script,
        int maximumFrames, int maximumBytes, Func<SinglePlayerReplayView>? captureView)
    {
        static bool Hash(string value) => value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
        if (!Hash(initialization) || !Hash(script) || maximumFrames is < 1 or > 65536 || maximumBytes is < 1024 or > 67108864)
        {
            throw new ArgumentException("Invalid full-session replay identity or bounds.");
        }

        this.captureView = captureView;
        this.state = state;
        this.game = game;
        this.initialization = initialization;
        this.script = script;
        this.maximumFrames = maximumFrames;
        remaining = maximumBytes;
        Initial = Boundary();
    }

    public SinglePlayerReplayTape Capture()
    {
        if (invalid)
        {
            throw new InvalidOperationException("Full-session replay recording is invalid or exceeded its limits.");
        }

        if (game.Busy || Boundary() != (frames.Count == 0 ? Initial : Last.After))
        {
            throw new InvalidOperationException("Replay capture requires a settled, unchanged execution boundary.");
        }

        return new(initialization, script, Initial, new(frames));
    }

    internal void Invalidate() => invalid = true;
    // Capture before dispatch: a presentation callback can change the view during execution.
    // A broken observer invalidates export, without changing ordinary play or its failure prefix.
    internal SinglePlayerReplayView? CaptureView()
    {
        if (invalid || captureView is null)
        {
            return null;
        }

        try
        { return captureView() ?? throw new InvalidOperationException("Replay view is unavailable."); }
        catch (Exception error) when (error is not OutOfMemoryException) { invalid = true; return null; }
    }
    internal void Record(SinglePlayerReplayInput input, SinglePlayerReplayView? view = null)
    {
        if (invalid)
        {
            return;
        }

        if ((captureView is null) != (view is null))
        {
            invalid = true;
            return;
        }

        try
        {
            long bytes = 1024;
            void Text(string value)
            {
                if (value is null || value.Length > 65536)
                {
                    throw new ArgumentException("Replay text budget");
                }

                bytes += 32L + Encoding.UTF8.GetByteCount(value) * 2L;
            }
            void Values(OwnedList<NamedValue> values)
            {
                if (values.Count > 256)
                {
                    throw new ArgumentException("Replay argument budget");
                }

                foreach (var value in values)
                {
                    Text(value.Name);
                    bytes += 128;
                    if (value.Value is CommandValue.Text text)
                    {
                        Text(text.Value);
                    }
                }
            }
            switch (input)
            {
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Submit submit }:
                    Text(submit.Request.Name);
                    Text(submit.Code);
                    Values(submit.Request.Arguments);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.TextReply reply }:
                    Text(reply.Text);
                    Text(reply.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Reply reply }:
                    Text(reply.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Cancel cancel }:
                    Text(cancel.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Advance advance }:
                    Text(advance.Code);
                    break;
                case SinglePlayerReplayInput.Save save:
                    Text(save.Path);
                    break;
            }
            if (frames.Count == maximumFrames || bytes > remaining)
            { invalid = true; return; }
            frames.Add(new(input, Boundary()) { View = view });
            remaining -= bytes;
        }
        catch (Exception error) when (error is not OutOfMemoryException) { invalid = true; }
    }

    private SinglePlayerReplayBoundary Boundary() => new(state.Session.Value, game.Player.Identity.Observer.Value,
        state.Revision, state.NextCommand, state.NextInteraction, state.NextController,
        ReplayAudit.Random(state.Gameplay!), ReplayAudit.Random(state.Presentation!), ReplayAudit.Commands(state),
        game.Ready, game.NeedsInput, game.Stopped, game.CompletedRounds);
}
