using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>U05/U06/U07/C09 local combat information and observation publication.
/// The host supplies casualty-history colors from selected content and actual paradrop
/// targeting. Core decides the outcome and eligible viewer before any optional desktop animation.
/// Retained combat, capture and contact decisions belong to their session operations.</summary>
public sealed partial class SinglePlayerCombatPresentation(
    Func<OperationContext> current, Func<int> viewer, Func<int, int> secondaryColor, Action<UnitSlot> targetParadrop) :
    ICityCaptureEffects, ICaptureProductionEffects, ICapturePartisansEffects, IParadropEffects,
    INuclearEffects, ICombatHistoryEffects, ICombatRoundEffects, ICombatResolutionEffects,
    ICombatAftermathEffects, ICombatContinuationEffects
{
    private OperationContext Current => current();
    public SinglePlayerCombatEffects Effects => new(this, this, this, this, this, this, this, this, this, this,
        Treaty, Promotion, Opening, Publish);
    public void Publish() => Current.Publish();
    private void Tell(int recipient, string text, CaptureNotice? capture = null, int? item = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recipient);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(recipient, EntityLimits.Civilizations);
        var context = Current;
        var notify = context.Notify ?? throw new InvalidOperationException("Combat presentation requires a scoped notice publisher");
        if (capture?.Improvement is { } building)
        { item = -building; }
        if (capture?.Kind == CaptureNoticeKind.PalaceEscape)
        { item = -BuildingIds.Palace; }
        if (context.NoticeSource is { } source && (item is not null || capture?.Kind == CaptureNoticeKind.Capture))
        {
            CityTarget? target = null;
            var world = context.World;
            // Wonder announcements precede transfer. Never link a foreign city
            // or rely on the event name to identify a later owner.
            if (!world.Globals.MessageOptions.ZoomToCity && capture?.City is { } city && world.Entities.Cities.Live(city)
                && world.Entities.Cities.At(city).Owner.Value == recipient
                && (capture.Kind == CaptureNoticeKind.PalaceEscape || capture.NewOwner == recipient))
            { target = new(city, world.Entities.Cities.At(city).Token); }
            source.Publish(notify, new((byte)recipient), text, target, new(item, "", false));
        }
        else
        { notify(new((byte)recipient), text); }
    }
    public void Redraw(MapPoint point) => Publish();
    public void Redraw(MapPoint origin, MapPoint target) => Publish();
    public void RedrawNeighbors(MapPoint point) => Publish();
    public void RedrawStatus() => Publish();
    public void RefreshInfo() => Publish();
    public void RefreshMilitaryAdvisor() => Publish();
    public void RefreshHistory(int civilization) => Publish();
    // This is the local resolution publication boundary, also reached without network play.
    public void Synchronize() => Publish();
    public void CityUnitChanged(UnitSlot unit, MapPoint origin) => Publish();
    public int SecondaryColor(int civilization) => secondaryColor(civilization);
    public string PluralName(int civilization) => OutcomeText.Plural(Current, civilization);
    public void EnterTargeting(UnitSlot unit) => targetParadrop(unit);

    // Core already gated these calls for the local viewer. The actor/owner operand is
    // not the observer: an enemy paradrop or capture must not change the enemy's view.
    public void EnsureVisible(MapPoint point, int owner) => Focus(point, viewer());
    public void MoveCursor(MapPoint target) => Focus(target, viewer());
    private void Focus(MapPoint point, int observer) => new SinglePlayerEmissaryPresentation(current).EnsureVisible(point, observer);
    public void Explosion(MapPoint point, int kind) => Publish();
    public void Animate(MapPoint target) => Publish();
    internal Action<int, MapPoint>? SpecialImpact { get; init; }
    public void Animate(MapPoint target, int actor, int occupant)
    {
        int observer = viewer();
        var world = Current.World;
        if (observer > 0 && observer == world.Multiplayer.LocalHuman &&
            (actor == observer || occupant == observer || world.Globals.RevealMap != 0 ||
             world.Globals.Status.Scenario && world.Scenario.Flags.WholeMapReveal))
        {
            SpecialImpact?.Invoke(observer, target);
            Cue(observer, UnitSoundEffect.NuclearExplosion);
        }

        Publish();
    }
    public void Animate(UnitSlot unit, MapPoint approach, MapPoint target, int direction) => Publish();
    internal Action<int, UnitSoundEffect>? PlayCue { get; init; }

    private void Cue(int observer, UnitSoundEffect effect)
    {
        if (observer > 0 && observer == viewer() && Current.World.Globals.GameOptions.Sound)
        {
            PlayCue?.Invoke(observer, effect);
        }
    }

    private bool Disclosed(UnitSlot slot, MapPoint tile, int observer)
    {
        var world = Current.World;
        ref var unit = ref world.Entities.Units.At(slot);
        return observer > 0 && observer == world.Multiplayer.LocalHuman &&
            (unit.Owner.Value == observer || unit.Visibility.Contains(observer) && world.Map.IsRevealedTo(tile, observer) ||
             world.Globals.RevealMap != 0 || world.Globals.Status.Scenario && world.Scenario.Flags.WholeMapReveal);
    }

    public void Sound(PreparedCombat combat, CombatSound sound, int argument)
    {
        if (PlayCue is not null && Disclosed(combat.Attacker, combat.Origin, viewer()) && Disclosed(combat.Defender, combat.Target, viewer()))
        {
            Sound(sound, argument);
        }
    }

    public void Sound(CombatSound sound, int argument)
    {
        if (sound == CombatSound.Helicopter)
        {
            Cue(viewer(), UnitSoundEffect.HelicopterShot);
        }
        else if (Enum.TryParse<UnitSoundEffect>(sound.ToString(), out var effect) && Enum.IsDefined(effect))
        {
            Cue(viewer(), effect);
        }
    }
    public void BarracksSound() { }
    public void InfantrySound() { }
    public void SpaceshipLost(SpaceshipLossNotice notice) => new SinglePlayerLifecyclePresentation(current, viewer).SpaceshipLost(notice);

    public void Rejected(UnitSlot unit, ParadropRejection reason, int range) => Tell(Current.World.Entities.Units.At(unit).Owner.Value,
        reason switch
        {
            ParadropRejection.AlreadyMoved => MovementText.Read(Current, MovementTextKind.ParadropAlreadyMoved, "This unit has already moved or paradropped this turn."),
            ParadropRejection.RequiresCityOrAirbase => MovementText.Read(Current, MovementTextKind.ParadropRequiresCityOrAirbase, "A paradrop must begin in a city or at an airbase."),
            ParadropRejection.Ocean => MovementText.Read(Current, MovementTextKind.ParadropOcean, "A paradrop cannot land in the ocean."),
            ParadropRejection.ForeignUnit => MovementText.Read(Current, MovementTextKind.ParadropForeignUnit, "A foreign unit occupies the paradrop destination."),
            ParadropRejection.Range => MovementText.Read(Current, MovementTextKind.ParadropRange, $"The destination is beyond this unit's paradrop range of {range}.", new(Number: MovementText.Number(range))),
            _ => throw new ArgumentOutOfRangeException(nameof(reason))
        });
    public void Announce(ParadropAnnouncement announcement) => Tell(viewer(),
        announcement.CityName is { } city ? MovementText.Read(Current, MovementTextKind.ParadropCity, $"A {announcement.Adjective} {announcement.UnitName} is paradropping to ({announcement.Target.X}, {announcement.Target.Y}) near {city}.", new(Adjective: announcement.Adjective, Unit: announcement.UnitName, X: MovementText.Number(announcement.Target.X), Y: MovementText.Number(announcement.Target.Y), City: city)) : MovementText.Read(Current, MovementTextKind.ParadropDestination, $"A {announcement.Adjective} {announcement.UnitName} is paradropping to ({announcement.Target.X}, {announcement.Target.Y}).", new(Adjective: announcement.Adjective, Unit: announcement.UnitName, X: MovementText.Number(announcement.Target.X), Y: MovementText.Number(announcement.Target.Y))));
    public void Notice(CapturePartisansNotice notice) => Tell(viewer(),
        MovementText.Read(Current, MovementTextKind.Partisans, $"{notice.Adjective} partisans have gathered near {notice.CityName}.", new(Adjective: notice.Adjective, City: notice.CityName)), item: UnitTypeIds.Partisans);
    public void Notice(NuclearNotice notice) => Tell(notice.Recipient, NuclearText(Current, notice.Kind, notice.Name));
    internal static string NuclearText(OperationContext context, NuclearNoticeKind kind, string name) => kind switch
    {
        NuclearNoticeKind.UseWeapons => MovementText.Read(context, MovementTextKind.NuclearUseWeapons, $"The {name} have used nuclear weapons.", new(Name: name)),
        NuclearNoticeKind.Intercepted => MovementText.Read(context, MovementTextKind.NuclearIntercepted, $"The nuclear attack was intercepted by the defenses of {name}.", new(Name: name)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
    public void Treaty(CombatTreatyNotice notice) => Tell(notice.Recipient, TreatyText(Current, notice.Kind, notice.AttackerName));
    internal static string TreatyText(OperationContext context, CombatTreatyNoticeKind kind, string name) => kind switch
    {
        CombatTreatyNoticeKind.SneakAttack => MovementText.Read(context, MovementTextKind.TreatySneakAttack, $"The {name} have launched a sneak attack.", new(Winner: name)),
        CombatTreatyNoticeKind.BreakCeasefire => MovementText.Read(context, MovementTextKind.TreatyBreakCeasefire, $"The {name} have broken the ceasefire by attacking.", new(Winner: name)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
    public void Promotion(CombatPromotionNotice notice) => Tell(notice.Owner, PromotionText(Current, notice.Name));
    internal static string PromotionText(OperationContext context, string name) =>
        MovementText.Read(context, MovementTextKind.Promotion, $"Your {name} has become a veteran.", new(Name: name));
    public void Notice(CombatFinalNotice notice) => Tell(notice.Recipient, notice.Kind switch
    {
        CombatFinalNoticeKind.MultipleLoss => MovementText.Read(Current, MovementTextKind.CombatMultipleLoss, $"You lost {notice.Count} units in the battle between the {notice.AttackerName} and the {notice.DefenderName}.", new(Number: MovementText.Number(notice.Count), Winner: notice.AttackerName, Loser: notice.DefenderName)),
        CombatFinalNoticeKind.MultipleWin => MovementText.Read(Current, MovementTextKind.CombatMultipleWin, $"You defeated {notice.Count} units in the battle between the {notice.AttackerName} and the {notice.DefenderName}.", new(Number: MovementText.Number(notice.Count), Winner: notice.AttackerName, Loser: notice.DefenderName)),
        CombatFinalNoticeKind.Ransom => MovementText.Read(Current, MovementTextKind.CombatRansom, $"You received {notice.Gold} gold in ransom for the captured barbarian leader.", new(Number: MovementText.Number(notice.Gold))),
        _ => AlertText(Current, notice.Kind, notice.DefenderName, notice.AttackerName)
    });
    internal static string AlertText(OperationContext context, CombatFinalNoticeKind kind, string defender, string attacker) => kind switch
    {
        CombatFinalNoticeKind.CancelPeace => MovementText.Read(context, MovementTextKind.CombatCancelPeace, $"The battle between the {attacker} and the {defender} has ended their peace agreement.", new(Winner: attacker, Loser: defender)),
        CombatFinalNoticeKind.AllyUnderAttack => MovementText.Read(context, MovementTextKind.CombatAllyUnderAttack, $"Your allies, the {defender}, are under attack by the {attacker}.", new(Loser: defender, Winner: attacker)),
        CombatFinalNoticeKind.AllyAttacking => MovementText.Read(context, MovementTextKind.CombatAllyAttacking, $"Your allies, the {attacker}, are attacking the {defender}.", new(Winner: attacker, Loser: defender)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}


/// <summary>One viewer's disposable combat result. No foreign target identities, stack counts or private statistics.</summary>
public sealed record BattleDisplay(int Observer, MapPoint Origin, MapPoint Target, BattleParticipant Attacker,
    BattleParticipant Defender, bool AttackerWon, bool Fast, string Modifier);
public sealed record BattleParticipant(string Label, int? Type, int? Strength, CivilizationSlot? Owner = null);

public sealed partial class SinglePlayerCombatPresentation
{
    internal Action<BattleDisplay>? Battle { get; init; }

    public void ShowResult(int observer, PreparedCombat combat, bool attackerWon)
    {
        if (Battle is null || observer != viewer())
        {
            return;
        }

        var world = Current.World;
        var rules = Current.Process.Rules;
        BattleParticipant Identify(UnitSlot slot, MapPoint tile, int strength)
        {
            ref var unit = ref world.Entities.Units.At(slot);
            bool own = unit.Owner.Value == observer;
            if (!Disclosed(slot, tile, observer))
            {
                return new("Unidentified unit", null, null);
            }

            string name = RuleText.Display(rules.Definitions.Units[unit.Type.Value].Identity.Name);
            string side = own ? "Your" : CivilizationText.Adjective(world, rules, unit.Owner.Value);
            return new($"{side} {name}", unit.Type.Value, own ? strength : null, unit.Owner);
        }

        var attacker = Identify(combat.Attacker, combat.Origin, combat.Attack);
        var defender = Identify(combat.Defender, combat.Target, combat.Defense);
        if (attacker.Type is null && defender.Type is null)
        {
            return;
        }

        string modifier = combat.Scramble && defender.Type is not null ? "Scramble" : combat.ShoreBombard && attacker.Type is not null ? "Shore bombardment" : "";
        Battle(new(observer, combat.Origin, combat.Target, attacker, defender, attackerWon, world.Globals.GameOptions.FastSlide, modifier));
    }
}
