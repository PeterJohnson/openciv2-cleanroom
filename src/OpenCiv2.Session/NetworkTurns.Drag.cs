using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    public DragWatchdog Drag { get; }

    /// <summary>N03 §9. The desktop update lane owns the timer and the capture callbacks.</summary>
    public sealed class DragWatchdog
    {
        private readonly NetworkTurns session;
        private PeerTransport.Flush? flush;
        private Action<Action>? post;
        private Action? release;
        private uint registered;
        private int start;
        private bool observing, releasing, held, disposed;
        public bool Active { get; private set; }

        internal DragWatchdog(NetworkTurns session)
        {
            this.session = session;
            session.inbox.ReleaseDrag += Release;
        }

        public void Begin(Action<Action> enqueue, Action releaseCapture)
        {
            if (disposed || post != null || session.Stopped || session.Joining || session.Transferring)
            { return; }
            Active = true;
            start = session.GameTicks;
            post = enqueue;
            release = releaseCapture;
            held = session.Host;
            if (held)
            { Broadcast(93); }
            registered = session.milliseconds();
            Poll();
        }

        private void Broadcast(uint kind)
        {
            flush?.Dispose();
            session.inbox.Header(255, kind);
            flush = session.inbox.BeginFlush(session.milliseconds(), 5000);
        }

        public void End()
        {
            if (releasing || !Active)
            { return; }
            Complete();
        }

        private void Complete()
        {
            if (post == null)
            { return; }
            Active = observing = false;
            start = 0;
            post = null;
            release = null;
            if (held)
            { Broadcast(94); held = false; }
        }

        internal void Poll()
        {
            uint now = session.milliseconds();
            if (flush != null && flush.Poll(now) != null)
            { flush = null; }
            observing = Active && flush == null;
            if (Active && unchecked(now - registered) >= 500)
            { Tick(); }
        }

        public void Input()
        {
            if (observing && Active)
            { Tick(); }
        }

        private void Tick()
        {
            if (session.World.Multiplayer.PlayerCount != 1 && Active &&
                unchecked(start + 620) < session.GameTicks && !session.Stopped)
            { Release(); }
            registered = session.milliseconds();
        }

        private void Release()
        {
            if (!Active || releasing)
            { return; }
            releasing = true;
            try
            {
                post!(Complete);
                release!();
            }
            finally { Active = releasing = false; }
        }

        internal void Stop()
        {
            session.inbox.ReleaseDrag -= Release;
            disposed = true;
            Active = observing = held = false;
            post = null;
            release = null;
            flush?.Dispose();
            flush = null;
        }
    }
}
