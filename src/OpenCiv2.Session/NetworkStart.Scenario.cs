using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed record NetworkScenarioContent(LoadedContent Content, string SelectedPath, string Extension,
    Func<Formats.Classic.TextReader>? Reader);

public sealed partial class NetworkStart
{
    public Func<NetworkGamePath, NetworkScenarioContent?>? ScenarioContent { get; init; }

    // N01 §6. Only the local resolver may choose resources. No guest SCN
    // load, alternative selection, event parsing or ScenarioLoaded execution.
    private bool PrepareScenario(NetworkGamePath path)
    {
        try
        {
            if (ScenarioContent?.Invoke(path) is not { } local)
            {
                FailChoice($"Scenario data unavailable for {path.Subdirectory}.");
                return false;
            }
            var rules = runtime.Process.Rules;
            var input = local.Content.Rules;
            local.Content.Labels?.Install(rules.Labels);
            new RuleInstaller(input, rules).Load(false);
            RuleCompatibility.InstallUnitFlags(rules.Definitions, input);
            image.Rules = new(rules, input);
            var world = runtime.World;
            if (path.Kind == 2 || world.Globals.Status.Scenario)
            {
                GameInstallation.RestoreScenarioLeaders(world, rules, true);
                // Preserve the lobby's live bindings until the host publishes section 7.
                var labels = new RuleState();
                var installer = new RuleInstaller(input, labels);
                installer.Governments();
                installer.Leaders(true);
                image.ScenarioLeaders = labels.Leaders;
                ReadBriefing(local.SelectedPath, local.Extension, local.Reader);
                world.Globals.GameOptions.Tutorial = false;
            }
            return true;
        }
        catch (Exception error) when (error is ArgumentException or InvalidDataException or IOException or
            TextException or RuleLoadException or UnauthorizedAccessException)
        {
            FailChoice($"Cannot prepare scenario {path.Subdirectory}. {error.Message}");
            return false;
        }
    }

    public bool ScenarioSetup => lobby.GamePath.Kind == 2 && Restored;
    public string? Briefing { get; private set; }

    // S01 §§3,6. The host alone selects the alternative and installs events.
    // The guest receives the resulting world. Never open an incoming filename.
    public void LoadScenario(string path, ClassicFileState files, CoreLoadServices services,
        Func<string, string, OwnedList<string>> alternatives, Func<Formats.Classic.TextReader> reader,
        Func<SinglePlayerGameplayContent> gameplayContent)
    {
        if (!host || Phase != 0 || lobby.Count != 1 || runtime.Active || Restored)
        { throw new InvalidOperationException("Choose a scenario before admitting players."); }
        var world = runtime.World;
        var rules = runtime.Process.Rules;
        OwnedList<EventInput>? LoadEvents()
        {
            using var source = reader();
            return new ClassicEventParser(source, civ => CivilizationText.Plural(world, rules, civ),
                unit => Core.Rules.RuleText.Display(rules.Definitions.Units[unit].Identity.Name),
                (a, b) => TextCase.Ascii.Equal(ClassicText.EncodeWindows1252(a), ClassicText.EncodeWindows1252(b)))
                .ReadCatalog() ?? throw new InvalidDataException("Invalid scenario events.");
        }
        // No connection owns a civilization yet. The first full image includes
        // the results of these host actions, including consumed event flags.
        var notices = new List<string>();
        bool suppressWonders = false;
        ClassicLoadDialog.RetainedChildren Children()
        {
            world.Multiplayer.NetworkHost = true;
            world.FlushTileBatch = () => { };
            var presentation = new SinglePlayerGameplayPresentation(runtime.NetworkContext,
                () => world.Multiplayer.LocalHuman, _ => 197, _ => throw new InvalidOperationException(),
                () => suppressWonders = true);
            var gameplay = new SinglePlayerGameplay(world, runtime.Process, random, gameplayContent(), presentation.Effects, "network/scenario");
            var life = gameplay.Lifecycle;
            return new(life.Triggers, new(world, gameplay.Stacks, life.Elimination, life.Incidents));
        }
        var dialog = new ClassicLoadDialogState();
        runtime.BeginClientSession(random, new(0, "network/scenario"));
        try
        {
            using var load = ClassicLoadDialog.Begin(runtime, files, dialog, path, true,
                new(services, TextCase.Ascii.UppercasePath, _ => { }, alternatives, LoadEvents, null!,
                    () => { }, () => { }, _ => { }, _ => { }, null!),
                new(1_000_000, 64), "network/scenario", Children);
            ResearchReply? answer = null;
            while (!load.Completed)
            {
                var decision = load.Resume(answer);
                answer = null;
                if (decision is ScenarioText text)
                {
                    notices.AddRange(text.Lines);
                    answer = new(0);
                }
                else if (decision != null)
                { throw new InvalidDataException("This scenario requires a private decision before player assignment."); }
            }
            if (load.Result != CoreLoadStatus.Success || !world.Globals.Status.Scenario ||
                world.Globals.CivsAlive.With(0, false).Count < 2 || world.Multiplayer.LocalHuman is < 1 or > 7)
            { throw new InvalidDataException("Choose a classic scenario with two surviving civilizations and a starting player."); }
        }
        catch (TextException error)
        { throw new InvalidDataException("Cannot read scenario events.", error); }
        finally
        {
            world.FlushTileBatch = null;
            runtime.EndClientSession();
        }

        world.Globals.HumanPlayers = default;
        ReadBriefing(dialog.ChosenPath!, files.Text.Extension, reader);
        if (notices.Count != 0)
        { Briefing = string.Join("\n", notices) + "\n" + Briefing; }
        if (suppressWonders)
        { world.Globals.GameOptions.WonderMovies = false; }
        AcceptLoaded(files, 2);
    }

    private void ReadBriefing(string path, string extension, Func<Formats.Classic.TextReader>? reader)
    {
        var world = runtime.World;
        var rules = runtime.Process.Rules;
        string? narrative = null;
        bool LoadBriefing(string resource, ScenarioBriefingArguments arguments)
        {
            if (reader == null)
            { return false; }
            using var source = reader();
            var parameters = new TextParameters();
            parameters.Strings[0] = arguments.Name;
            parameters.Numbers[0] = arguments.TechnologyParadigm;
            parameters.Strings[1] = arguments.Start;
            parameters.Strings[2] = arguments.End;
            ClassicDialogContent? briefing;
            try
            { briefing = new ClassicDialogResource(source).Read(resource, "SCENARIO", parameters); }
            catch (TextException error)
            { throw new InvalidDataException("Cannot read scenario briefing.", error); }
            if (briefing == null)
            { return false; }
            narrative = string.Join('\n', briefing.Text.Select(line => line.TrimStart('^')));
            return true;
        }
        ScenarioBriefingSetup.Show(runtime, path, extension, GameplayContent.Builtin.Values.Calendar,
            new(year => CalendarText.Format(year, world.Scenario.YearIncrement < 0, rules.Labels) ?? year.ToString(),
                LoadBriefing, model =>
                {
                    var info = model.Arguments;
                    Briefing = $"{info.Name} · {info.Start} – {info.End} · Technology cost {info.TechnologyParadigm}/10\n{narrative}".Trim();
                    return 0;
                }));
    }

    private void AcceptLoaded(ClassicFileState files, short kind)
    {
        var world = runtime.World;
        var pathInfo = new NetworkGamePath(kind, files.LoadedFilename, files.RememberedSubdirectory);
        _ = pathInfo.Packet();
        lobby.GamePath = pathInfo;
        NetworkEvents.Capture(world.Events, events);
        world.Globals.Multiplayer = GameMode.Tcp;
        world.Globals.HumanPlayers = default;
        world.Multiplayer.Saved.ClaimedHumans = 0;
        world.Multiplayer.NetworkHost = true;
        image = new(world.Map.Geometry, true) { Rules = image.Rules };
        image.CaptureJoin(runtime, events);
        if (image.JoinPackets().Length == 0)
        { throw new InvalidDataException("The scenario event pool exceeds the classic transport limits."); }
        Restored = true;
    }
}
