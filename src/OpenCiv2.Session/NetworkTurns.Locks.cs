using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private readonly MapLocks locks = new();
    private bool acquiring, releasing, unlockPending;
    private int lockStart;
    private Func<bool>? lockTimeout;

    private bool TimedOut() => unchecked(GameTicks - lockStart) > 3599;

    bool? INetworkMovement.Lock(int civilization, MapPoint from, MapPoint to)
    {
        if (Host)
        {
            return unlockPending = locks.TryAcquire(civilization, from, to);
        }
        if (!acquiring)
        {
            locks.Begin(civilization);
            inbox.Send(0, Messages.EncodeArguments(81, [civilization, from.X, from.Y, to.X, to.Y, 0], [], 0));
            acquiring = true;
            inbox.FlushThen(milliseconds, 60000, () => lockStart = GameTicks);
        }
        if (inbox.WaitingForFlush)
        { return null; }
        int result = locks[civilization].Replies;
        if (result == 0 || lockTimeout != null)
        {
            if (lockTimeout == null && !TimedOut())
            { return null; }
            lockTimeout ??= BeginServerTimeout();
            if (!lockTimeout())
            { return null; }
            lockTimeout = null;
            result = 0;
        }
        acquiring = false;
        return unlockPending = result == 1;
    }

    private void Release(int civilization, Action? resume = null)
    {
        locks.Release(civilization);
        inbox.Send(255, Messages.EncodeArguments(85, [civilization, 0, 0, 0, 0, 0], [], 0));
        inbox.FlushThen(milliseconds, 60000, resume);
    }

    private void ReceiveLock(ushort sender, ArgumentMessage message)
    {
        var a = message.Arguments;
        int civilization = a[0];
        if (civilization is < 1 or > 7 || (Host ? !Owns(sender, civilization) : sender != 0))
        {
            return;
        }
        switch (message.Header.Kind)
        {
            case 81 when Host:
                bool granted = locks.TryAcquire(civilization, new(a[1], a[2]), new(a[3], a[4]));
                inbox.Send(sender, Messages.EncodeArguments(83, [civilization, granted ? 1 : -1, 0, 0, 0, 0], [], 0));
                inbox.FlushThen(milliseconds, 60000);
                break;
            case 82 when Host:
                Release(civilization, () => inbox.Send(sender, Messages.EncodeArguments(84, [civilization, 0, 0, 0, 0, 0], [], 0)));
                break;
            case 83 when !Host:
                locks.Reply(civilization, a[1]);
                break;
            case 84 when !Host:
                locks.Released(civilization);
                break;
            case 85 when !Host:
                locks.Synchronize(civilization, new(a[1], a[2]), new(a[3], a[4]));
                break;
        }
    }

    private bool redrawing;

    bool INetworkMovement.Cleanup(int civilization, MapPoint origin)
    {
        if (inbox.WaitingForFlush)
        { return false; }
        if (unlockPending)
        {
            unlockPending = false;
            if (Host)
            {
                Release(civilization);
                if (inbox.WaitingForFlush)
                { return false; }
            }
            else
            {
                locks.BeginRelease(civilization);
                inbox.Send(0, Messages.EncodeArguments(82, [civilization, 0, 0, 0, 0, 0], [], 0));
                releasing = true;
                lockStart = GameTicks;
            }
        }
        if (releasing && (locks[civilization].State == 0 || lockTimeout != null))
        {
            if (lockTimeout == null && !TimedOut())
            { return false; }
            lockTimeout ??= BeginServerTimeout();
            if (!lockTimeout())
            { return false; }
            lockTimeout = null;
        }
        releasing = false;
        if (!redrawing)
        {
            Synchronize();
            inbox.Send(255, Messages.EncodeArguments(117, [origin.X, origin.Y, 0, 0, 0, 0], [], 0));
            redrawing = true;
            inbox.FlushThen(milliseconds, 5000);
            if (inbox.WaitingForFlush)
            { return false; }
        }
        redrawing = false;
        return true;
    }
}
