using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>U01/V01/V06/V07 local lifecycle presentation. Required revelation/contact
/// children must come from the retained gameplay graph. Announcements without a recipient
/// use the host viewer, or human seats during concealed hotseat processing;
/// spy outcomes and incidents address their explicit owner/actor.</summary>
public sealed class SinglePlayerLifecyclePresentation(Func<OperationContext> current, Func<int> viewer) :
    IUnitCreationEffects, IUnitRevelationEffects, IUnitLossEffects, ISpyEscapeEffects,
    ICivilizationEliminationEffects, ICivilWarEffects
{
    private OperationContext Current => current();
    public SinglePlayerLifecycleEffects Effects => new(this, this, this, this, this, this,
        Incident, CityRemoved, RedrawTile, RedrawMaps);
    public SinglePlayerDeletionPresentation Deletion => new(UnitsChangedAt, _ => Publish(), SynchronizeDeletion);
    private void Publish() => Current.Publish();
    private void Tell(int recipient, string text)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recipient);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(recipient, EntityLimits.Civilizations);
        (Current.Notify ?? throw new InvalidOperationException("Lifecycle presentation requires a scoped notice publisher"))(
            new((byte)recipient), text);
    }
    private void Tell(string text) => Tell(viewer(), text);
    private void Announce(string text)
    {
        int recipient = viewer();
        if (recipient == -1 && Current.World.Globals.Multiplayer == GameMode.Hotseat)
        {
            // Between seats no human owns the view. Public lifecycle news is queued
            // for each human seat; it must not use the absent viewer as a recipient.
            var humans = Current.World.Globals.HumanPlayers;
            for (int civilization = 1; civilization < EntityLimits.Civilizations; ++civilization)
            {
                if (humans.Contains(civilization))
                {
                    Tell(civilization, text);
                }
            }
        }
        else
        { Tell(recipient, text); }
    }
    public void UnitsChangedAt(MapPoint position) => Publish();
    public void RedrawTile(MapPoint position) => Publish();
    public void Redraw(MapPoint position) => Publish();
    public void RedrawMaps() => Publish();
    public void RevealOrigin(MapPoint position) => Publish();
    public void CityRemoved(CityTarget city) => Publish();
    public void RevealSurroundings(int slot, bool allowContact) =>
        throw new InvalidOperationException("Creation requires the retained revelation service");
    public void Meet(int actingCivilization, int otherCivilization, MapPoint position) =>
        throw new InvalidOperationException("Revelation requires the retained diplomatic-contact service");
    private static InvalidOperationException Network() => new("Unit synchronization requires the owning network session");
    private void Sync()
    {
        var world = Current.World;
        if (world.NetworkMovement == null && world.CanInitializeWorld && world.Globals.Multiplayer == GameMode.Tcp)
        { world.FlushTileBatch!(); }
        else
        { (world.NetworkMovement ?? throw Network()).Synchronize(); }
    }
    public void SynchronizeCreation() => Sync();
    public void SynchronizeLoss(MapPoint? redraw) => Sync();
    private void SynchronizeDeletion(MapPoint position, CitySlot? home)
    {
        if (Current.World.NetworkMovement is { } network)
        { network.SynchronizeDeletion(position, home); }
        else
        { Sync(); }
    }

    public void Notice(UnitCreationNotice notice) => Tell(CreationText(notice));
    public void Tutorial(UnitCreationNotice notice, UnitType type)
    {
        string name = RuleText.Display(Current.Process.Rules.Definitions.Units[type.Value].Identity.Name);
        new TutorialGuide(name, new(EncyclopediaSubjectKind.Unit, type.Value)).Publish(Current, viewer(), CreationText(notice));
    }

    private string CreationText(UnitCreationNotice notice) => notice switch
    {
        UnitCreationNotice.TooManyUnits => UnitActionText.Read(Current, UnitActionTextKind.CreationTooManyUnits, "No free unit capacity remains. The new unit could not be created."),
        UnitCreationNotice.Ships => UnitActionText.Read(Current, UnitActionTextKind.CreationShips, "A naval unit is ready. Select it to inspect its movement and orders."),
        UnitCreationNotice.Aircraft => UnitActionText.Read(Current, UnitActionTextKind.CreationAircraft, "An aircraft is ready. Select it to inspect its movement and orders."),
        UnitCreationNotice.Caravan => UnitActionText.Read(Current, UnitActionTextKind.CreationCaravan, "A trade unit is ready. It can travel to a city to deliver its cargo."),
        UnitCreationNotice.FirstMilitary => UnitActionText.Read(Current, UnitActionTextKind.CreationFirstMilitary, "Your first military unit is ready. Select it to inspect its movement and orders."),
        UnitCreationNotice.SecondMilitary => UnitActionText.Read(Current, UnitActionTextKind.CreationSecondMilitary, "Your second military unit is ready. Select a unit to give it orders."),
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    };
    public void Notice(SpyNotice notice)
    {
        string unit = RuleText.Display(Current.Process.Rules.Definitions.Units[notice.Type.Value].Identity.Name);
        string fate = notice.Fate switch
        {
            SpyFate.Survived => UnitActionText.Read(Current, UnitActionTextKind.SpySurvived, $"Your {unit} escaped and will become a veteran.", new(Unit: unit)),
            SpyFate.VeteranSurvived => UnitActionText.Read(Current, UnitActionTextKind.SpyVeteranSurvived, $"Your {unit} survived another mission as a veteran.", new(Unit: unit)),
            SpyFate.Died => UnitActionText.Read(Current, UnitActionTextKind.SpyDied, $"Your {unit} died during the escape attempt.", new(Unit: unit)),
            SpyFate.Caught => UnitActionText.Read(Current, UnitActionTextKind.SpyCaught, $"Your {unit} was caught and lost.", new(Unit: unit)),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        };
        Tell(notice.Owner, notice.Destination is { } destination ? UnitActionText.Read(Current, UnitActionTextKind.SpyDestination, $"{fate} Destination: {destination}.", new(Text: fate, Destination: destination)) : fate);
    }
    public void Destroyed(CivilizationDestroyedNotice notice) => Announce(DestructionText(Current, notice.Adjective, notice.KillerName));
    internal static string DestructionText(OperationContext context, string adjective, string killer) =>
        UnitActionText.Read(context, UnitActionTextKind.CivilizationDestroyed,
            $"The {adjective} civilization has been destroyed by the {killer}.", new(Adjective: adjective, Name: killer));
    public void SpaceshipLost(SpaceshipLossNotice notice) => Announce(ShipLossText(Current, notice.Returning, notice.Adjective));
    internal static string ShipLossText(OperationContext context, bool returning, string adjective) => returning
        ? UnitActionText.Read(context, UnitActionTextKind.SpaceshipReturning, $"{OutcomeText.Date(context.World, context.World.Globals.Year)} · The {adjective} spaceship is returning home.", new(Adjective: adjective))
        : UnitActionText.Read(context, UnitActionTextKind.SpaceshipDestroyed, $"{OutcomeText.Date(context.World, context.World.Globals.Year)} · The {adjective} spaceship has been destroyed.", new(Adjective: adjective));
    public void Schism(CivilWarNotice notice) =>
        Announce(SchismText(Current, notice.ParentAdjective, notice.RebelAdjective));
    internal static string SchismText(OperationContext context, string parent, string rebel) =>
        UnitActionText.Read(context, UnitActionTextKind.CivilWar, $"Civil war has divided the {parent} civilization. The {rebel} rebels have emerged.", new(Adjective: parent, Other: rebel));
    public void Incident(EspionageIncidentNotice notice)
    {
        string victim = notice.Victim.Plural;
        string text = notice.Kind switch
        {
            EspionageIncidentKind.Terror => UnitActionText.Read(Current, UnitActionTextKind.IncidentTerror, $"The {victim} vow revenge over your espionage.", new(Name: victim)),
            EspionageIncidentKind.War => UnitActionText.Read(Current, UnitActionTextKind.IncidentWar, $"Your espionage against the {victim} has become a cause for war.", new(Name: victim)),
            EspionageIncidentKind.Allied => UnitActionText.Read(Current, UnitActionTextKind.IncidentAllied, $"The {victim} are breaking their alliance over your espionage.", new(Name: victim)),
            EspionageIncidentKind.Leniency => UnitActionText.Read(Current, UnitActionTextKind.IncidentLeniency, $"The {victim} show leniency over the stolen knowledge. Attitude: "
                + RuleText.Display(Current.Process.Rules.Definitions.DiplomaticAttitudes[notice.AttitudeCategory
                    ?? throw new InvalidOperationException("A leniency notice requires its attitude category")].Name) + ".", new(Name: victim, Attitude: RuleText.Display(Current.Process.Rules.Definitions.DiplomaticAttitudes[notice.AttitudeCategory ?? throw new InvalidOperationException("A leniency notice requires its attitude category")].Name))),
            EspionageIncidentKind.SenateScandal => UnitActionText.Read(Current, UnitActionTextKind.IncidentSenateScandal, $"An espionage scandal involving the {victim} forces your government to resign.", new(Name: victim)),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        };
        Tell(notice.Actor.Civilization, text);
    }
}
