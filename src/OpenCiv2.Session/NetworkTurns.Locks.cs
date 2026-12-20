using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private readonly MapLocks locks = new();
    private bool acquiring, releasing, unlockPending;
    private int lockStart;

    private bool TimedOut() => unchecked(Environment.TickCount - lockStart) > 3599;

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
            lockStart = Environment.TickCount;
        }
        int result = locks[civilization].Replies;
        if (result == 0 && !TimedOut())
        {
            return null;
        }
        acquiring = false;
        if (result == 0)
        {
            RequestStop();
        }
        return unlockPending = result == 1;
    }

    private void Release(int civilization)
    {
        locks.Release(civilization);
        inbox.Send(255, Messages.EncodeArguments(85, [civilization, 0, 0, 0, 0, 0], [], 0));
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
                break;
            case 82 when Host:
                Release(civilization);
                inbox.Send(sender, Messages.EncodeArguments(84, [civilization, 0, 0, 0, 0, 0], [], 0));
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

    void INetworkMovement.Cleanup(int civilization, MapPoint origin)
    {
        if (unlockPending)
        {
            unlockPending = false;
            if (Host)
            {
                Release(civilization);
            }
            else
            {
                locks.BeginRelease(civilization);
                inbox.Send(0, Messages.EncodeArguments(82, [civilization, 0, 0, 0, 0, 0], [], 0));
                releasing = true;
                lockStart = Environment.TickCount;
            }
        }
        Synchronize();
        inbox.Send(255, Messages.EncodeArguments(117, [origin.X, origin.Y, 0, 0, 0, 0], [], 0));
    }

    bool INetworkMovement.WaitingForUnlock
    {
        get
        {
            if (releasing && locks[Local].State == 0)
            {
                if (!TimedOut())
                {
                    return true;
                }
                RequestStop();
            }
            releasing = false;
            return false;
        }
    }
}
