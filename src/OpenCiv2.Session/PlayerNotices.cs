using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

/// <summary>Presentation-only links for issued notices. Never resolve a city from
/// authored prose or assume a restored history entry still identifies a live city.</summary>
public sealed record CityNoticeLink(CityTarget Target)
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PlayerNotice, CityNoticeLink> links = new();
    internal static void Attach(PlayerNotice notice, CityTarget target) => links.Add(notice, new(target));
    public static CityTarget? Read(PlayerNotice notice) => links.TryGetValue(notice, out var link) ? link.Target : null;
}

/// <summary>Shared by copies of an operation context for one Resume call. Keep
/// the existing notification callback (including host wrappers) authoritative.</summary>
internal sealed class CityNoticeScope
{
    internal AdvanceDisplay? Advance { get; private set; }
    internal void PublishAdvance(Action<CivilizationSlot, string> notify, CivilizationSlot recipient, string message, AdvanceDisplay advance)
    {
        var previous = Advance;
        Advance = advance;
        try
        { notify(recipient, message); }
        finally { Advance = previous; }
    }
    internal CityTarget? Target { get; private set; }
    internal void Publish(Action<CivilizationSlot, string> notify, CivilizationSlot recipient, string message, CityTarget city)
    {
        var previous = Target;
        Target = city;
        try
        { notify(recipient, message); }
        finally { Target = previous; }
    }
}

internal sealed record PlayerNoticeState(ulong Next, ulong Omitted, OwnedList<PlayerNotice> Items);

/// <summary>Session presentation history, not saved gameplay. A bounded private snapshot survives
/// controller rebinding but is cleared when its client session ends.</summary>
internal sealed class PlayerNoticeHistory
{
    internal const int Capacity = 64;
    private readonly Queue<PlayerNotice> items = new();
    private ulong next = 1, omitted;
    internal void Add(int turn, string text, CityTarget? target = null, AdvanceDisplay? advance = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var notice = new PlayerNotice(next, turn, text);
        advance?.Attach(notice);
        if (target is { } city)
        {
            CityNoticeLink.Attach(notice, city);
        }

        next = checked(next + 1);
        if (items.Count == Capacity)
        { items.Dequeue(); ++omitted; }
        items.Enqueue(notice);
    }
    internal PlayerNotices Observe(LiveObservation observation) => new(observation, new(items), omitted);
    internal PlayerNoticeState Capture() => new(next, omitted, new(items));
    internal static PlayerNoticeHistory Restore(PlayerNoticeState saved)
    {
        ulong previous = 0;
        if (saved.Next == 0 || saved.Items.Count > Capacity)
        { throw new ArgumentException("Invalid notice history"); }
        foreach (var item in saved.Items)
        {
            if (item.Sequence <= previous || item.Sequence >= saved.Next || string.IsNullOrWhiteSpace(item.Text))
            { throw new ArgumentException("Invalid notice sequence"); }
            previous = item.Sequence;
        }
        var result = new PlayerNoticeHistory { next = saved.Next, omitted = saved.Omitted };
        foreach (var item in saved.Items)
        { result.items.Enqueue(item); }
        return result;
    }
}

public sealed partial class SessionRuntime
{
    private sealed partial class PlayerClient
    {
        public PlayerNotices ObserveNotices()
        {
            var (current, grant) = Checked();
            var observation = new LiveObservation(current.Identity, current.Session, current.Revision, grant.Identity.Observer);
            return current.Notices.TryGetValue(grant.Identity.Observer, out var history)
                ? history.Observe(observation) : new(observation, OwnedList<PlayerNotice>.Empty, 0);
        }
    }
}
