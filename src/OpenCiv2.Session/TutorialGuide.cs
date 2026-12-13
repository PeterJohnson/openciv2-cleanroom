using System.Runtime.CompilerServices;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>A transient reading aid on a recipient's notice. Restored history retains
/// the original text and never reissues an old hint or moves the camera.</summary>
public sealed record TutorialGuide(string Heading, EncyclopediaSubject Subject, MapPoint? Center = null)
{
    public string? Reference { get; private init; }
    public bool ResearchChoice { get; internal init; }
    public RuleIllustration? Illustration { get; private init; }
    private static readonly ConditionalWeakTable<PlayerNotice, TutorialGuide> guides = new();
    internal void Attach(PlayerNotice notice) => guides.Add(notice, this);
    public static TutorialGuide? Read(PlayerNotice notice) => guides.TryGetValue(notice, out var guide) ? guide : null;

    internal void Publish(OperationContext context, int recipient, string text)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recipient);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(recipient, EntityLimits.Civilizations);
        var notify = context.Notify ?? throw new InvalidOperationException("Tutorial requires a scoped publisher");
        CivilizationSlot player = new((byte)recipient);
        if (context.NoticeSource is not { } source)
        { notify(player, text); return; }
        var kind = Subject.Kind switch
        {
            EncyclopediaSubjectKind.Advance => ResearchTopic.Advance,
            EncyclopediaSubjectKind.Unit => ResearchTopic.Unit,
            _ => ResearchTopic.Improvement
        };
        var art = ResearchIllustrations.For(context.Process.Rules.Definitions, kind, Subject.Slot);
        source.PublishGuide(notify, player, text, this with { Illustration = art, Reference = ResearchReference.Text(context.Process.Rules, kind, Subject.Slot) });
    }
}
