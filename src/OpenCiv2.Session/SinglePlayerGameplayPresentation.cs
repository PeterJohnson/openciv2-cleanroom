using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

/// <summary>Presentation binding for the complete local gameplay service graph.
/// The host supplies the active operation scope, viewer, content colors, targeting and
/// scenario wonder-presentation request. Decisions stay in retained operations.</summary>
public sealed class SinglePlayerGameplayPresentation
{
    private readonly Func<OperationContext> current;
    private readonly Func<int> viewer;
    public SinglePlayerResearchPresentation Research { get; }
    public SinglePlayerGameplayEffects Effects { get; }
    public SinglePlayerTurnPresentation Turns { get; }

    public SinglePlayerCityPresentation Cities(Func<bool> windowShown, Action<CityTarget, bool> completed,
        Action<int> showShip, Action<int> wonderMovie) =>
        new(current, viewer, Research, windowShown, completed, showShip, wonderMovie);

    public SinglePlayerGameplayPresentation(Func<OperationContext> current, Func<int> viewer,
        Func<int, int> secondaryColor, Action<UnitSlot> targetParadrop, Action suppressWonders,
        Func<CitySlot?>? selectedCity = null, int researchNoticeMode = 0,
        Action<MovementSlide>? slide = null, Action<int>? enemyPause = null, Action<BattleDisplay>? battle = null, Action<int, MapPoint>? specialImpact = null, Action<int, UnitSoundEffect>? sound = null, Action<int, string>? interruption = null, Action<MovementSlide, int>? follow = null)
    {
        this.current = current;
        this.viewer = viewer;
        Turns = new(current, viewer);
        Research = new(current, viewer, selectedCity, researchNoticeMode);
        var emissary = new SinglePlayerEmissaryPresentation(current);
        var diplomacy = new SinglePlayerDiplomacyPresentation(current, viewer);
        var lifecycle = new SinglePlayerLifecyclePresentation(current, viewer);
        var combat = new SinglePlayerCombatPresentation(current, viewer, secondaryColor, targetParadrop) { Battle = battle, SpecialImpact = specialImpact, PlayCue = sound };
        var missions = new SinglePlayerMissionPresentation(current, viewer);
        var movement = new SinglePlayerMovementPresentation(current, viewer) { Movement = slide, Follow = follow, EnemyPause = enemyPause, Interruption = interruption };
        Effects = new(Research, Research, emissary, diplomacy.Effects(Research), lifecycle.Effects,
            combat.Effects, missions.Effects, movement.Effects, movement, lifecycle.Deletion,
            Government, Upgrade, Production, Airlift, suppressWonders);
    }

    private void Tell(int recipient, string text, int? item = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recipient);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(recipient, EntityLimits.Civilizations);
        var context = current();
        var notify = context.Notify ?? throw new InvalidOperationException("Gameplay presentation requires a scoped notice publisher");
        if (item is not null && context.NoticeSource is { } source)
        { source.Publish(notify, new((byte)recipient), text, null, new(item, "", false)); }
        else
        { notify(new((byte)recipient), text); }
    }

    // V02: Core emits before changing government; retain the current leader's old title.
    private void Government(GovernmentChangeNotice notice)
    {
        var context = current();
        string title = OutcomeText.Title(context, notice.Civilization),
            leader = OutcomeText.Leader(context, notice.Civilization), adjective = OutcomeText.Adjective(context, notice.Civilization);
        string government = RuleText.Display(context.Process.Rules.Definitions.Governments[notice.NewGovernment].Identity.Name);
        Tell(viewer(), notice.Overthrown
            ? $"{title} {leader} of the {adjective} civilization has been overthrown. New government: {government}."
            : $"The {adjective} civilization under {title} {leader} is changing its government to {government}.");
    }

    // C08 announces each old type before assigning replacements in its ascending pass.
    private void Upgrade(LeonardoUpgradeNotice notice) => Tell(notice.Owner,
        UpgradeText(notice.OldName, notice.NewName, notice.WonderName));
    internal static string UpgradeText(string oldName, string newName, string wonder) =>
        $"{wonder} is upgrading your {oldName} units to {newName}.";

    // C06 supplies civilization-wide information, not a disclosure of a hidden city name.
    private void Production(ProductionWonderNotice notice) => Tell(viewer(), notice.Kind switch
    {
        ProductionWonderNoticeKind.Start => $"The {notice.Civilization} have started building {notice.Name}.",
        ProductionWonderNoticeKind.Switch => $"The {notice.Civilization} have switched from building "
            + $"{notice.PreviousName ?? throw new InvalidOperationException("A wonder switch requires its previous name")} to {notice.Name}.",
        ProductionWonderNoticeKind.Abandon => $"The {notice.Civilization} have abandoned building {notice.Name}.",
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    }, -(39 + notice.Wonder));

    // U05's AI donor continuation emits these after relocation and possible deletion.
    private void Airlift(AiAirliftNotice notice) => Tell(viewer(), notice.ShotDown
        ? $"An airlift to {notice.Name} was shot down."
        : $"An airlift to {notice.Name} was spotted.");
}
