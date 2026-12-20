using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>F04/W05/W06/A08 turn information. Core owns admission and disclosure;
/// explicit recipients are independent of the viewer and initiating participant.
/// View, timer, history and storage ports do not supply gameplay decisions.</summary>
public sealed class SinglePlayerTurnPresentation(Func<OperationContext> current, Func<int> viewer) :
    IRelationReviewEffects, IBarbarianSpawningEffects
{
    private OperationContext Current => current();
    private void Tell(int recipient, string text, TurnNoticeTextKind kind, TurnNoticeTextValues? values = null, MapPoint? site = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recipient);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(recipient, EntityLimits.Civilizations);
        string message = Current.TurnNoticeText is { } authored ? authored(kind, values ?? new()) : text;
        PublishText(recipient, message, site);
    }

    private void PublishText(int recipient, string message, MapPoint? site = null)
    {
        if (site is { } point)
        {
            SiteNoticeLink.Publish(Current, recipient, point, message);
            return;
        }
        (Current.Notify ?? throw new InvalidOperationException("Turn presentation requires a scoped notice publisher"))(
            new((byte)recipient), message);
    }

    public SinglePlayerCivilizationTurnEffects Civilization(
        Func<int, OwnedList<short>, ISpaceshipWindowOperation?> shipWindow,
        Action<OperationContext, int>? autosave = null) =>
        new(this, WarEnded, Publish, Redraw, shipWindow, autosave);

    public SinglePlayerRoundEffects Rounds(Action enter, Action<HumanTurnView> prepareHumanView,
        Action<int> civilizationIndicator, Action refreshResumedViews,
        Action<LocalCasualtyNotice> history, Action stopTimer) =>
        new(enter, prepareHumanView, civilizationIndicator, refreshResumedViews,
            notice => { Casualties(notice); history(notice); }, CenterNotice, stopTimer);

    public void Publish() => Current.Publish();
    public void Redraw(MapPoint point) => Publish();
    public void RedrawTile(MapPoint point) => Publish();
    public void RedrawMaps(int observer) => Publish();
    public void CenterNotice(MapPoint point) => new SinglePlayerEmissaryPresentation(current).EnsureVisible(point, viewer());

    public void WarEnded(int first, int second) => Tell(viewer(),
        $"The war between the {OutcomeText.Plural(Current, first)} and the {OutcomeText.Plural(Current, second)} has ended.",
        TurnNoticeTextKind.WarEnded, new(First: OutcomeText.Plural(Current, first), Second: OutcomeText.Plural(Current, second)));

    public void Notice(WarmingNotice notice) => PublishText(viewer(), WarmingText(Current, notice));

    internal static string WarmingText(OperationContext context, WarmingNotice notice) =>
        context.TurnNoticeText?.Invoke(notice == WarmingNotice.FearWarming
            ? TurnNoticeTextKind.FearWarming : TurnNoticeTextKind.GlobalWarming, new()) ?? notice switch
            {
                WarmingNotice.FearWarming => "Scientists warn that pollution may cause global warming.",
                WarmingNotice.GlobalWarming => "Global warming is changing the world's terrain.",
                _ => throw new ArgumentOutOfRangeException(nameof(notice))
            };

    internal static string UprisingDescription(BarbarianUprisingKind kind) => kind switch
    {
        BarbarianUprisingKind.Uprising => "A barbarian uprising",
        BarbarianUprisingKind.LargeUprising => "A large barbarian uprising",
        BarbarianUprisingKind.Gunpowder => "A barbarian uprising with gunpowder weapons",
        BarbarianUprisingKind.Industrial => "An industrial-era barbarian uprising",
        BarbarianUprisingKind.Modern => "A modern barbarian uprising",
        BarbarianUprisingKind.Fanatic => "A fanatic uprising",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public void Notice(BarbarianUprisingNotice notice)
    {
        string kind = UprisingDescription(notice.Kind);
        Tell(notice.Owner, $"{kind} has occurred near {notice.CityName} at ({notice.Position.X}, {notice.Position.Y}).", notice.Kind switch
        {
            BarbarianUprisingKind.Uprising => TurnNoticeTextKind.Uprising,
            BarbarianUprisingKind.LargeUprising => TurnNoticeTextKind.LargeUprising,
            BarbarianUprisingKind.Gunpowder => TurnNoticeTextKind.Gunpowder,
            BarbarianUprisingKind.Industrial => TurnNoticeTextKind.Industrial,
            BarbarianUprisingKind.Modern => TurnNoticeTextKind.Modern,
            BarbarianUprisingKind.Fanatic => TurnNoticeTextKind.Fanatic,
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        }, new(City: notice.CityName, X: notice.Position.X.ToString(CultureInfo.InvariantCulture), Y: notice.Position.Y.ToString(CultureInfo.InvariantCulture)), notice.Position);
    }

    public void Notice(BorderNotice notice) => Tell(notice.Recipient, notice.Kind switch
    {
        BorderNoticeKind.Terms => $"The {notice.Owner.Plural} remind you to respect the peace terms near {notice.City}.",
        BorderNoticeKind.NearCity => $"The {notice.Owner.Plural} object to your units near {notice.City}.",
        BorderNoticeKind.AdmireCity => $"The {notice.Owner.Plural} ask whether your units are admiring {notice.City}.",
        BorderNoticeKind.Withdrawn => notice.Units == 1
            ? $"Your unit has withdrawn from {notice.Owner.Adjective} territory."
            : $"Your {notice.Units} units have withdrawn from {notice.Owner.Adjective} territory.",
        BorderNoticeKind.SenateScandal => $"Your refusal to withdraw from {notice.Owner.Adjective} territory has caused a senate scandal.",
        BorderNoticeKind.Violate => $"Your violation of {notice.Owner.Adjective} territory has led to war with the {notice.Owner.Plural}.",
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    }, notice.Kind switch
    {
        BorderNoticeKind.Terms => TurnNoticeTextKind.BorderTerms,
        BorderNoticeKind.NearCity => TurnNoticeTextKind.BorderNearCity,
        BorderNoticeKind.AdmireCity => TurnNoticeTextKind.BorderAdmireCity,
        BorderNoticeKind.Withdrawn => notice.Units == 1 ? TurnNoticeTextKind.WithdrawnOne : TurnNoticeTextKind.WithdrawnMany,
        BorderNoticeKind.SenateScandal => TurnNoticeTextKind.SenateScandal,
        BorderNoticeKind.Violate => TurnNoticeTextKind.BorderViolation,
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    }, new(City: notice.City, Adjective: notice.Owner.Adjective, Plural: notice.Owner.Plural, Count: notice.Units.ToString(CultureInfo.InvariantCulture)));

    public void Casualties(LocalCasualtyNotice notice) => Tell(notice.Civilization, notice.NewCasualties == 1
        ? "One new casualty has been recorded."
        : $"{notice.NewCasualties} new casualties have been recorded.",
        notice.NewCasualties == 1 ? TurnNoticeTextKind.CasualtyOne : TurnNoticeTextKind.CasualtyMany,
        new(Count: notice.NewCasualties.ToString(CultureInfo.InvariantCulture)));
}
