using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

/// <summary>F05 choices on the candidate's serialized worker lane. UI questions carry
/// owned values; neither the UI nor another game can access this candidate.</summary>
internal sealed class GeneratedGameSetup(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation, Func<uint>? patternSeed = null)
    : IWorldSizeInteraction, IPlayerSetupInteraction
{
    private string plural = "", leader = "";
    private SetupReply Ask(SetupPrompt question)
    {
        cancellation.ThrowIfCancellationRequested();
        return ask(question).WaitAsync(cancellation).GetAwaiter().GetResult();
    }
    private int Choose(string id, string title, string[] choices, int selected = 0, string cancel = "Back") =>
        Ask(new(id, title, "", choices.Select((label, i) => new SetupOption(i, label)).ToArray(), selected, CancelLabel: cancel)).Choice;
    private static SetupNumericChoice Numeric(int choice, int random) => choice == random
        ? new SetupNumericChoice.Random() : new SetupNumericChoice.Selected(choice);

    public PremadeWorldChoices MapChoices => new(
        () => Choose("map-pattern", "Special-resource pattern", ["Generate a new pattern", "Keep the map's pattern"], 1, ""),
        () => Choose("map-starts", "Civilization starting locations", ["Choose new locations", "Use the map's starting locations"], 1, ""),
        () => patternSeed is null ? unchecked((uint)Environment.TickCount) : patternSeed());

    public WorldSizeChoice ChoosePreset(WorldSize rememberedPreset)
    {
        int choice = Choose("size", "World size", ["Small (2,000 tiles)", "Normal (4,000 tiles)", "Large (9,000 tiles)", "Custom"], (int)rememberedPreset, "Cancel");
        return choice == 3 ? new WorldSizeChoice.Custom() : new WorldSizeChoice.Preset(choice);
    }
    public CustomSizeResponse ChooseCustom(string widthDefault, string heightDefault)
    {
        var reply = Ask(new("custom-size", "Custom world size", "Use 20–250 tiles per row and rows, with 1,000–10,000 tiles in total. Invalid sizes return here.", [],
            Fields: [new("width", "Tiles per row", widthDefault), new("height", "Rows", heightDefault)]));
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
        int choice = Choose("parameter." + parameter, parameter switch
        { WorldParameter.LandMass => "Land mass", WorldParameter.LandForm => "Land form", _ => parameter.ToString() }, choices, remembered + 1, "Cancel");
        return choice == 3 ? new WorldParameterChoice.Random() : new WorldParameterChoice.Selected(choice);
    }
    public int ChooseDifficulty(Difficulty remembered) => Choose("difficulty", "Difficulty", ["Chieftain", "Warlord", "Prince", "King", "Emperor", "Deity"], (int)remembered, "Cancel");
    public SetupNumericChoice ChooseOpponents(short remembered) => Numeric(Choose("opponents", "Opponents", ["6", "5", "4", "3", "2", "Random"], remembered), 5);
    public SetupNumericChoice ChooseBarbarians(short remembered) => Numeric(Choose("barbarians", "Barbarian activity", ["Villages only", "Roving bands", "Restless tribes", "Raging hordes", "Random"], remembered), 4);
    public int ChooseRules(RuleSelection remembered) => Choose("rules", "Game rules", ["Standard", "Advanced"], (int)remembered, "Cancel");
    public SetupAdvancedResponse ChooseAdvanced(SetupAdvancedChoices defaults)
    {
        var reply = Ask(new("advanced", "Advanced rules", "", [], Checks: [
            new("simplified", "Simplified combat", defaults.SimplifiedCombat), new("flat", "Flat world", defaults.FlatWorld),
            new("opponents", "Choose opponent civilizations", defaults.PickOpponents), new("accelerated", "Accelerated start", defaults.AcceleratedStartup),
            new("bloodlust", "Bloodlust (no spaceships)", defaults.Bloodlust), new("no-restart", "Do not restart eliminated civilizations", defaults.NoRestart)],
            CancelLabel: ""));
        return new(reply.Choice, new(reply.Checks["simplified"], reply.Checks["flat"], reply.Checks["opponents"],
            reply.Checks["accelerated"], reply.Checks["bloodlust"], reply.Checks["no-restart"]));
    }
    public int ChooseAcceleration(AccelerationYears years, short remembered) => Choose("acceleration", "Starting year",
        [$"{years.First} BC", $"{years.Second} BC", $"{years.Third} BC"], remembered);
    public int ChooseGender(Gender remembered) => Choose("gender", "Leader", ["Male", "Female"], (int)remembered);
    public SetupTribeChoice ChooseTribe(OwnedList<SetupTribeOption> options, short remembered)
    {
        var reply = Ask(new("tribe", "Civilization", "", options.Select(option => new SetupOption(option.Tribe, option.Plural)).ToArray(), remembered,
            Checks: [new("custom", "Customize civilization names and titles", false)]));
        if (reply.Choice >= 0)
        { plural = options.Single(option => option.Tribe == reply.Choice).Plural; }
        return new(reply.Choice, reply.Checks["custom"]);
    }
    public SetupNameResponse ChooseNames(bool custom, SetupNames current)
    {
        var fields = new List<SetupField> { new("leader", "Leader name", current.Leader, 23) };
        if (custom)
        { fields.Add(new("plural", "Civilization name (plural)", current.Plural, 23)); fields.Add(new("adjective", "Civilization adjective", current.Adjective, 23)); }
        var reply = Ask(new("names", "Name your leader", "", [], Fields: fields.ToArray(),
            Actions: custom ? [new(1, "Government titles…")] : []));
        var names = new SetupNames(reply.Fields["leader"], custom ? reply.Fields["plural"] : current.Plural,
            custom ? reply.Fields["adjective"] : current.Adjective);
        if (reply.Choice >= 0)
        { leader = names.Leader; if (custom) { plural = names.Plural; } }
        return new(reply.Choice < 0 ? SetupNameAction.Cancel : reply.Choice == 1 ? SetupNameAction.Titles : SetupNameAction.Accept, names);
    }
    public SetupTitleResponse ChooseTitles(GovernmentTitles current)
    {
        string[] governments = ["Anarchy", "Despotism", "Monarchy", "Communism", "Fundamentalism", "Republic", "Democracy"];
        var reply = Ask(new("titles", "Government titles", "", [], Fields: current.Values.Select((value, i) => new SetupField(i.ToString(), governments[i], value, 23)).ToArray(), CancelLabel: "Cancel edits"));
        return new(reply.Choice < 0 ? SetupTitleStatus.Cancel : SetupTitleStatus.Accept, new(Enumerable.Range(0, 7).Select(i => reply.Fields[i.ToString()])));
    }
    public void ChoosePortrait(CivilizationSlot civilization) { } // The selected tribe/gender supplies the portrait.
    public int ChooseCityStyle(short tribeStyle, short currentOverride) => Choose("style", "City style", ["Style 1", "Style 2", "Style 3", "Style 4"], tribeStyle);
    public SetupNumericChoice ChooseOpponentTribe(CivilizationSlot civilization, OwnedList<SetupTribeOption> options)
    {
        var reply = Ask(new("opponent." + civilization.Value, "Choose opponent civilization", "", [new(-2, "Random"), .. options.Select(option => new SetupOption(option.Tribe, option.Plural))], -2));
        return Numeric(reply.Choice, -2);
    }
    public void Introduce(CivilizationSlot civilization, string advances) => Ask(new("introduction", $"{leader} of the {plural}",
        advances.Length == 0 ? "Your civilization is ready." : "Starting knowledge: " + advances.TrimEnd(',', ' '), [], CancelLabel: ""));
}
