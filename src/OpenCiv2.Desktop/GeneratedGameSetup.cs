using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

/// <summary>F05 choices on the candidate's serialized worker lane. UI questions carry
/// owned values; neither the UI nor another game can access this candidate.</summary>
internal sealed class GeneratedGameSetup(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation, Func<uint>? patternSeed = null)
    : IWorldSizeInteraction, IPlayerSetupInteraction, IHotseatOptionsInteraction, IHotseatRosterInteraction
{
    public OpenCiv2.Formats.Graphics.MapArtSelection? Artwork { get; set; }
    private readonly List<string> roster = [];
    private bool retrySize;
    private string worldSize = "";
    private readonly List<string> terrain = [];
    private string WorldSummary => string.Join("  ·  ", new[] { worldSize }.Concat(terrain));
    private string plural = "", leader = "";
    private readonly Dictionary<int, string> overrides = [];
    private readonly List<string> opponents = [];
    private int style = -1;
    private SetupReply Ask(SetupPrompt question)
    {
        cancellation.ThrowIfCancellationRequested();
        return ask(question with { Artwork = Artwork }).WaitAsync(cancellation).GetAwaiter().GetResult();
    }
    private int Choose(string id, string title, string[] choices, int selected = 0, string cancel = "Back", string description = "") =>
        Ask(new(id, title, "", choices.Select((label, i) => new SetupOption(i, label)).ToArray(), selected, CancelLabel: cancel, DisplayDescription: description)).Choice;
    private static SetupNumericChoice Numeric(int choice, int random) => choice == random
        ? new SetupNumericChoice.Random() : new SetupNumericChoice.Selected(choice);

    public PremadeWorldChoices MapChoices => new(
        () => MapChoice("map-pattern", "Special-resource pattern", ["Generate a new pattern", "Keep the map's pattern"]),
        () => MapChoice("map-starts", "Civilization starting locations", ["Choose new locations", "Use the map's starting locations"]),
        () => patternSeed is null ? unchecked((uint)Environment.TickCount) : patternSeed())
    {
        Describe = map =>
        {
            terrain.Clear();
            string topology = map.Flat ? "Flat" : "Wraps east–west";
            string pattern = map.Pattern < 2 ? "New resource pattern" : $"Resource pattern {map.Pattern}";
            worldSize = $"{map.Name}  ·  {map.TilesPerRow} × {map.Height}  ·  {topology}\n{pattern}  ·  {map.StartHints} start hints";
        }
    };

    private int MapChoice(string id, string title, string[] labels)
    {
        int choice = Choose(id, title, labels, 1, "", WorldSummary);
        terrain.Add(id == "map-pattern" ? choice == 0 ? "New resources" : "Keep resources"
            : choice == 0 ? "New starts" : "Keep starts");
        return choice;
    }

    public WorldSizeChoice ChoosePreset(WorldSize rememberedPreset)
    {
        retrySize = false;
        terrain.Clear();
        string[] sizes = ["Small (2,000 tiles)", "Normal (4,000 tiles)", "Large (9,000 tiles)", "Custom"];
        int choice = Choose("size", "World size", sizes, (int)rememberedPreset, "Cancel",
            "Choose a map scale or enter custom dimensions.");
        worldSize = choice >= 0 ? sizes[choice] : "";
        return choice == 3 ? new WorldSizeChoice.Custom() : new WorldSizeChoice.Preset(choice);
    }
    public CustomSizeResponse ChooseCustom(string widthDefault, string heightDefault)
    {
        var reply = Ask(new("custom-size", "Custom world size",
            "Use 20–250 tiles per row and rows, with 1,000–10,000 tiles in total. Invalid sizes return here.", [],
            Fields: [new("width", "Tiles per row", widthDefault), new("height", "Rows", heightDefault)],
            DisplayDescription: (retrySize ? "The previous size was outside the allowed range. Both fields have been reset. " : "")
                + "Choose 20–250 for each dimension and 1,000–10,000 tiles in total."));
        retrySize = reply.Choice >= 0;
        if (retrySize)
        {
            worldSize = $"{WorldSetupOperations.ParseDimension(reply.Fields["width"])} × {WorldSetupOperations.ParseDimension(reply.Fields["height"])}";
        }
        return new(reply.Choice < 0 ? CustomSizeStatus.Cancelled : CustomSizeStatus.Accepted, reply.Fields["width"], reply.Fields["height"]);
    }
    public WorldParameterChoice Parameter(WorldParameter parameter, short remembered)
    {
        string[] choices = parameter switch
        {
            WorldParameter.LandMass => ["Small", "Normal", "Large", "Random"],
            WorldParameter.LandForm => ["Archipelago", "Varied", "Continents", "Random"],
            WorldParameter.Climate => ["Arid", "Normal", "Wet", "Random"],
            WorldParameter.Temperature => ["Cool", "Temperate", "Warm", "Random"],
            WorldParameter.Age => ["Young", "Mature", "Old", "Random"],
            _ => throw new ArgumentOutOfRangeException(nameof(parameter))
        };
        string label = parameter switch
        { WorldParameter.LandMass => "Land mass", WorldParameter.LandForm => "Land form", _ => parameter.ToString() };
        int choice = Choose("parameter." + parameter, label, choices, remembered + 1, "Cancel", WorldSummary);
        if (choice >= 0)
        { terrain.Add($"{label} — {choices[choice]}"); }
        return choice == 3 ? new WorldParameterChoice.Random() : new WorldParameterChoice.Selected(choice);
    }
    public int ChooseDifficulty(Difficulty remembered) => Choose("difficulty", "Difficulty", ["Chieftain", "Warlord", "Prince", "King", "Emperor", "Deity"], (int)remembered, "Cancel", WorldSummary);
    public SetupNumericChoice ChooseOpponents(short remembered) => Numeric(Choose("opponents", "Opponents", ["6", "5", "4", "3", "2", "Random"], remembered, description: "Choose 2–6 rival civilizations, in addition to your own."), 5);
    public SetupNumericChoice ChooseBarbarians(short remembered) => Numeric(Choose("barbarians", "Barbarian activity", ["Villages only", "Roving bands", "Restless tribes", "Raging hordes", "Random"], remembered, description: "Random activity depends on the selected difficulty."), 4);
    public int ChooseRules(RuleSelection remembered) => Choose("rules", "Game rules", ["Standard", "Advanced"], (int)remembered, "Cancel");
    public SetupAdvancedResponse ChooseAdvanced(SetupAdvancedChoices defaults)
    {
        var reply = Ask(new("advanced", "Advanced rules", "", [], DisplayDescription: "Leave Bloodlust off to allow the space race.", Checks: [
            new("simplified", "Simplified combat", defaults.SimplifiedCombat), new("flat", "Flat world", defaults.FlatWorld),
            new("opponents", "Choose opponent civilizations", defaults.PickOpponents), new("accelerated", "Accelerated start", defaults.AcceleratedStartup),
            new("bloodlust", "Bloodlust (no spaceships)", defaults.Bloodlust), new("no-restart", "Do not restart eliminated civilizations", defaults.NoRestart)],
            CancelLabel: ""));
        return new(reply.Choice, new(reply.Checks["simplified"], reply.Checks["flat"], reply.Checks["opponents"],
            reply.Checks["accelerated"], reply.Checks["bloodlust"], reply.Checks["no-restart"]));
    }
    public int ChooseAcceleration(AccelerationYears years, short remembered) => Choose("acceleration", "Starting year",
        [$"{years.First} BC", $"{years.Second} BC", $"{years.Third} BC"], remembered);
    private int gender = -1;
    private int? portrait;
    private int? Portrait(int tribe) => gender is 0 or 1 && tribe is >= 0 and < 21 ? 21 * gender + tribe : null;
    public int ChooseGender(Gender remembered)
    {
        portrait = null;
        return gender = Choose("gender", "Leader", ["Male", "Female"], (int)remembered);
    }
    public SetupTribeChoice ChooseTribe(OwnedList<SetupTribeOption> options, short remembered)
    {
        var reply = Ask(new("tribe", "Civilization", "", options.Select(option => new SetupOption(option.Tribe, option.Plural, option.Leader, Portrait: Portrait(option.Tribe))).ToArray(), remembered,
            Checks: [new("custom", "Customize civilization names and titles", false)]));
        if (reply.Choice >= 0)
        { plural = options.Single(option => option.Tribe == reply.Choice).Plural; portrait = Portrait(reply.Choice); }
        return new(reply.Choice, reply.Checks["custom"]);
    }
    public SetupNameResponse ChooseNames(bool custom, SetupNames current)
    {
        var fields = new List<SetupField> { new("leader", "Leader name", current.Leader, 23) };
        if (custom)
        { fields.Add(new("plural", "Civilization name (plural)", current.Plural, 23)); fields.Add(new("adjective", "Civilization adjective", current.Adjective, 23)); }
        var reply = Ask(new("names", "Name your leader", "", [], DisplayDescription: custom ? "Edit names and government titles for your civilization." : plural, Fields: fields.ToArray(),
            Actions: custom ? [new(1, "Government titles…")] : []));
        var names = new SetupNames(reply.Fields["leader"], custom ? reply.Fields["plural"] : current.Plural,
            custom ? reply.Fields["adjective"] : current.Adjective);
        if (reply.Choice >= 0)
        { leader = names.Leader; if (custom) { plural = names.Plural; if (roster.Count > 0) { roster[^1] = plural; } } }
        return new(reply.Choice < 0 ? SetupNameAction.Cancel : reply.Choice == 1 ? SetupNameAction.Titles : SetupNameAction.Accept, names);
    }
    public SetupTitleResponse ChooseTitles(GovernmentTitles current)
    {
        string[] governments = ["Anarchy", "Despotism", "Monarchy", "Communism", "Fundamentalism", "Republic", "Democracy"];
        var reply = Ask(new("titles", "Government titles", "", [], Fields: current.Values.Select((value, i) => new SetupField(i.ToString(), governments[i], value, 23)).ToArray(), CancelLabel: "Cancel edits"));
        return new(reply.Choice < 0 ? SetupTitleStatus.Cancel : SetupTitleStatus.Accept, new(Enumerable.Range(0, 7).Select(i => reply.Fields[i.ToString()])));
    }
    public void ChoosePortrait(CivilizationSlot civilization) { } // The selected tribe/gender supplies the portrait.
    public int ChooseCityStyle(short tribeStyle, short currentOverride)
    {
        opponents.Clear();
        style = Choose("style", "City style", ["Style 1", "Style 2", "Style 3", "Style 4"], tribeStyle,
            description: $"{leader} of the {plural}");
        return style;
    }
    public SetupNumericChoice ChooseOpponentTribe(CivilizationSlot civilization, OwnedList<SetupTribeOption> options)
    {
        int slot = civilization.Value;
        string previous = overrides.TryGetValue(slot, out var retained)
            ? $"Random keeps your previous choice of {retained} for this slot."
            : "Choose a civilization for this color, or let the game decide.";
        string summary = string.Join("  ·  ", opponents);
        var reply = Ask(new("opponent." + slot, "Choose opponent civilization", "",
            [new(-2, "Random"), .. options.Select(option => new SetupOption(option.Tribe, option.Plural))], -2,
            DisplayTitle: $"Rival civilization  ·  Slot {slot}",
            DisplayDescription: opponents.Count == 0 ? previous : summary + "\n" + previous));
        if (reply.Choice >= 0)
        { overrides[slot] = options.Single(option => option.Tribe == reply.Choice).Plural; }
        if (reply.Choice != -1)
        { opponents.Add($"{slot}. {overrides.GetValueOrDefault(slot, "Random")}"); }
        return Numeric(reply.Choice, -2);
    }
    public void Introduce(CivilizationSlot civilization, string advances) => Ask(new("introduction", $"{leader} of the {plural}",
        advances.Length == 0 ? "Your civilization is ready." : "Starting knowledge: " + advances.TrimEnd(',', ' '), [], CancelLabel: "",
        CityStyle: style >= 0 ? style : null, Portrait: portrait));

    public SetupMultiplayerResponse ChooseMultiplayer(SetupMultiplayerChoices defaults, bool simultaneousAvailable)
    {
        var reply = Ask(new("hotseat-options", "Hotseat options", "", [], Checks: [
            new("open", "Allow joining", defaults.OpenGame), new("kill", "Remove a civilization when its player retires", defaults.KillOnRetirement),
            new("starts", "Share human starting knowledge", defaults.ShowHumanStarts),
            new("chat", "Chat from start", defaults.ChatFromStart, false),
            new("production", "Double production", defaults.DoubleProduction), new("movement", "Double movement", defaults.DoubleMovement),
            new("simultaneous", "Simultaneous movement", defaults.Simultaneous, simultaneousAvailable)]));
        return new(reply.Choice, new(reply.Checks["open"], reply.Checks["kill"], reply.Checks["starts"], reply.Checks["chat"],
            reply.Checks["production"], reply.Checks["movement"], reply.Checks["simultaneous"]));
    }
    internal NewWorldChoice? HotseatWorld(bool hasMap, short remembered)
    {
        var options = new List<SetupOption> { new(0, "New random world"), new(1, "Customize a new world") };
        if (hasMap)
        { options.Add(new(2, "Use the selected map")); }
        int choice = Ask(new("hotseat-world", "Hotseat world", "Choose another world setup or cancel.", options.ToArray(), remembered, CancelLabel: "Cancel")).Choice;
        return choice < 0 ? null : choice == 2 ? NewWorldChoice.Premade : choice == 1 ? NewWorldChoice.Customize : NewWorldChoice.Random;
    }
    public int ChooseTimer(short remembered) => Choose("hotseat-timer", "Turn time limit",
        ["No limit", "30 seconds", "1 minute", "2 minutes", "3 minutes", "5 minutes", "Custom"], remembered);
    public SetupTimerTextResponse ChooseCustomTimer(string rememberedText)
    {
        var reply = Ask(new("hotseat-custom-timer", "Custom turn time", "Enter 10–3600 seconds.", [],
            Fields: [new("seconds", "Seconds", rememberedText)]));
        return new(reply.Choice, reply.Fields["seconds"]);
    }
    public int ChoosePlayerCount(OwnedList<SetupPlayerCountOption> options, short remembered) =>
        Ask(new("hotseat-count", "Human players", "Each player takes a turn on this computer.",
            options.Where(o => o.Enabled).Select(o => new SetupOption(o.Choice, o.Players.ToString())).ToArray(), remembered)).Choice;
    public bool CustomNamesRequested { get; private set; }
    public int? ChooseTribe(int player, OwnedList<SetupAvailableTribe> options, int selected)
    {
        if (player < roster.Count)
        {
            roster.RemoveRange(player, roster.Count - player);
        }

        string seats = string.Join("   ·   ", roster.Select((name, index) => $"{index + 1}. {name}"));
        var reply = Ask(new("hotseat-tribe", "Civilization for player " + (player + 1),
            "Claimed colors are unavailable.",
            options.Where(o => o.Enabled).Select(o => new SetupOption(o.Tribe, o.Plural, o.Leader, Portrait: Portrait(o.Tribe))).ToArray(), selected,
            DisplayDescription: seats.Length == 0 ? null : "Players so far   " + seats,
            Checks: [new("custom", "Customize civilization names and titles", false)]));
        CustomNamesRequested = reply.Checks["custom"];
        if (reply.Choice >= 0)
        { plural = options.Single(o => o.Tribe == reply.Choice).Plural; portrait = Portrait(reply.Choice); roster.Add(plural); }
        return reply.Choice;
    }
    public SetupPasswordResponse CheckPassword(CivilizationSlot civilization, string player, bool incorrect)
    {
        var reply = Ask(new("hotseat-password", "Password for " + player, incorrect ? "Incorrect password. Try again." : "", [],
            Fields: [new("password", "Password", "", 31, Secret: true)], CancelLabel: "Cancel"));
        return new(reply.Choice >= 0, reply.Fields["password"]);
    }
    public int ChooseOpponentTribe(CivilizationSlot civilization, int opponent, OwnedList<SetupTribeOption> options) =>
        Ask(new("hotseat-opponent." + opponent, "Choose opponent civilization", "", [new(21, "Random"),
            .. options.Select(o => new SetupOption(o.Tribe, o.Plural))], 21)).Choice;
}
