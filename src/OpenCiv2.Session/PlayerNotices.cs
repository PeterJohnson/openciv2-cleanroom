using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

/// <summary>Event-time facts for this recipient, independent of permission to
/// zoom. Old save histories retain their original text without guessed details.</summary>
public sealed record CityTurnDisplay(int? Item, string Caption, bool ReviewProduction)
{
    public bool ExplainDisorder { get; init; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PlayerNotice, CityTurnDisplay> entries = new();
    internal void Attach(PlayerNotice notice) => entries.Add(notice, this);
    public static CityTurnDisplay? Read(PlayerNotice notice) => entries.TryGetValue(notice, out var value) ? value : null;
}

/// <summary>Presentation-only links for issued notices. Never resolve a city from
/// authored prose or assume a restored history entry still identifies a live city.</summary>
public sealed record CityNoticeLink(CityTarget Target)
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PlayerNotice, CityNoticeLink> links = new();
    internal static void Attach(PlayerNotice notice, CityTarget target) => links.Add(notice, new(target));
    public static CityTarget? Read(PlayerNotice notice) => links.TryGetValue(notice, out var link) ? link.Target : null;
}

/// <summary>Only the recipient of the original notification receives a link.
/// Never derive positions from localized or scenario-authored text.</summary>
public sealed record SiteNoticeLink(MapPoint Point)
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PlayerNotice, SiteNoticeLink> links = new();
    internal static void Attach(PlayerNotice notice, MapPoint point) => links.Add(notice, new(point));
    public static MapPoint? Read(PlayerNotice notice) => links.TryGetValue(notice, out var link) ? link.Point : null;

    internal static void Publish(OperationContext context, int recipient, MapPoint point, string message)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recipient);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(recipient, EntityLimits.Civilizations);
        var notify = context.Notify ?? throw new InvalidOperationException("Site notice requires a scoped publisher");
        CivilizationSlot viewer = new((byte)recipient);
        if (context.NoticeSource is { } source)
        { source.PublishSite(notify, viewer, message, point); }
        else
        { notify(viewer, message); }
    }
}

/// <summary>Shared by copies of an operation context for one Resume call. Keep
/// the existing notification callback (including host wrappers) authoritative.</summary>
internal sealed class CityNoticeScope
{
    internal TutorialGuide? Guide { get; private set; }
    internal void PublishGuide(Action<CivilizationSlot, string> notify, CivilizationSlot recipient, string message, TutorialGuide guide)
    {
        var previous = Guide;
        Guide = guide;
        try
        { notify(recipient, message); }
        finally { Guide = previous; }
    }

    internal MapPoint? Site { get; private set; }
    internal void PublishSite(Action<CivilizationSlot, string> notify, CivilizationSlot recipient, string message, MapPoint point)
    {
        var previous = Site;
        Site = point;
        try
        { notify(recipient, message); }
        finally { Site = previous; }
    }

    internal AdvanceDisplay? Advance { get; private set; }
    internal void PublishAdvance(Action<CivilizationSlot, string> notify, CivilizationSlot recipient, string message, AdvanceDisplay advance)
    {
        var previous = Advance;
        Advance = advance;
        try
        { notify(recipient, message); }
        finally { Advance = previous; }
    }
    internal CityTurnDisplay? Details { get; private set; }
    internal CityTarget? Target { get; private set; }
    internal void Publish(Action<CivilizationSlot, string> notify, CivilizationSlot recipient, string message, CityTarget? city, CityTurnDisplay? details, MapPoint? site = null)
    {
        var previous = Target;
        var previousDetails = Details;
        Details = details;
        Target = city;
        try
        {
            if (site is { } point)
            { PublishSite(notify, recipient, message, point); }
            else
            { notify(recipient, message); }
        }
        finally { Target = previous; Details = previousDetails; }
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
    internal void Add(int turn, string text, CityTarget? target = null, AdvanceDisplay? advance = null, MapPoint? site = null, CityTurnDisplay? details = null, TutorialGuide? guide = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var notice = new PlayerNotice(next, turn, text);
        guide?.Attach(notice);
        advance?.Attach(notice);
        details?.Attach(notice);
        if (site is { } point)
        { SiteNoticeLink.Attach(notice, point); }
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
