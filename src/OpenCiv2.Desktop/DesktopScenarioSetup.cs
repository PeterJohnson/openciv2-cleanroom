using System.Globalization;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

/// <summary>S01 desktop questions on the candidate worker lane, using owned UI values.
/// Associated classic text retains P04 substitutions; the existing setup screen owns cancellation.</summary>
internal sealed class DesktopScenarioSetup(string initialPath, Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation, ScenarioBriefingContent? native = null)
{
    private SessionRuntime runtime = null!;
    private Func<ClassicReader> reader = null!;
    private ClassicDialogContent? briefing;
    public OpenCiv2.Formats.Graphics.MapArtSelection? Artwork { get; set; }
    public string? ContentSummary { get; set; }
    private bool firstFile = true;
    private string selectedPath = initialPath;
    public void Bind(SessionRuntime candidate, Func<ClassicReader> source) { runtime = candidate; reader = source; }
    private SetupReply Ask(SetupPrompt prompt)
    {
        cancellation.ThrowIfCancellationRequested();
        return ask(prompt with { ContentSummary = prompt.Id == "scenario-briefing" ? ContentSummary : null, Artwork = prompt.Id == "scenario-file" ? null : Artwork }).WaitAsync(cancellation).GetAwaiter().GetResult();
    }
    public bool RetryNative() => Ask(new("native-retry", "Start this scenario again?", native!.ScenarioId,
        [], CancelLabel: "Cancel scenario", AcceptLabel: "Restart setup")).Choice >= 0;
    public string? ChooseFile()
    {
        if (firstFile)
        {
            firstFile = false;
        }
        else
        {
            var reply = Ask(new("scenario-file", "Choose a scenario", "Select the scenario file to load.", [],
                Fields: [new("scenario-path", "Scenario file", selectedPath)], CancelLabel: "Cancel scenario"));
            if (reply.Choice < 0)
            {
                return null;
            }

            selectedPath = Path.GetFullPath(reply.Fields["scenario-path"]);
        }
        return ClassicStorage.ClassicPath(selectedPath);
    }
    public ScenarioLoadReply LoadDecision(Interaction interaction)
    {
        var spec = interaction.Spec;
        var options = spec.Choices.Select(value => new SetupOption(value,
            spec.Options.FirstOrDefault(o => o.Value == value) is { } option
                ? option.Label + (option.Detail.Length == 0 ? "" : " — " + option.Detail)
                : value.ToString(CultureInfo.InvariantCulture))).ToArray();
        var reply = Ask(new("scenario-load-decision", "Scenario loading", spec.Prompt, options,
            spec.DefaultChoice ?? spec.TextInput?.SubmitChoice ?? spec.Choices[0],
            Fields: spec.TextInput is { } text ? [new("reply", text.Label, text.InitialText, text.MaximumLength)] : null,
            CancelLabel: "", PowerHistory: spec.PowerHistory, CityReport: spec.CityReport));
        return new(reply.Choice, spec.TextInput is null ? null : reply.Fields["reply"]);
    }
    public SetupPasswordResponse LoadAccess(HotseatPrivateAccess access)
    {
        var reply = Ask(new("scenario-access", "Private scenario message for " + access.Leader,
            access.IncorrectPassword ? "Incorrect password. Try again." : "Continue when this player is ready.", [],
            Fields: access.PasswordRequired ? [new("password", "Password", "", 31, Secret: true)] : null,
            CancelLabel: "Cancel scenario"));
        return new(reply.Choice >= 0, access.PasswordRequired ? reply.Fields["password"] : null);
    }
    public ScenarioPlayerSetupServices Services => new(FormatCalendar, LoadBriefing, ShowBriefing,
        options => Ask(new("scenario-civilization", "Choose your civilization", "Select a civilization from the loaded scenario.",
            options.Select(o => new SetupOption(o.Civilization, o.Plural + " — " + o.Leader)).ToArray(),
            CancelLabel: "Choose another file")).Choice,
        current => Ask(new("scenario-difficulty", "Difficulty", "", Choices("Chieftain", "Warlord", "Prince", "King", "Emperor", "Deity"),
            (int)current, CancelLabel: "Choose another file")).Choice,
        current => Ask(new("scenario-gender", "Leader", "Choose the leader's gender.", Choices("Male", "Female"),
            (int)current, CancelLabel: "Difficulty")).Choice,
        name =>
        {
            var reply = Ask(new("scenario-leader", "Leader name", "", [], Fields: [new("leader", "Name", name, 23)], CancelLabel: "Difficulty"));
            return new(reply.Choice >= 0, reply.Fields["leader"]);
        });

    public ScenarioLocalPreparationServices LocalPreparation(ISetupTimerInteraction timer) => new(
        new(FormatCalendar, LoadBriefing, ShowBriefing), Services.ChooseDifficulty, (defaults, _) =>
        {
            var reply = Ask(new("scenario-options", "Scenario options", "", [], Checks: [
                new("open", "Allow joining", defaults.OpenGame), new("kill", "Remove a civilization when its player retires", defaults.KillOnRetirement),
                new("starts", "Share human starting knowledge", defaults.ShowHumanStarts), new("chat", "Chat from start", defaults.ChatFromStart),
                new("production", "Double production", defaults.DoubleProduction), new("movement", "Double movement", defaults.DoubleMovement)],
                CancelLabel: "Difficulty"));
            return new(reply.Choice, new(reply.Checks["open"], reply.Checks["kill"], reply.Checks["starts"], reply.Checks["chat"],
                reply.Checks["production"], reply.Checks["movement"]));
        }, timer, () => false);

    public ScenarioLocalHumanServices LocalHumans => new((player, choices, first) =>
    {
        var available = choices.Where(c => c.Enabled).ToArray();
        static SetupOption Side(ScenarioLocalCivilizationOption c) => new(c.Civilization,
            $"{c.Plural} — {c.Leader} · {c.Cities} cities, {c.Military} military units",
            DisplayLabel: $"{c.Plural} — {c.Leader} · Cities {c.Cities} · Military {c.Military}");
        var claimed = choices.Where(c => !c.Enabled).Select(Side).ToArray();
        return Ask(new("scenario-human", "Civilization for player " + (player + 1),
            available.Length == 0 ? "All available civilizations have been selected. Choose another scenario or cancel setup."
                : "Previously selected civilizations are unavailable.",
            available.Select(Side).ToArray(),
            first ?? -1, CancelLabel: "Choose another scenario", AcceptEnabled: available.Length != 0, Claimed: claimed)).Choice;
    }, (player, name) =>
    {
        var reply = Ask(new("scenario-human-name", "Name for player " + (player + 1), "", [],
            Fields: [new("leader", "Leader name", name, 23)], CancelLabel: "Civilization"));
        return new(reply.Choice >= 0, reply.Fields["leader"]);
    }, (player, gender) => Ask(new("scenario-human-gender", "Leader for player " + (player + 1),
        "Choose the leader's gender.", Choices("Male", "Female"), (int)gender, CancelLabel: "Civilization")).Choice);

    private static SetupOption[] Choices(params string[] labels) => labels.Select((label, i) => new SetupOption(i, label)).ToArray();
    private string FormatCalendar(int year)
    {
        var world = runtime.World;
        if (native is not null)
        { return native.FormatCalendar(year, world.Globals.Status.Scenario && world.Scenario.YearIncrement < 0); }
        var labels = runtime.Process.Rules.Labels;
        if (world.Globals.Status.Scenario && world.Scenario.YearIncrement < 0)
        {
            int month = Math.Abs(year % 12);
            return labels.Label(year > 0 ? 420 + month : 431 - month) + " " + Math.Abs(year / 12).ToString(CultureInfo.InvariantCulture);
        }
        return (year < 0 ? unchecked(-year) : year).ToString(CultureInfo.InvariantCulture) + " " + labels.Label(year < 0 ? 0 : 1);
    }
    private static TextParameters Parameters(ScenarioBriefingArguments arguments)
    {
        var parameters = new TextParameters();
        parameters.Strings[0] = arguments.Name;
        parameters.Numbers[0] = arguments.TechnologyParadigm;
        parameters.Strings[1] = arguments.Start;
        parameters.Strings[2] = arguments.End;
        return parameters;
    }
    private bool LoadBriefing(string path, ScenarioBriefingArguments arguments)
    {
        if (native is not null)
        { return native.Authored; }
        using var source = reader();
        briefing = new ClassicDialogResource(source).Read(path, "SCENARIO", Parameters(arguments));
        return briefing is not null;
    }
    private static string Flow(string line) => line.StartsWith("^^", StringComparison.Ordinal) ? line[2..]
        : line.StartsWith('^') ? line[1..] : line;
    private int ShowBriefing(ScenarioBriefing model)
    {
        string name = native?.ScenarioId ?? model.Arguments.Name;
        string briefingSource = native is null ? Path.GetFileName(selectedPath) : $"Briefing from {native.DocumentsSource.Owner.Id}";
        string summary = $"{briefingSource}  ·  {name}  ·  Technology cost {model.Arguments.TechnologyParadigm}/10";
        string dates = $"{model.Arguments.Start} – {model.Arguments.End}";
        if (native is not null)
        {
            var rendered = native.Render(native.ScenarioId, model.Arguments.TechnologyParadigm, model.Arguments.Start, model.Arguments.End);
            string nativeDescription = rendered.Body;
            if (model.UnitType is { } nativeType)
            { nativeDescription += "\n" + RuleText.Display(runtime.Process.Rules.Definitions.Units[nativeType].Identity.Name); }
            return Ask(new("scenario-briefing", rendered.Title.Length == 0 ? "Begin scenario" : rendered.Title, nativeDescription,
                rendered.Choices.Select(c => new SetupOption(c.Id == "continue" ? 0 : -1, c.Label)).ToArray(),
                rendered.DefaultChoice == "reselect" ? -1 : 0, CancelLabel: "Choose another scenario",
                BriefingUnit: model.UnitType, Dates: dates, ScenarioSummary: summary)).Choice;
        }
        if (!model.Authored)
        {
            using var source = reader();
            briefing = new ClassicDialogResource(source).Read("GAME", "SCENARIOLOADED", Parameters(model.Arguments));
        }
        string description = briefing is null
            ? $"{model.Arguments.Name}\nTechnology cost: {model.Arguments.TechnologyParadigm}/10 of the normal rate.\n{model.Arguments.Start} to {model.Arguments.End}"
            : string.Join('\n', briefing.Text.Select(Flow));
        if (model.UnitType is { } type)
        { description += "\n" + RuleText.Display(runtime.Process.Rules.Definitions.Units[type].Identity.Name); }
        var reply = Ask(new("scenario-briefing", briefing?.Title ?? "Begin scenario", description,
            briefing is { Checkboxes: false } ? briefing.Options.Select(o => new SetupOption(o.Value, o.Text)).ToArray() : [], briefing?.Choice ?? 0,
            Checks: briefing is { Checkboxes: true } ? briefing.Options.Select(o => new SetupCheck("briefing-choice-" + o.Value,
                o.Text, (briefing.Choice & (1 << (o.Value % 32))) != 0)).ToArray() : null,
            CancelLabel: "Choose another file", Actions: briefing?.Buttons.Skip(1).Select((caption, i) => new SetupOption(1000 + i, caption)).ToArray(),
            AcceptLabel: briefing?.Buttons.FirstOrDefault() ?? "Continue", BriefingUnit: model.UnitType, Dates: dates, ScenarioSummary: summary));
        return reply.Choice;
    }
}
