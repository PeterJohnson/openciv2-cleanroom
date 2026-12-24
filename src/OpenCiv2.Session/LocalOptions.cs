using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

public sealed record SaveDetails(string FileStem, string Date, Difficulty Difficulty);
public enum OptionGroup { Game, Graphics, Messages, Grid, Multiplayer }
public sealed record CityLocation(MapPoint Position, CitySlot Slot, CityToken Token, string Name, bool Inspect = false);
public sealed record TradeCityInfo(string Name, string Owner, OwnedList<string> Demand);
public sealed record MapCityClick(CityTarget? Visit, TradeCityInfo? Information);
public sealed record LocalOptions(GameOptionChoices Game, GraphicsOptionChoices Graphics, MessageOptionChoices Messages, bool Grid, MultiplayerOptionChoices? Multiplayer)
{
    public bool ShipsAllowed { get; init; }
    public bool EndOfTurn { get; init; }
    public bool ResumeMovement { get; init; }
    public int ParadropRange { get; init; }
    public MovementMode MovementMode { get; init; }
}

/// <summary>Trusted local presentation actions. Recheck the actual frontend
/// binding and draft at acceptance. No configuration API is added to Lua.</summary>
public interface ILocalOptions
{
    LocalOptions? ReadOptions(IPlayerClient player);
    SaveDetails? ReadSaveDetails(IPlayerClient player);
    string? CalendarDate(IPlayerClient player, int year);
    bool ApplyOptions(IPlayerClient player, OptionGroup group, LocalOptions expected, LocalOptions changed, IMusicControl music);
    OwnedList<CityLocation> FindCities(IPlayerClient player);
    int? TerrainHelp(IPlayerClient player, MapPoint point);
    MapCityClick? InspectMap(IPlayerClient player, MapPoint point);
}

public sealed partial class SinglePlayerGame : ILocalOptions
{
    private bool MayConfigure(IPlayerClient player) => ReferenceEquals(player, Player) && Ready && !Busy && NeedsInput && !runtime.ContentEditing;
    string? ILocalOptions.CalendarDate(IPlayerClient player, int year) =>
        ReferenceEquals(player, Player) ? session.CalendarDate(year) : null;
    SaveDetails? ILocalOptions.ReadSaveDetails(IPlayerClient player) =>
        ReferenceEquals(player, Player) ? session.SaveDetails(player.Identity.Observer) : null;
    LocalOptions? ILocalOptions.ReadOptions(IPlayerClient player) => MayConfigure(player) ? session.ReadOptions() : null;
    bool ILocalOptions.ApplyOptions(IPlayerClient player, OptionGroup group, LocalOptions expected, LocalOptions changed, IMusicControl music) =>
        MayConfigure(player) ? session.ApplyOptions(group, expected, changed, music) : throw new InvalidOperationException("Game options are no longer available.");
    MapCityClick? ILocalOptions.InspectMap(IPlayerClient player, MapPoint point) =>
        MayConfigure(player) ? session.InspectMap(player.Identity.Observer, point) : null;
    int? ILocalOptions.TerrainHelp(IPlayerClient player, MapPoint point) =>
        MayConfigure(player) ? session.TerrainHelp(player.Identity.Observer, point) : null;
    OwnedList<CityLocation> ILocalOptions.FindCities(IPlayerClient player) =>
        MayConfigure(player) ? session.FindCities(player.Identity.Observer) : new([]);
}

public sealed partial class HotseatGame : ILocalOptions
{
    private bool MayConfigure(IPlayerClient player) => Player is not null && ReferenceEquals(player, Player) && CanSave;
    string? ILocalOptions.CalendarDate(IPlayerClient player, int year) =>
        ReferenceEquals(player, Player) ? session.CalendarDate(year) : null;
    SaveDetails? ILocalOptions.ReadSaveDetails(IPlayerClient player) =>
        ReferenceEquals(player, Player) ? session.SaveDetails(player.Identity.Observer) : null;
    LocalOptions? ILocalOptions.ReadOptions(IPlayerClient player) => MayConfigure(player) ? session.ReadOptions() : null;
    bool ILocalOptions.ApplyOptions(IPlayerClient player, OptionGroup group, LocalOptions expected, LocalOptions changed, IMusicControl music) =>
        MayConfigure(player) ? session.ApplyOptions(group, expected, changed, music) : throw new InvalidOperationException("Game options are no longer available.");
    MapCityClick? ILocalOptions.InspectMap(IPlayerClient player, MapPoint point) =>
        MayConfigure(player) ? session.InspectMap(player.Identity.Observer, point) : null;
    int? ILocalOptions.TerrainHelp(IPlayerClient player, MapPoint point) =>
        MayConfigure(player) ? session.TerrainHelp(player.Identity.Observer, point) : null;
    OwnedList<CityLocation> ILocalOptions.FindCities(IPlayerClient player) =>
        MayConfigure(player) ? session.FindCities(player.Identity.Observer) : new([]);
}

public sealed partial class NetworkTurns : ILocalOptions
{
    public IPlayerClient? Player { get; private set; }
    public void BindFrontend(ParticipantId seat)
    {
        if (Player != null || runtime.Participant(seat).Civilization.Value != Local)
        {
            throw new InvalidOperationException("Expected the local network seat");
        }
        Player = runtime.Bind(seat, ControllerKind.Frontend);
    }
    internal bool WaitingForUnit => human?.WaitingForUnit == true;
    private bool MayConfigure(IPlayerClient player) => Player is not null && ReferenceEquals(player, Player) && !runtime.HasPendingCommands && !Stopped;
    string? ILocalOptions.CalendarDate(IPlayerClient player, int year) =>
        ReferenceEquals(player, Player) ? CalendarDate(year) : null;
    SaveDetails? ILocalOptions.ReadSaveDetails(IPlayerClient player) =>
        ReferenceEquals(player, Player) ? SaveDetails(player.Identity.Observer) : null;
    LocalOptions? ILocalOptions.ReadOptions(IPlayerClient player) => MayConfigure(player) ? ReadOptions() : null;
    bool ILocalOptions.ApplyOptions(IPlayerClient player, OptionGroup group, LocalOptions expected, LocalOptions changed, IMusicControl music) =>
        MayConfigure(player) ? ApplyOptions(group, expected, changed, music) : throw new InvalidOperationException("Game options are no longer available.");
    MapCityClick? ILocalOptions.InspectMap(IPlayerClient player, MapPoint point) =>
        MayConfigure(player) ? InspectMap(player.Identity.Observer, point) : null;
    int? ILocalOptions.TerrainHelp(IPlayerClient player, MapPoint point) =>
        MayConfigure(player) ? TerrainHelp(player.Identity.Observer, point) : null;
    OwnedList<CityLocation> ILocalOptions.FindCities(IPlayerClient player) =>
        MayConfigure(player) ? FindCities(player.Identity.Observer) : new([]);
}

public abstract partial class LocalGameplaySession
{
    private bool Monthly => runtime.World.Globals.Status.Scenario && runtime.World.Scenario.YearIncrement < 0;
    private string? FormatCalendar(int year) => Reports.FormatCalendar?.Invoke(year, Monthly)
        ?? CalendarText.Format(year, Monthly, runtime.Process.Rules.Labels);
    internal string CalendarDate(int year) => FormatCalendar(year)
        ?? (Monthly ? $"Month {year}" : $"{Math.Abs((long)year)} {(year < 0 ? "BC" : "AD")}");

    internal SaveDetails SaveDetails(CivilizationSlot observer)
    {
        var world = runtime.World;
        int year = world.Globals.Year;
        var date = CalendarDate(year);
        string stem;
        if (Monthly)
        {
            // The calendar presenter supplies the selected language's month
            // followed by the absolute year. F06 reverses those fields.
            string number = Math.Abs(year / 12).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var formatted = year == 0 ? FormatCalendar(12) : FormatCalendar(year);
            string suffix = year == 0 ? " 1" : " " + number;
            string month = formatted is not null && formatted.EndsWith(suffix, StringComparison.Ordinal) ?
                formatted[..^suffix.Length] : (year < 0 ? 12 - Math.Abs(year % 12) : year % 12 + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            stem = number + month;
        }
        else
        {
            stem = ClassicSaveOperation.AnnualStem(CivilizationText.Leader(world, runtime.Process.Rules, observer.Value), year);
        }

        return new(stem.ToLowerInvariant(), date, world.Globals.Difficulty);
    }

    // P01 §7. Check occupancy in the owner. The displayed map may
    // withhold current occupants, even when the terrain is explored.
    internal int? TerrainHelp(CivilizationSlot observer, MapPoint point)
    {
        var map = runtime.World.Map;
        if (!map.Geometry.InBounds(point) || map.CityOrUnitOwner(point) is not null ||
            !map.IsRevealedTo(point, observer.Value) && !presentation.UnrestrictedReports())
        {
            return null;
        }

        var terrain = map.TileAt(point).Terrain;
        int special = terrain == Terrain.Grassland ? Geometry.GrasslandShield(point) ? 1 : 0 : map.SpecialResource(point);
        return (int)terrain + 11 * special;
    }

    // P01 §7. Consume the tile even when no interface may be shown. Never return
    // a target or a name from the blocked case, or refresh the city's economy.
    internal MapCityClick? InspectMap(CivilizationSlot observer, MapPoint position)
    {
        var world = runtime.World;
        if (!world.Map.Geometry.InBounds(position) || CityQueries.At(world, position) is not { } slot)
        {
            return null;
        }

        ref var city = ref world.Entities.Cities.At(slot);
        if (city.Owner == observer)
        {
            return null;
        }

        var target = new CityTarget(slot, city.Token);
        if (world.Globals.Status.Scored || presentation.UnrestrictedReports() || city.Flags.Investigated)
        {
            return new(target, null);
        }

        var rules = runtime.Process.Rules;
        if (!CivilizationKnowledge.KnowsAdvance(world.Civilizations, observer.Value, AdvanceIds.Trade) ||
            !world.Map.IsRevealedTo(position, observer.Value) ||
            !(city.KnownTo.Contains(observer.Value) || world.Globals.Status.HasScenario && world.Scenario.Flags.WholeMapReveal))
        {
            return new(null, null);
        }

        var demands = new List<string>();
        for (int i = 0; i < CityLimits.TradeRoutes; ++i)
        {
            int signed = city.Demands[i];
            int index = Math.Abs(signed);
            if (index >= rules.Definitions.Commodities.Length)
            {
                continue;
            }

            string name = rules.Definitions.Commodities[index].Name;
            if (!string.IsNullOrWhiteSpace(name))
            {
                demands.Add(name + (signed < 0 ? " (unavailable)" : ""));
            }
        }
        return new(null, new(city.Name, CivilizationText.Plural(world, rules, city.Owner.Value), new(demands)));
    }

    internal OwnedList<CityLocation> FindCities(CivilizationSlot observer)
    {
        var world = runtime.World;
        bool all = world.Globals.Status.Scored || presentation.UnrestrictedReports() || world.Globals.Status.HasScenario && world.Scenario.Flags.WholeMapReveal;
        var result = new List<CityLocation>();
        var cities = world.Entities.Cities.Scanned;
        for (int i = 0; i < cities.Length; i++)
        {
            ref readonly var city = ref cities[i];
            if (!city.Token.Occupied || !(all || city.Owner == observer || city.KnownTo.Contains(observer.Value)))
            { continue; }
            var slot = new CitySlot((ushort)i);
            string name = city.Name;
            if (city.Owner != observer)
            { name += $" ({CivilizationText.Adjective(world, runtime.Process.Rules, city.Owner.Value)})"; }
            if (world.Globals.Status.HasScenario && world.Scenario.Flags.ObjectiveVictory && CityObjectives.Value(world, slot) is > 0 and var count)
            { name += count == 1 ? " (Objective)" : $" (Objective ×{count})"; }
            result.Add(new(city.Position, slot, city.Token, name, city.Owner != observer && world.Globals.Status.Scored));
        }
        return new(result);
    }

    // A completed command can leave F04 suspended at the old input
    // boundary. Only the round owner can decide whether to end the phase.
    // Hotseat already consumes this boundary through its private scheduler.
    private bool ResumeMovement()
    {
        var world = runtime.World;
        if (this is not (SinglePlayerSession { WaitingForUnit: true } or NetworkTurns { WaitingForUnit: true }) || !inputHandled || !world.PlayerPhaseActive || world.MovementMode != MovementMode.MoveUnits)
        {
            return false;
        }

        if (world.Globals.ActiveUnit is not { } slot || !UnitActivation.Selectable(world, runtime.Process.Rules.Definitions, slot.Value))
        {
            return true;
        }

        ref readonly var actor = ref world.Entities.Units.At(slot);
        return actor.Flags.Automated || actor.Orders == UnitOrder.Fortifying;
    }

    internal LocalOptions ReadOptions()
    {
        var o = runtime.World.Globals.GameOptions;
        var m = runtime.World.Globals.MessageOptions;
        var p = runtime.Process.MultiplayerPreferences;
        var live = runtime.World.Multiplayer.Saved;
        // Another simultaneous player can update the shared turn flags while
        // our local movement phase is still suspended at the same input.
        bool endOfTurn = this is NetworkTurns { NeedsInput: true } network && live.Simultaneous
            ? !network.WaitingForUnit && runtime.World.Globals.ActiveUnit is null
            : runtime.World.Globals.TransientFlags.EndOfTurn;
        return new(new(o.Sound, o.Music, o.Wait, o.Autosave, o.EnemyMoves, o.SkipEnemyPauses, o.FastSlide, o.Advice, o.Tutorial, o.MouseGoTo, o.EnterClosesCity),
            new(o.Throne, o.Diplomacy, o.Heralds, o.AdvanceCivilopedia, o.Council, o.WonderMovies),
            new(!m.GrowthHalted, !m.ImprovementBuilt, !m.UnitBuilt, !m.InvalidBuild, !m.Disorder, !m.OrderRestored, !m.Celebration,
                !m.FoodLow, !m.Pollution, !m.ProductionPenalty, !m.ZoomToCity), o.Grid,
            runtime.World.Globals.Multiplayer == GameMode.Hotseat ? new(p.ClearChatNewGame, p.ClearChatBoot, live.DoubleProduction, live.DoubleMovement) : null)
        { ShipsAllowed = !runtime.World.Globals.Rules.Bloodlust, EndOfTurn = endOfTurn, ResumeMovement = ResumeMovement(), MovementMode = runtime.World.MovementMode, ParadropRange = runtime.Process.Rules.Definitions.Cosmic.ParadropRange };
    }

    internal bool ApplyOptions(OptionGroup group, LocalOptions expected, LocalOptions changed, IMusicControl music)
    {
        if (ReadOptions() != expected)
        { throw new InvalidOperationException("Options changed. Reopen the settings and try again."); }
        if (!Enum.IsDefined(group))
        { throw new ArgumentOutOfRangeException(nameof(group)); }
        runtime.SinglePlayerRecorder?.Invalidate();
        if (group == OptionGroup.Game)
        { return Configuration.ApplyGame(runtime, changed.Game, editorPreferences, music); }
        if (group == OptionGroup.Graphics)
        { return Configuration.ApplyGraphics(runtime, changed.Graphics, editorPreferences, () => true, () => { }); }
        if (group == OptionGroup.Messages)
        { return Configuration.ApplyMessages(runtime, changed.Messages, editorPreferences); }
        if (group == OptionGroup.Multiplayer)
        {
            if (expected.Multiplayer is null || changed.Multiplayer is not { } proposed)
            { throw new InvalidOperationException("Multiplayer options require hotseat."); }
            // The local caller publishes the chat preferences before installing
            // either gameplay setting. N03 network proposals use MultiplayerOptions.
            ref var p = ref runtime.Process.MultiplayerPreferences;
            ref var live = ref runtime.World.Multiplayer.Saved;
            p.ClearChatNewGame = proposed.ClearChatOnNewGame;
            p.ClearChatBoot = proposed.ClearChatOnBoot;
            bool saved = editorPreferences.Write(PreferenceFiles.Capture(runtime.Process), () => runtime.Publish());
            p.DoubleMovement = proposed.DoubleMovement;
            p.DoubleProduction = proposed.DoubleProduction;
            if (live.DoubleMovement != p.DoubleMovement || live.DoubleProduction != p.DoubleProduction)
            {
                live.DoubleMovement = p.DoubleMovement;
                live.DoubleProduction = p.DoubleProduction;
                DoubleMovement.Apply(GameMode.Hotseat, live.DoubleMovement, runtime.Process.Rules, _ => runtime.Publish());
            }
            runtime.Publish();
            return saved;
        }
        runtime.World.Globals.GameOptions.Grid = changed.Grid;
        runtime.Publish();
        ClassicConfigurationMetadata.CopyOptionsToPreferences(runtime.Process, runtime.World);
        runtime.Process.OrdinaryPreferences.GameOptions = runtime.World.Globals.GameOptions;
        return editorPreferences.Write(PreferenceFiles.Capture(runtime.Process), () => runtime.Publish());
    }
}
