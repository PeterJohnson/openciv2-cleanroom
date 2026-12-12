using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.App.Map;
using OpenCiv2.Base;
using OpenCiv2.Console;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

/// <summary>General desktop controller over an owned player binding. Commands and private
/// replies use SessionPanel; rendering consumes observations and explicitly prepared reports.</summary>
internal sealed partial class SinglePlayerView : UserControl
{
    private IDesktopAutomation? automation;
    private readonly StackPanel automationBar = new() { Orientation = Orientation.Horizontal, Spacing = 6, IsVisible = false };
    private readonly TextBlock automationStatus = new() { MaxWidth = 650, MaxLines = 2, TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel scenarioAutomationBar = new() { Orientation = Orientation.Horizontal, Spacing = 6, IsVisible = false };
    private readonly TextBlock scenarioAutomationStatus = new() { MaxWidth = 650, MaxLines = 2, TextWrapping = TextWrapping.Wrap };
    private readonly IDesktopGame owner;
    private readonly MusicControls? music;
    private IPlayerClient? boundPlayer;
    private MapObservation? editorMap;
    private readonly SinglePlayerDesktopPresentation presentation;
    private readonly SessionPanel panel = new(observeMap: true);
    private readonly MapControl map;
    private readonly WrapPanel mapTools;
    private readonly MapArtSelection? baselineArt;
    private ClassicAssetArchive? appliedGraphics;
    private MapArtSelection? selectedArt;
    private readonly RuleIconSource icons;
    private readonly InteractionDialogView dialog;
    private readonly HotseatGate? hotseatGate;
    private readonly WorldEditorView? editor;
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock selection = new() { TextWrapping = TextWrapping.Wrap };
    private TerrainWorkChoices? terrainWork;
    private CityProductionChoices? productionChoices;
    private readonly TextBlock message = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock notices = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock help = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBox input = new() { PlaceholderText = "Enter a game command", IsUndoEnabled = false };
    private readonly List<string> commandHistory = [];
    private int historyIndex;
    private string unfinishedCommand = "";
    private readonly ComboBox commands = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox units = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly StackPanel finder = new() { IsVisible = false, Spacing = 4 };
    private readonly ComboBox knownCities = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private CityLocation[] locations = [];
    private ulong finderRevision;
    private readonly ComboBox cities = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CityReportView cityReport = new();
    private readonly CityManagementView cityManagement;
    private readonly EncyclopediaView encyclopedia;
    private ulong? encyclopediaRevision;
    private ClientIdentity? encyclopediaObserver;
    private DialogIdentity? encyclopediaInteraction;
    private EncyclopediaSubject? encyclopediaSubject;
    private CommandId? focusCommand;
    private bool cityOpen { get => presentation.CityOpen; set => presentation.CityOpen = value; }
    private bool cityDirty { get => presentation.CityDirty; set => presentation.CityDirty = value; }
    private CommandId? displayedHookFailure;
    private readonly WrapPanel movement = new();
    private readonly WrapPanel orders = new();
    private readonly WrapPanel production = new();
    private readonly StackPanel actions = new() { Spacing = 8 };
    private readonly Button save;
    private readonly Control main;
    private UnitTarget? unit { get => presentation.SelectedUnit; set => presentation.SelectedUnit = value; }
    private ulong? revision;
    private bool updating;
    private bool exportingWorld;
    private bool pauseForControl;
    private bool suppressDialogMovies;
    private readonly Func<Task<string?>>? chooseScenarioPath;
    private readonly Func<string, CoreSaveStatus>? exportScenario;
    private readonly Func<Task<string?>>? chooseMapPath;
    private readonly Func<string, CoreSaveStatus>? exportMap;
    private readonly Func<Task<string?>>? choosePackagePath;
    private readonly IScenarioPackageWorkspace? packageWorkspace;
    private bool positioned;
    private string feedback = "";
    private readonly Dictionary<string, Control> controls = [];

    public SinglePlayerView(IDesktopGame owner, SinglePlayerDesktopPresentation presentation,
        MapPainter painter, bool pinnedFonts, Action? newGame = null, Action? cancelLoad = null,
        Func<Task<string?>>? chooseScenarioPath = null, Func<string, CoreSaveStatus>? exportScenario = null,
        IScenarioModeEditor? scenarioMode = null, IEventWorldEditor? eventEditor = null, IAdvanceRuleEditor? ruleEditor = null,
        IImprovementRuleEditor? improvementEditor = null, IUnitRuleEditor? unitRuleEditor = null, ITerrainRuleEditor? terrainRuleEditor = null, ITribeRuleEditor? tribeRuleEditor = null, ICosmicRuleEditor? cosmicRuleEditor = null,
        MapArtSelection? baselineArt = null, AssetAtlas? iconAtlas = null, IPresentationVideo? videoPlayer = null,
        Func<Task<string?>>? chooseMapPath = null, Func<string, CoreSaveStatus>? exportMap = null,
        Func<Task<string?>>? choosePackagePath = null, IScenarioPackageWorkspace? packageWorkspace = null)
    {
        this.owner = owner;
        this.baselineArt = baselineArt;
        icons = new(iconAtlas);
        icons.Select(baselineArt);
        this.chooseScenarioPath = chooseScenarioPath;
        this.exportScenario = exportScenario;
        this.choosePackagePath = choosePackagePath;
        this.packageWorkspace = packageWorkspace;
        this.chooseMapPath = chooseMapPath;
        this.exportMap = exportMap;
        this.presentation = presentation;
        wonderMovie = new(videoPlayer ?? SeamApp.Video, SeamApp.AudioDecoder, CompleteWonderMovie);
        panel.Bind(boundPlayer = owner.Player);
        map = new(painter, clock: () => checked((long)SeamApp.Clock.Milliseconds));
        map.Display = new(FollowActive: true);
        dialog = new(panel, pinnedFonts, consoleReplies: true, icons: icons, videoPlayer: videoPlayer ?? SeamApp.Video,
            council: identity => owner.Player?.Identity == identity.Client ? owner.ReadCouncil(identity.Command.Command, identity.Interaction) : null,
            heraldContent: identity => !suppressDialogMovies && owner.Player?.Identity == identity.Client ? owner.ReadHerald(identity.Command.Command, identity.Interaction) : null,
            endingContent: identity => !suppressDialogMovies && owner.Player?.Identity == identity.Client ? owner.ReadEnding(identity.Command.Command, identity.Interaction) : null,
            launchContent: identity => !suppressDialogMovies && owner.Player?.Identity == identity.Client ? owner.ReadLaunch(identity.Command.Command, identity.Interaction) : null);
        cityManagement = new((name, city, arguments) => Submit(name, [new("city", new CommandValue.City(city)), .. arguments]),
            CloseCity);
        encyclopedia = new(RefreshEncyclopedia, CloseEncyclopedia, icons);
        throne = new(CloseThrone);
        credits = new(CloseCredits);
        advisors = new(icons, OpenAdvisor, OpenAdvisorCity, CloseAdvisors, OpenAdvisorReference, RunAdvisorAction, LocateAdvisorCasualty);
        DetachedFromVisualTree += (_, _) => { ConcealGameMenu(); ConcealAdvisors(); ConcealWonderMovies(); };
        dialog.ReferenceRequested += OpenEncyclopediaReference;
        AutomationProperties.SetAutomationId(this, "single-player");
        AutomationProperties.SetAutomationId(input, "single-player.command");
        AutomationProperties.SetAutomationId(units, "single-player.units");
        AutomationProperties.SetAutomationId(cities, "single-player.cities");
        actions.Children.Add(Button("end", "End turn", () => Submit(SinglePlayerSession.EndTurn)));
        string[] directions = ["NE", "E", "SE", "S", "SW", "W", "NW", "N"];
        for (int i = 0; i < directions.Length; ++i)
        {
            int direction = i;
            movement.Children.Add(Button("move." + i, directions[i], () => UnitCommand(PlayerMovementCommands.Move, new NamedValue("direction", new CommandValue.Integer(direction)))));
        }
        actions.Children.Add(movement);
        var work = new WrapPanel();
        foreach (var job in LocalPlayCommands.WorkJobs)
        {
            int id = job.Id;
            work.Children.Add(Button("work." + id, job.Name,
                () => UnitCommand(SinglePlayerSession.Work, new NamedValue("job", new CommandValue.Integer(id)))));
        }
        var workMenu = new Expander { Header = "Terrain work", Content = work, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetAutomationId(workMenu, "single-player.work-menu");
        controls.Add("work-menu", workMenu);
        actions.Children.Add(workMenu);
        foreach (var (name, title) in new[] { (SinglePlayerSession.Found, "Build city"), (SinglePlayerSession.Wait, "Wait"),
            (SinglePlayerSession.Fortify, "Fortify"), (SinglePlayerSession.Sleep, "Sleep"), (SinglePlayerSession.Home, "Home"),
            (SinglePlayerSession.Automate, "Automate"), (SinglePlayerSession.Pillage, "Pillage"), (SinglePlayerSession.Disband, "Disband"),
            (SinglePlayerSession.Select, "Activate"), (PlayerMovementCommands.Skip, "Skip turn"),
            (SinglePlayerSession.Unload, "Unload"), (SinglePlayerSession.Airlift, "Airlift") })
        { orders.Children.Add(Button(name, title, () => UnitCommand(name))); }
        orders.Children.Add(Button("goto", "Go to selected tile", () => Destination(SinglePlayerSession.Goto)));
        orders.Children.Add(Button("paradrop", "Paradrop to selected tile", () => Destination(SinglePlayerSession.Paradrop)));
        actions.Children.Add(orders);
        var reports = new WrapPanel();
        foreach (var (name, title) in new[] { (SinglePlayerSession.EditRates, "Tax rates"), (SinglePlayerSession.Revolution, "Revolution"),
            (SinglePlayerSession.ResearchGoal, "Research goal"), (SinglePlayerSession.ViewScore, "Score"),
            (SinglePlayerSession.History, "History"), (SinglePlayerSession.Hall, "Hall of Fame"),
            (SinglePlayerSession.Foreign, "Foreign Minister"), (SinglePlayerSession.Council, "High Council"),
            (SinglePlayerSession.Spaceship, "Spaceship"), (SinglePlayerSession.Commodities, "Commodities"),
            (SinglePlayerSession.Retire, "Retire"), (SinglePlayerSession.Quit, "Quit game") })
        { reports.Children.Add(Button(name, title, () => Submit(name))); }
        reports.Children.Add(Button("throne", "Throne room…", OpenThrone));
        if (SeamApp.StockMedia is not null)
        { reports.Children.Add(Button("media", "Media…", () => SeamApp.ShowMedia(this))); }
        reports.Children.Add(Button("credits", "About…", OpenCredits));
        reports.Children.Add(Button("encyclopedia", "Civilopedia…", OpenEncyclopedia));
        reports.Children.Add(Button("advisors", "Advisors…", () => OpenAdvisor(AdvisorKind.CityStatus)));
        actions.Children.Add(reports);
        actions.Children.Add(Button("city.prepare", "Refresh selected city", PrepareCity));
        foreach (var (name, title) in new[] { (SinglePlayerSession.ChooseProduction, "Change production"), (SinglePlayerSession.Buy, "Buy production"),
            (SinglePlayerSession.ProductionAdvice, "Production advice") })
        { production.Children.Add(Button(name, title, () => CityCommand(name))); }
        actions.Children.Add(production);
        var console = new Expander
        {
            Header = "Command console",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    commands, help, input,
                    new WrapPanel
                    {
                        Children =
                        {
                            Button("console.previous", "Previous", () => Recall(-1)),
                            Button("console.next", "Next", () => Recall(1)),
                            Button("console.complete", "Complete", CompleteCommand)
                        }
                    },
                    Button("submit", "Submit command", Send)
                }
            }
        };
        save = Button("save", "Save game", Save);
        controls.Add("console", console);
        controls.Add("input", input);
        controls.Add("cities", cities);
        mapTools = new WrapPanel
        {
            Children =
            {
                Button(LocalGameplaySession.FocusPieces, "Move pieces", () => ChangeMapMode(true)),
                Button(LocalGameplaySession.ViewPieces, "View pieces", () => ChangeMapMode(false)),
                Button("map.arrange", "Arrange windows", ArrangeMap),
                Button("map.in", "Zoom in", () => map.Preset(map.Camera.Zoom * 1.25)),
                Button("map.out", "Zoom out", () => map.Preset(map.Camera.Zoom / 1.25)),
                Button("map.max", "Maximum", () => map.Preset(3)),
                Button("map.standard", "Standard", () => map.Preset(1)),
                Button("map.medium", "Medium", () => map.Preset(0.625)),
                Button("map.min", "Minimum", () => map.Preset(0.25)),
                Button("map.grid", "Toggle grid", ToggleGrid),
                Button("map.bare", "Toggle bare terrain", () => map.Display = map.Display with { Bare = !map.Display.Bare }),
                Button("map.center", "Center on cursor", () => map.Recenter(presentation.Cursor))
            }
        };
        AutomationProperties.SetAutomationId(knownCities, "single-player.find.locations");
        AutomationProperties.SetName(knownCities, "Known city");
        finder.Children.Add(knownCities);
        finder.Children.Add(new WrapPanel
        {
            Children = {
            Button("find.center", "Center", CenterCity), Button("find.cancel", "Cancel", CloseFinder) }
        });
        var sidebar = new StackPanel
        {
            Spacing = 10,
            Margin = new(12),
            Children =
        { status, new TextBlock { Text = "Units" }, units, Button("locate", "Center on selected unit", Locate), new TextBlock { Text = "Cities" }, cities,
            new WrapPanel { Children = { Button("city.manage", "Manage selected city…", OpenCity), Button("find", "Find city…", FindCity) } },
            finder, selection, console, actions,
            new Expander { Header = "Map view", Content = mapTools },
            new WrapPanel { Children = {
                Button("options.game", "Game options", () => EditOptions(OptionGroup.Game)),
                Button("options.graphics", "Graphics", () => EditOptions(OptionGroup.Graphics)),
                Button("options.messages", "City reports", () => EditOptions(OptionGroup.Messages)) } },
            optionPanel, message, cityReport,
            new Expander { Header = "Messages", IsExpanded = true, Content = notices } }
        };
        var fileActions = new WrapPanel { Children = { save } };
        if (owner.Music is { } playback)
        {
            music = new(playback);
            fileActions.Children.Add(music);
            controls.Add("music.toggle", music.Toggle);
            controls.Add("music.next", music.NextTrack);
        }
        if (owner.NativeSavePath is not null && owner.NativeSavePath != owner.SavePath)
        { fileActions.Children.Add(Button("save-native", "Save native game", () => SaveNative(owner))); }
        if (owner is HotseatDesktopGame passwords)
        {
            sidebar.Children.Add(Button("exit-hotseat", "Quit hotseat game…", () => ConfirmHotseat(passwords, true)));
            sidebar.Children.Add(Button("toggle-mode", "Toggle cheat mode…", () => ConfirmHotseat(passwords, false)));
            sidebar.Children.Add(Button("profile", "Game profile", () =>
            {
                if (passwords.Profile() is not { } text)
                { return; }
                CloseOptions();
                var profile = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
                AutomationProperties.SetAutomationId(profile, "hotseat.profile");
                optionPanel.Children.Add(profile);
                var close = new Button { Content = "Close profile" };
                close.Click += (_, _) => { if (optionPanel.Children.Contains(close)) { CloseOptions(); } };
                optionPanel.Children.Add(close);
                optionPanel.IsVisible = true;
                optionPanel.BringIntoView();
            }));
            sidebar.Children.Add(Button("timer", "Change timer…", () =>
            {
                if (passwords.Game.CanChangeTimer)
                { passwords.Game.BeginTimerChange(); Refresh(); }
            }));
            sidebar.Children.Add(Button("options.multiplayer", "Hotseat options", () => EditOptions(OptionGroup.Multiplayer)));
            fileActions.Children.Add(Button("join", "Join game…", () =>
            {
                if (passwords.Game.CanJoin)
                { passwords.Game.BeginJoin(); Refresh(); }
            }));
            fileActions.Children.Add(Button("password", "Change password…", () => { passwords.BeginPasswordChange(); Refresh(); }));
        }
        if (newGame is not null)
        { fileActions.Children.Add(Button("new-game", "New / load game…", newGame)); }
        main = new Grid { ColumnDefinitions = new("*,370"), Children = { map } };
        var scroll = new ScrollViewer { Content = sidebar };
        Grid.SetColumn(scroll, 1);
        ((Grid)main).Children.Add(scroll);
        automationBar.Children.Add(Button("script.start", "Start script", () => { automation?.Start(); Refresh(); }));
        automationBar.Children.Add(Button("script.pause", "Pause script", () => { automation?.TogglePause(); Refresh(); }));
        automationBar.Children.Add(Button("script.cancel", "Cancel script", () => { automation?.Cancel(); Refresh(); }));
        automationBar.Children.Add(automationStatus);
        scenarioAutomationBar.Children.Add(Button("scenario-script.pause", "Pause scenario scripts", () => { (automation as IDesktopCombinedAutomation)?.ToggleScenarioPause(); Refresh(); }));
        scenarioAutomationBar.Children.Add(Button("scenario-script.cancel", "Cancel scenario scripts", () => { (automation as IDesktopCombinedAutomation)?.CancelScenarios(); Refresh(); }));
        scenarioAutomationBar.Children.Add(scenarioAutomationStatus);
        var body = new Grid { Children = { main, cityManagement, advisors, dialog, encyclopedia, throne, credits, wonderMovie } };
        if (owner.Editor is { } editorPort)
        {
            editor = new(editorPort, () =>
            {
                cityDirty = true;
                Refresh();
            }, Refresh, id => { panel.Follow(id); Refresh(); },
                owner is SinglePlayerDesktopGame && chooseScenarioPath is not null && exportScenario is not null ? ExportScenario : null, scenarioMode, eventEditor, ruleEditor, improvementEditor, unitRuleEditor, terrainRuleEditor, tribeRuleEditor, cosmicRuleEditor,
                (owner as SinglePlayerDesktopGame)?.UnitSoundEditor, (owner as SinglePlayerDesktopGame)?.UnitAssetImporter, (owner as SinglePlayerDesktopGame)?.RuleAssetImporter, icons,
                exportMap: owner is SinglePlayerDesktopGame && chooseMapPath is not null && exportMap is not null ? ExportMap : null,
                exportPackage: owner is SinglePlayerDesktopGame { CanExportScenarioPackage: true } && choosePackagePath is not null && packageWorkspace is not null ? () => ExportWorld(false, true) : null);
            body.Children.Insert(2, editor);
            fileActions.Children.Add(Button("editor", "Edit world…", OpenEditor));
            fileActions.Children.Add(Button("cancel-control-pause", "Cancel pause", () => { pauseForControl = false; feedback = ""; Refresh(); }));
        }
        if (owner is HotseatDesktopGame hotseat)
        { hotseatGate = new(hotseat); body.Children.Add(hotseatGate); }
        Grid.SetRow(body, 1);
        var toolbar = new StackPanel { Children = { fileActions, automationBar, scenarioAutomationBar } };
        AttachGameMenu(toolbar);
        Content = new Grid { RowDefinitions = new("Auto,*"), Children = { toolbar, body } };
        if (cancelLoad is not null)
        {
            var cancel = Button("cancel-load", "Cancel loading", cancelLoad);
            cancel.HorizontalAlignment = HorizontalAlignment.Left;
            cancel.VerticalAlignment = VerticalAlignment.Top;
            body.Children.Add(cancel);
        }
        commands.ItemsSource = panel.View.Commands.Select(command => command.Name).ToArray();
        commands.SelectionChanged += (_, _) => ChooseCommand();
        // Complete the console keystroke before a newly opened naming dialog takes focus.
        input.KeyUp += (_, e) => { if (e.Key == Key.Enter) { Send(); e.Handled = true; } };
        units.SelectionChanged += (_, _) =>
        {
            if (updating || panel.View.Units is not { } records || units.SelectedIndex < 0 || units.SelectedIndex >= records.Records.Count)
            { return; }
            var selected = records.Records[units.SelectedIndex];
            unit = new(selected.Slot, selected.Token);
            presentation.Cursor = selected.Position;
            map.Select(new(selected.Position, MapPickKind.Unit));
            map.Recenter(selected.Position);
            UnitCommand(SinglePlayerSession.Select);
        };
        cities.SelectionChanged += (_, _) =>
        {
            if (updating || panel.View.Cities is not { } records || cities.SelectedIndex < 0 || cities.SelectedIndex >= records.Records.Count)
            { return; }
            var selected = records.Records[cities.SelectedIndex];
            presentation.SelectedCity = new(selected.Slot, selected.Token);
            presentation.Cursor = selected.Position;
            map.Select(new(selected.Position, MapPickKind.City));
            map.Recenter(selected.Position);
            OpenCity();
        };
        map.SelectionChanged += Pick;
        map.DirectionRequested += (target, direction) =>
        {
            if (boundPlayer is { } player && MouseMover(Settings?.ReadOptions(player)) == target)
            {
                Submit(PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(target)),
                    new("direction", new CommandValue.Integer(direction)));
            }
        };
        cityManagement.Focusable = true;
        cityManagement.KeyDown += (_, key) =>
        {
            if (key.Key == Key.Enter && key.KeyModifiers == KeyModifiers.None && !key.Handled
                && cityManagement.IsEffectivelyVisible && cityManagement.IsEffectivelyEnabled
                && !dialog.IsVisible && !optionPanel.IsVisible && !finder.IsVisible
                && !cityManagement.Controls["name"].IsKeyboardFocusWithin
                && boundPlayer is { } player && Settings?.ReadOptions(player)?.Game.EnterClosesCity == true)
            {
                key.Handled = true;
                CloseCity();
                map.Focus();
            }
        };
        map.OrderRequested += PrepareCity;
        if (owner is HotseatDesktopGame local)
        { local.Attach(this); }
        Refresh();
    }

    public IDesktopAutomation? AttachAutomation(Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? factory)
    {
        if (automation is not null || !owner.Ready)
        { throw new InvalidOperationException("Attach automation once, after loading finishes"); }
        var attached = owner.AttachAutomation(panel, factory);
        BindAutomation(boundPlayer is null ? null : attached);
        return attached;
    }

    internal void BindAutomation(IDesktopAutomation? adapter)
    {
        if (automation is not null || boundPlayer is null && adapter is not null)
        { throw new InvalidOperationException("Detach outgoing tasks and authenticate before binding automation"); }
        automation = adapter;
        automationBar.IsVisible = automation is not null || owner.ScenarioScriptCount > 0;
        Refresh();
    }

    /// <summary>Transfer the adapter back to its host for seat suspension. The view
    /// stops ticking it and releases displayed task data; task lifetime stays with the host.</summary>
    internal IDesktopAutomation? DetachAutomation()
    {
        var previous = automation;
        automation = null;
        automationStatus.Text = "";
        automationBar.IsVisible = false;
        scenarioAutomationStatus.Text = "";
        scenarioAutomationBar.IsVisible = false;
        return previous;
    }

    /// <summary>Required private-view barrier, after the owner revokes every outgoing
    /// controller and before it authenticates/binds the next seat. Task handoff must
    /// detach its adapter separately; this method cannot silently discard a live task.</summary>
    internal void Conceal()
    {
        if (owner.Player is not null || automation is not null)
        { throw new InvalidOperationException("Revoke outgoing access and detach tasks before concealing the view"); }
        if (boundPlayer is not null)
        {
            try
            {
                _ = boundPlayer.Identity;
                throw new InvalidOperationException("The outgoing player binding is still active");
            }
            catch (AccessException) { }
        }
        music?.Refresh(false);
        CloseOptions();
        boundPlayer = null;
        ConcealGameMenu();
        panel.Bind(null);
        focusCommand = null;
        presentation.ClearPrivateView();
        map.Display = new(FollowActive: true);
        updating = true;
        try
        {
            units.ItemsSource = cities.ItemsSource = commands.ItemsSource = null;
            CloseFinder();
            ClearConsole();
            status.Text = selection.Text = message.Text = notices.Text = help.Text = automationStatus.Text = "";
            terrainWork = null;
            productionChoices = null;
            foreach (var job in LocalPlayCommands.WorkJobs)
            {
                var control = controls["work." + job.Id];
                ToolTip.SetIsOpen(control, false);
                ToolTip.SetTip(control, null);
            }
            feedback = "";
            displayedHookFailure = null;
            revision = null;
            positioned = false;
            cityReport.Show(null);
            cityManagement.Conceal();
            ConcealEncyclopedia();
            ConcealThrone();
            ConcealCredits();
            ConcealAdvisors();
            ConcealWonderMovies();
            main.IsVisible = false;
            map.Conceal();
            dialog.Conceal(map);
            automationBar.IsVisible = false;
            scenarioAutomationStatus.Text = "";
            scenarioAutomationBar.IsVisible = false;
            save.IsEnabled = false;
            if (controls.TryGetValue("save-native", out var nativeSave))
            { nativeSave.IsEnabled = false; }
        }
        finally { updating = false; }
    }

    internal void BindPlayer()
    {
        if (boundPlayer is not null)
        { throw new InvalidOperationException("Conceal the previous binding before attaching another seat"); }
        suppressDialogMovies = false;
        boundPlayer = owner.Player ?? throw new InvalidOperationException("The incoming player is not authenticated");
        panel.Bind(boundPlayer);
        commands.ItemsSource = panel.View.Commands.Select(command => command.Name).ToArray();
        main.IsVisible = true;
        Refresh();
    }
    internal void CloseCityForTimer()
    { ConcealGameMenu(); suppressDialogMovies = true; dialog.StopMovies(); cityOpen = false; presentation.PendingCity = null; cityManagement.Close(); ConcealEncyclopedia(); ConcealThrone(); ConcealCredits(); ConcealAdvisors(); ConcealWonderMovies(); }
    internal void RefreshTimerDecision()
    { panel.Refresh(); dialog.Refresh(map); }
    internal void Activate() { RefreshGraphics(force: true); map.Activate(); Refresh(); }

    private void RefreshGraphics(bool force = false)
    {
        var archive = owner.Graphics;
        if (archive is null && baselineArt is null)
        { return; }
        archive ??= ClassicAssetArchive.Empty;
        if (!ReferenceEquals(appliedGraphics, archive))
        {
            selectedArt = MapArtSelection.ApplyAccepted(baselineArt, archive);
            icons.Select(selectedArt);
            encyclopedia.RefreshArt();
            advisors.RefreshArt();
            dialog.RefreshArt();
            appliedGraphics = archive;
            force = true;
        }
        // A canceled candidate may have used the shared painter. Re-activation restores
        // this owner's selection even when its immutable archive has not changed.
        if (force)
        { map.SelectArt(selectedArt); }
    }

    private Button Button(string id, string label, Action action)
    {
        var button = new Button { Content = label, Margin = new(2) };
        AutomationProperties.SetAutomationId(button, "single-player." + id);
        controls.Add(id, button);
        menuHandlers.Add(id, action);
        button.Click += (_, _) => action();
        return button;
    }
    private void Submit(string name, params NamedValue[] arguments)
    {
        feedback = "";
        Issue(new(name, new(arguments)));
        Refresh();
    }
    private void Issue(CommandRequest request)
    {
        if (!panel.Submit(request))
        { return; }
        if (request.Name == SinglePlayerSession.PrepareCity
            && request.Arguments.FirstOrDefault(argument => argument.Name == "city")?.Value is CommandValue.City city)
        { presentation.SelectedCity = city.Value; cityDirty = false; }
        else
        { cityDirty = true; }
    }
    private void UnitCommand(string name, params NamedValue[] arguments)
    {
        if (unit is not { } target)
        { feedback = "Select an owned unit first."; Refresh(); return; }
        Submit(name, [new("unit", new CommandValue.Unit(target)), .. arguments]);
    }
    private void CityCommand(string name)
    {
        if (presentation.SelectedCity is not { } target)
        { feedback = "Select an owned city first."; Refresh(); return; }
        Submit(name, new NamedValue("city", new CommandValue.City(target)));
    }
    private void Destination(string name) => UnitCommand(name, new("x", new CommandValue.Integer(presentation.Cursor.X)),
        new("y", new CommandValue.Integer(presentation.Cursor.Y)));
    private void PrepareCity() => CityCommand(SinglePlayerSession.PrepareCity);
    private void FindCity()
    {
        if (!main.IsEnabled || map.Scene is not { } scene || boundPlayer is null || Settings is not { } settings)
        { return; }
        finderRevision = scene.Map.Revision;
        locations = settings.FindCities(boundPlayer).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Slot.Value).ToArray();
        if (locations.Length == 0)
        { CloseFinder(); return; }
        knownCities.ItemsSource = locations.Select(c => $"{c.Name} ({c.Position.X}, {c.Position.Y})").ToArray();
        knownCities.SelectedIndex = 0;
        finder.IsVisible = true;
        knownCities.BringIntoView();
    }
    private void CloseFinder()
    {
        knownCities.IsDropDownOpen = false;
        knownCities.ItemsSource = null;
        locations = [];
        finder.IsVisible = false;
    }
    private void CenterCity()
    {
        int index = knownCities.SelectedIndex;
        if (!finder.IsVisible || index < 0 || index >= locations.Length)
        { return; }
        var chosen = locations[index];
        CloseFinder();
        if (!main.IsEnabled || boundPlayer is null || Settings is not { } settings ||
            !settings.FindCities(boundPlayer).Contains(chosen))
        { return; }
        presentation.Cursor = chosen.Position;
        map.Select(new(chosen.Position, MapPickKind.City));
        map.Recenter(chosen.Position);
    }
    private void Locate()
    {
        if (unit is { } target && panel.View.Units?.Records.FirstOrDefault(value => value.Slot == target.Slot && value.Token == target.Token) is { } selected)
        {
            presentation.Cursor = selected.Position;
            map.Select(new(selected.Position, MapPickKind.Unit));
            map.Recenter(selected.Position);
            Refresh();
        }
    }
    private void OpenCity()
    {
        ConcealAdvisors();
        cityOpen = true;
        PrepareCity();
    }
    private void ArrangeMap()
    {
        if (!main.IsEnabled || map.Scene is null)
        { return; }
        cityOpen = false;
        cityManagement.Close();
        map.Recenter(presentation.Cursor);
        map.Focus();
        Refresh();
    }
    private void ChangeMapMode(bool move)
    {
        if (!main.IsEnabled || panel.View.SinglePlayer?.CanAct != true)
        { return; }
        if (panel.Submit(new(move ? LocalGameplaySession.FocusPieces : LocalGameplaySession.ViewPieces, new([]))))
        {
            focusCommand = move ? panel.View.Command?.Correlation.Command : null;
            map.Display = map.Display with { FollowActive = move };
            map.Focus();
        }
        Refresh();
    }
    private void CloseCity()
    {
        cityOpen = false;
        cityManagement.Close();
        Refresh();
    }

    private UnitTarget? MouseMover(LocalOptions? options) =>
        main.IsEnabled && !finder.IsVisible && !optionPanel.IsVisible && !dialog.IsVisible
        && panel.View.SinglePlayer is { CanAct: true, ActiveUnit: { } active }
        && options is { MovementMode: MovementMode.MoveUnits, Game.MouseGoTo: true }
        ? active : null;

    private void Pick(MapPick? pick)
    {
        if (pick is not { } selected)
        { return; }
        presentation.Cursor = selected.Position;
        if (selected.Kind == MapPickKind.City && panel.View.Cities?.Records.FirstOrDefault(city => city.Position == selected.Position) is { } city)
        { presentation.SelectedCity = new(city.Slot, city.Token); OpenCity(); }
        else if (selected.Kind == MapPickKind.Unit && map.Scene?.Objects(selected.Position).Unit?.Target is { } target)
        { unit = target; UnitCommand(SinglePlayerSession.Select); }
        Refresh();
    }
    private void ChooseCommand()
    {
        var command = panel.View.Commands.FirstOrDefault(value => value.Name == commands.SelectedItem as string);
        if (command is null)
        { return; }
        help.Text = command.Help;
        input.Text = command.Name + string.Concat(command.Arguments.Select(argument => " " + argument.Name + "=" + (argument.Kind switch
        {
            ValueKind.Unit when unit is { } target => $"{target.Slot.Value}:{target.Token.Value}",
            ValueKind.City when presentation.SelectedCity is { } city => $"{city.Slot.Value}:{city.Token.Value}",
            ValueKind.Boolean => "false",
            ValueKind.Text => "\"\"",
            _ => "0"
        })));
    }
    private void ClearConsole()
    {
        commandHistory.Clear();
        historyIndex = 0;
        unfinishedCommand = "";
        input.Clear();
        help.Text = "";
    }

    private bool ConsoleBound => boundPlayer is not null && ReferenceEquals(boundPlayer, owner.Player)
        && panel.View.Identity == boundPlayer.Identity && main.IsEffectivelyEnabled;

    private void Recall(int direction)
    {
        if (!ConsoleBound || historyIndex + direction < 0 || historyIndex + direction > commandHistory.Count)
        {
            return;
        }

        if (historyIndex == commandHistory.Count)
        {
            unfinishedCommand = input.Text ?? "";
        }

        historyIndex += direction;
        input.Text = historyIndex == commandHistory.Count ? unfinishedCommand : commandHistory[historyIndex];
        input.CaretIndex = input.Text.Length;
        help.Text = "";
    }

    private void CompleteCommand()
    {
        if (!ConsoleBound)
        {
            return;
        }

        panel.Refresh();
        var current = panel.View;
        if (current.Identity != boundPlayer?.Identity)
        {
            return;
        }

        var matches = CommandText.Complete(input.Text ?? "", current.Commands, current.Units, current.Cities);
        if (matches.Count == 1)
        {
            input.Text = matches[0];
            input.CaretIndex = input.Text.Length;
            help.Text = "";
        }
        else
        {
            help.Text = matches.Count == 0 ? "No matching command or argument." : string.Join("\n", matches.Take(8));
        }
    }

    private void Send()
    {
        if (!ConsoleBound)
        {
            return;
        }

        try
        {
            string line = input.Text ?? "";
            var request = CommandText.Parse(line, panel.View.Commands);
            if (line.Length <= 4096 && commandHistory.LastOrDefault() != line)
            {
                if (commandHistory.Count == 32)
                {
                    commandHistory.RemoveAt(0);
                }

                commandHistory.Add(line);
            }
            historyIndex = commandHistory.Count;
            unfinishedCommand = feedback = "";
            Issue(request);
        }
        catch (ArgumentException error) { feedback = error.Message; }
        Refresh();
    }
    private void Save()
    {
        try
        { feedback = owner.Save() == CoreSaveStatus.Success ? "Saved to " + owner.SavePath : "Could not save the game."; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException) { feedback = error.Message; }
        Refresh();
    }
    private void SaveNative(IDesktopGame game)
    {
        try
        { feedback = game.SaveNative() == CoreSaveStatus.Success ? "Saved to " + game.NativeSavePath : "Could not save the game."; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        { feedback = error.Message; }
        Refresh();
    }
    private void OpenEditor() => OpenEditor(null);
    private void OpenEditor(DesktopEditorSection? section, DesktopWorldEditorAction? action = null)
    {
        if (editor is null || owner.Editor is not { } port || !owner.Ready || owner.Stopped)
        { return; }
        if (section is { } selected && !editor.CanOpenClassicSection(selected))
        { return; }
        if (action is { } intent && (owner is not SinglePlayerDesktopGame || !editor.CanOpenClassicAction(intent, presentation.Cursor)))
        { return; }
        cityOpen = false;
        cityManagement.Close();
        ConcealEncyclopedia();
        ConcealThrone();
        ConcealCredits();
        ConcealAdvisors();
        if (port.Status.ControlAvailable)
        { editor.Open(presentation.Cursor, controlOnly: !port.Status.Available, section: section, action: action); }
        else
        { pauseForControl = true; feedback = "Finishing the current operation before changing control. Any open question still needs an answer."; }
        Refresh();
    }
    private void ConcealEncyclopedia()
    {
        wonderHelp = false;
        encyclopedia.Conceal();
        encyclopediaObserver = null;
        encyclopediaRevision = null;
        encyclopediaInteraction = null;
        encyclopediaSubject = null;
    }
    private void CloseEncyclopedia()
    {
        ConcealEncyclopedia();
        Refresh();
        if (dialog.IsVisible)
        { dialog.RestoreFocus(); }
        else
        { controls["encyclopedia"].Focus(); }
    }
    private bool CurrentReference(DialogIdentity identity, EncyclopediaSubject subject) =>
        dialog.Model is { Submitted: false } displayed && displayed.Identity == identity
        && panel.View.Identity == identity.Client
        && panel.View.Command is { Status: CommandStatus.AwaitingInteraction, Interaction: { } interaction } command
        && command.Correlation == identity.Command && interaction.Id == identity.Interaction
        && interaction.Recipient == identity.Client.Participant && interaction.Observer == identity.Client.Observer
        && EncyclopediaSubject.FromTarget(interaction.Spec.Target) == subject;
    private void OpenEncyclopedia() => OpenEncyclopedia(null, null);
    private void RefreshEncyclopedia() => OpenEncyclopedia(encyclopediaInteraction, encyclopediaSubject, encyclopedia.SelectedCategory);
    private void OpenEncyclopediaReference(DialogIdentity identity, EncyclopediaSubject subject) => OpenEncyclopedia(identity, subject);
    private void OpenEncyclopedia(DialogIdentity? interaction, EncyclopediaSubject? subject, EncyclopediaKind? category = null)
    {
        panel.Refresh();
        bool reference = interaction is not null && subject is not null && CurrentReference(interaction, subject);
        if (boundPlayer is null || !owner.Ready || owner.Stopped || pauseForControl
            || interaction is not null && !reference
            || !reference && (editor?.IsVisible == true || panel.View.Command?.Interaction is not null))
        { ConcealEncyclopedia(); return; }
        cityOpen = false;
        cityManagement.Close();
        ConcealAdvisors();
        ConcealThrone();
        ConcealCredits();
        encyclopediaInteraction = interaction;
        encyclopediaSubject = subject;
        try
        {
            var pages = owner.PrepareEncyclopediaPages();
            if (pages is null)
            { encyclopedia.Reset("Civilopedia content is unavailable for this game."); }
            else
            {
                encyclopediaObserver = pages.Observer;
                encyclopediaRevision = panel.View.Map?.Revision ?? panel.View.Units?.Observation.Revision;
                string? topic = subject is null ? null : pages.Link(subject.Kind switch
                {
                    EncyclopediaSubjectKind.Advance => OpenCiv2.Formats.Content.EncyclopediaKind.Advance,
                    EncyclopediaSubjectKind.Unit => OpenCiv2.Formats.Content.EncyclopediaKind.Unit,
                    _ => subject.Slot >= 39 ? OpenCiv2.Formats.Content.EncyclopediaKind.Wonder : OpenCiv2.Formats.Content.EncyclopediaKind.Improvement
                }, subject.Slot).TopicId;
                if (subject is not null && topic is null)
                { encyclopedia.Reset("No Civilopedia entry is available for this subject."); }
                else
                { encyclopedia.Open(pages, topic, category); }
            }
        }
        catch (Exception problem) { encyclopedia.Reset("Unable to load Civilopedia: " + problem.Message); }
        Refresh();
    }
    private void ExportScenario() => ExportWorld(false);
    private void ExportMap() => ExportWorld(true);
    private async void ExportWorld(bool mapExport, bool packageExport = false)
    {
        if (exportingWorld || owner is not SinglePlayerDesktopGame single || single.IsDisposed
            || owner.Editor?.InspectScenario() is not { } initial)
        {
            return;
        }

        exportingWorld = true;
        IsEnabled = false;
        string kind = packageExport ? "scenario package" : mapExport ? "map" : "scenario";
        string result = $"Export of {kind} cancelled.";
        try
        {
            string? path = await (packageExport ? choosePackagePath : mapExport ? chooseMapPath : chooseScenarioPath)!();
            if (single.IsDisposed)
            {
                return;
            }

            if (path is not null)
            {
                if (owner.Editor.InspectScenario()?.Revision != initial.Revision)
                { result = $"The game changed. Reopen {kind} export before saving."; }
                else if (packageExport)
                {
                    if (!path.EndsWith(".oc2pack", StringComparison.OrdinalIgnoreCase))
                    { throw new ArgumentException("Choose the .oc2pack extension for native package export"); }
                    var content = single.ExportScenarioPackage();
                    await packageWorkspace!.ExportAsync(new(content, content.Load()), path, CancellationToken.None);
                    result = "Saved new scenario package to " + path;
                }
                else
                { result = (mapExport ? exportMap : exportScenario)!(path) == CoreSaveStatus.Success ? $"Saved {kind} to " + path : $"Could not save the {kind}."; }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (ScenarioPackageEditorView.Expected(error))
        { result = error.Message; }
        finally
        {
            exportingWorld = false;
            IsEnabled = true;
            if (!single.IsDisposed)
            {
                cityDirty = true;
                Refresh();
                editor?.ShowExportResult(result);
            }
        }
    }
    public void Tick(bool resume = true)
    {
        RebindEditorPlayer();
        if (exportingWorld)
        {
            return;
        }

        owner.NotifyExecutionBoundary();
        long start = Stopwatch.GetTimestamp();
        // Yield between operations even if the visible enemy step had no
        // animation. Keep rendering, private decisions and timer callbacks live.
        bool paused = presentation.HoldEnemyMovement(panel.View.Identity?.Observer.Value);
        for (int i = 0; !paused && i < 64 && Stopwatch.GetElapsedTime(start).TotalMilliseconds < 8 && !HoldInformationPump(); ++i)
        {
            bool changed = owner.AdvanceOne();
            paused = presentation.HoldEnemyMovement(panel.View.Identity?.Observer.Value);
            if (!changed)
            {
                break;
            }
        }
        owner.NotifyExecutionBoundary();
        if (owner is HotseatDesktopGame { Decision: { } decision })
        { panel.Follow(decision.Correlation.Command); }
        panel.Refresh();
        if (pauseForControl && owner.Editor?.Status.ControlAvailable == true)
        {
            pauseForControl = false;
            feedback = "";
            editor!.Open(presentation.Cursor, controlOnly: !owner.Editor.Status.Available);
        }
        CompleteAdvisor();
        if (panel.View.Command is { } completed && completed.Status.Terminal() && automation?.Retains(completed.Correlation.Command) != true)
        { owner.RetireCommand(completed.Correlation.Command); }
        if (!paused && !pauseForControl && editor?.IsVisible != true)
        { automation?.Tick(); }
        panel.Refresh();
        var play = panel.View.SinglePlayer;
        bool resumeView = !paused && resume && !wonderMovie.IsVisible && !presentation.HasWonderMovie && !wonderHelp && !credits.IsVisible && !pauseForControl && editor?.IsVisible != true && !advisors.IsVisible;
        if (panel.View.Command is { Status: CommandStatus.Failed or CommandStatus.Rejected } failed
            && failed.Code.StartsWith("rule_hook_", StringComparison.Ordinal)
            && displayedHookFailure != failed.Correlation.Command)
        {
            displayedHookFailure = failed.Correlation.Command;
            feedback = failed.Result.FirstOrDefault(value => value.Name == "message")?.Value is CommandValue.Text detail
                ? detail.Value : failed.Code;
            // Reopening/preparing a city is an explicit retry after a hook failure.
            // Do not let the report-refresh loop rerun a failed mutating calculation.
            cityDirty = true;
            cityOpen = false;
            cityManagement.Close();
            presentation.PendingCity = null;
        }
        if (resumeView && play is { CanAct: true } && presentation.PendingCity is { } city)
        { presentation.SelectedCity = city; presentation.PendingCity = null; PrepareCity(); }
        else if (resumeView && play is { CanAct: true } && cityOpen && presentation.SelectedCity is { } selectedCity
            && (cityDirty || owner.Player?.ObserveCity(selectedCity) is null)
            && panel.View.Cities?.Records.Any(value => value.Slot == selectedCity.Slot && value.Token == selectedCity.Token) == true)
        {
            if (panel.View.Command is { Status: CommandStatus.Failed or CommandStatus.Rejected } error)
            { feedback = error.Result.FirstOrDefault(value => value.Name == "message")?.Value is CommandValue.Text explanation ? explanation.Value : error.Code; }
            // P06 relevant state changes require a new preparation on the command lane.
            // Painting and pure observation never schedule this operation.
            Issue(new(SinglePlayerSession.PrepareCity, new([new("city", new CommandValue.City(selectedCity))])));
        }
        else if (resumeView && play is { CanAct: true } && presentation.PendingShip is not null)
        { presentation.PendingShip = null; Submit(SinglePlayerSession.Spaceship); }
        else if (!paused && (resumeView || !owner.Ready) && play is { CanAdvance: true, Stopped: false }
            && (!play.InputRequired || !play.PlayerPhase))
        { Submit(SinglePlayerSession.Advance); }
        Refresh();
        map.AdvancePresentation(checked((long)SeamApp.Clock.Milliseconds));
    }
    private ulong slideSequence;
    private void Refresh()
    {
        RefreshGraphics();
        RebindEditorPlayer();
        hotseatGate?.Refresh();
        if (controls.TryGetValue("cancel-load", out var cancelLoad))
        { cancelLoad.IsVisible = !owner.Ready; }
        if (owner is HotseatDesktopGame seats)
        {
            bool available = !seats.Stopped && seats.Game.CanSave && boundPlayer is not null;
            controls["exit-hotseat"].IsEnabled = available;
            controls["toggle-mode"].IsEnabled = available && seats.Game.ModeStatus(boundPlayer!) is not null;
        }
        if (controls.TryGetValue("profile", out var profileControl))
        { profileControl.IsEnabled = owner is HotseatDesktopGame game && !game.Stopped && game.Game.CanSave; }
        if (controls.TryGetValue("timer", out var changeTimer))
        { changeTimer.IsEnabled = owner is HotseatDesktopGame host && !host.Stopped && host.Game.CanChangeTimer; }
        if (controls.TryGetValue("join", out var join))
        { join.IsEnabled = owner is HotseatDesktopGame local && !local.Stopped && local.Game.CanJoin; }
        if (controls.TryGetValue("password", out var passwordControl))
        { passwordControl.IsEnabled = owner is HotseatDesktopGame passwords && passwords.CanSave && passwords.Game.CanSave; }
        if (boundPlayer is null)
        { music?.Refresh(false); ConcealGameMenu(); return; }
        panel.Refresh();
        var view = panel.View;
        RefreshAdvisors();
        RefreshThrone();
        RefreshCredits();
        RefreshWonderMovies();
        if (encyclopedia.IsVisible)
        {
            bool reference = encyclopediaInteraction is not null && encyclopediaSubject is not null
                && CurrentReference(encyclopediaInteraction, encyclopediaSubject);
            if (!owner.Ready || owner.Stopped || encyclopediaInteraction is not null && !reference
                || !reference && (view.Command?.Interaction is not null || editor?.IsVisible == true)
                || encyclopedia.HasBook && encyclopediaObserver != boundPlayer.Identity)
            { ConcealEncyclopedia(); }
            else if (encyclopedia.HasBook && encyclopediaRevision != (view.Map?.Revision ?? view.Units?.Observation.Revision))
            { encyclopedia.Reset("The game has changed. Refresh to view current Civilopedia content."); }
        }
        editor?.Refresh(view.Command);
        string? observationError = view.ObservationError;
        T? Observe<T>(Func<T?> read) where T : class
        {
            try
            { return read(); }
            catch (RuleHookException error) { observationError ??= error.Message; return null; }
        }
        var play = view.SinglePlayer;
        var observedMap = view.Map;
        if (owner.Editor is { } editorPort && observedMap is not null)
        {
            if (editorMap?.Identity != observedMap.Identity || editorMap.Revision != observedMap.Revision)
            { editorMap = Observe(editorPort.ObserveMap); }
            observedMap = editorMap;
        }
        bool reboundMap = map.Scene is { } previousScene && observedMap?.Identity != previousScene.Map.Identity;
        var before = map.Scene;
        map.Show(observedMap);
        if (presentation.Slide is { } slide)
        {
            presentation.ClearSlide();
            // Only animate across two disclosed snapshots for this same player.
            var move = slide.Move;
            if (!reboundMap && slide.Viewer == boundPlayer.Identity.Observer.Value
                && before is not null && map.Scene is { } after && before != after
                && after.PermitsSegment(move.Origin, move.Destination, out _)
                && before.Objects(move.Origin).Unit is { } source && after.Objects(move.Destination).Unit is { } destination
                && source.Owner == destination.Owner && source.Type == destination.Type
                && source.Target == destination.Target && (source.Target is null || source.Target == move.Unit))
            {
                map.CancelPresentation();
                map.Queue(new MapEffect(++slideSequence, MapEffectKind.Move, move.Origin, move.Destination, slide.Duration, destination));
            }
        }
        if (reboundMap)
        { map.Recenter(presentation.Cursor); }
        if (focusCommand is { } requested && view.Command is { } receipt && receipt.Correlation.Command == requested
            && receipt.Status.Terminal())
        {
            focusCommand = null;
            if (receipt.Status == CommandStatus.Completed && play?.ActiveUnit is { } active && map.Scene?.Locate(active) is { } location)
            {
                unit = active;
                presentation.Cursor = location;
                map.Select(new(location, MapPickKind.Unit));
                map.Recenter(location);
            }
        }
        if (!positioned && owner.Ready && map.Bounds.Width > 0 && map.Bounds.Height > 0)
        {
            MapPoint? center = presentation.Restored ? presentation.Cursor
                : play?.Units.FirstOrDefault()?.Unit.Position ?? view.Cities?.Records.FirstOrDefault()?.Position;
            if (center is { } point)
            { presentation.Cursor = point; map.Recenter(point); positioned = true; }
        }
        if (view.Units?.Observation.Revision != revision)
        {
            updating = true;
            units.ItemsSource = view.Units?.Records.Select(value =>
                $"{play?.Units.FirstOrDefault(row => row.Unit.Slot == value.Slot)?.Name ?? "Unit"} ({value.Position.X}, {value.Position.Y})").ToArray();
            cities.ItemsSource = view.Cities?.Records.Select(value => value.Name).ToArray();
            if (unit is null || view.Units?.Records.Any(value => value.Slot == unit.Value.Slot && value.Token == unit.Value.Token) != true)
            { unit = play?.ActiveUnit; }
            if (unit is { } target)
            { units.SelectedIndex = view.Units!.Records.ToList().FindIndex(value => value.Slot == target.Slot && value.Token == target.Token); }
            if (presentation.SelectedCity is { } city)
            {
                cities.SelectedIndex = view.Cities?.Records.ToList().FindIndex(value => value.Slot == city.Slot && value.Token == city.Token) ?? -1;
                if (cities.SelectedIndex < 0)
                { presentation.SelectedCity = null; cityOpen = false; cityManagement.Close(); }
            }
            updating = false;
            revision = view.Units?.Observation.Revision;
        }
        status.Text = play is null ? "Preparing game…" : $"{play.RulerTitle} {play.Ruler} · {play.Civilization}\n" +
            $"Turn {play.Turn} · {Math.Abs(play.Year)} {(play.Year < 0 ? "BC" : "AD")} · {play.Gold} gold · {play.Government.Name}\n" +
            $"Research: {play.Research.Name ?? "None"} ({play.Research.Progress}/{play.Research.Cost})";
        if (owner is HotseatDesktopGame timerOwner && timerOwner.TimerText.Length != 0)
        { status.Text += "\n" + timerOwner.TimerText; }
        if (owner.RuleIdentity.CustomMode)
        {
            status.Text += "\nCustom rules: " + owner.RuleIdentity.BundleId;
        }

        selection.Text = $"Selected tile: {presentation.Cursor.X}, {presentation.Cursor.Y}" +
            (unit is { } selected && play?.Units.FirstOrDefault(value => value.Unit.Slot == selected.Slot && value.Unit.Token == selected.Token) is { } info
                ? $"\n{info.Name}: {info.HitPoints}/{info.MaximumHitPoints} hit points, {info.MovesLeft} movement remaining" : "");
        actions.IsEnabled = play?.CanAct == true;
        controls[SinglePlayerSession.Revolution].IsEnabled = play?.CanRevolt == true;
        controls[PlayerMovementCommands.Skip].IsEnabled = unit is { } skipTarget
            && play?.Units.Any(u => u.Unit.Slot == skipTarget.Slot && u.Unit.Token == skipTarget.Token && u.MovesLeft > 0) == true;
        movement.IsEnabled = orders.IsEnabled = controls["locate"].IsEnabled = unit is not null;
        production.IsEnabled = controls["city.prepare"].IsEnabled = presentation.SelectedCity is not null;
        terrainWork = unit is { } workTarget ? Observe(() => owner.Player?.ObserveTerrainWorkChoices(workTarget)) : null;
        foreach (var job in LocalPlayCommands.WorkJobs)
        {
            var option = terrainWork?.Options.FirstOrDefault(value => value.Id == job.Id);
            var control = controls["work." + job.Id];
            control.IsEnabled = terrainWork?.Ready == true && option is { Rejection: null };
            ToolTip.SetTip(control, option?.Message ?? job.Name);
            ToolTip.SetShowOnDisabled(control, true);
        }
        save.IsEnabled = owner.CanSave && editor?.ContentSessionOpen != true;
        if (controls.TryGetValue("save-native", out var nativeSave))
        { nativeSave.IsEnabled = owner.CanSaveNative && editor?.ContentSessionOpen != true; }
        if (controls.TryGetValue("new-game", out var newGame))
        { newGame.IsEnabled = owner.Ready && (!owner.Busy || owner.CanSave) && editor?.ContentSessionOpen != true; }
        message.Text = feedback.Length != 0 ? feedback : view.Command is { Status: CommandStatus.Failed or CommandStatus.Rejected } error
            ? error.Result.FirstOrDefault(value => value.Name == "message")?.Value is CommandValue.Text explanation ? explanation.Value : error.Code
            : play?.Stopped == true ? "The game has stopped." : owner.Busy ? "Resolving command…" : "";
        notices.Text = string.Join('\n', view.Notices?.Items.Select(notice => notice.Text) ?? []);
        var report = presentation.SelectedCity is { } own ? Observe(() => owner.Player?.ObserveCity(own))?.City : null;
        cityReport.Show(cityDirty ? null : report, icons);
        productionChoices = presentation.SelectedCity is { } productionTarget
            ? Observe(() => owner.Player?.ObserveProductionChoices(productionTarget)) : null;
        if (observationError is not null)
        { message.Text = observationError; }
        bool wasOpen = cityManagement.IsVisible;
        cityManagement.Show(report, cityOpen, play?.CanAct == true && !cityDirty, message.Text ?? "", productionChoices, icons);
        controls["city.manage"].IsEnabled = play?.CanAct == true && presentation.SelectedCity is not null;
        main.IsEnabled = !wonderMovie.IsVisible && !credits.IsVisible && !cityManagement.IsVisible && !throne.IsVisible && !encyclopedia.IsVisible && !advisors.IsVisible && view.Command?.Interaction is null && editor?.IsVisible != true;
        var options = main.IsEnabled && !owner.Stopped ? Settings?.ReadOptions(boundPlayer) : null;
        controls["find"].IsEnabled = options is not null && map.Scene is not null;
        foreach (string id in new[] { "options.game", "options.graphics", "options.messages" })
        { controls[id].IsEnabled = options is not null; }
        if (controls.TryGetValue("options.multiplayer", out var multiplayer))
        { multiplayer.IsEnabled = options?.Multiplayer is not null; }
        if (options is null && optionPanel.IsVisible)
        { CloseOptions(); }
        if (options is not null && map.Display.Grid != options.Grid)
        { map.Display = map.Display with { Grid = options.Grid }; }
        if (finder.IsVisible && (!controls["find"].IsEnabled || finderRevision != map.Scene!.Map.Revision))
        { CloseFinder(); }
        // Collapsed expander children can be detached and lose inherited enabled state.
        foreach (var tool in mapTools.Children)
        { tool.IsEnabled = main.IsEnabled && map.Scene is not null; }
        controls[LocalGameplaySession.FocusPieces].IsEnabled = controls[LocalGameplaySession.ViewPieces].IsEnabled =
            main.IsEnabled && play?.CanAct == true && map.Scene is not null;
        controls["map.grid"].IsEnabled = options is not null;
        controls["credits"].IsEnabled = owner.Ready && !owner.Stopped && !pauseForControl;
        controls["throne"].IsEnabled = owner.Ready && !owner.Stopped && !pauseForControl;
        controls["encyclopedia"].IsEnabled = owner.Ready && !owner.Stopped && !pauseForControl;
        controls["advisors"].IsEnabled = owner.Ready && !owner.Stopped && !pauseForControl && play?.CanAct == true;
        if (controls.TryGetValue("editor", out var editorButton))
        {
            editorButton.IsEnabled = owner.Ready && !owner.Stopped && editor?.IsVisible != true && !pauseForControl;
            ((Button)editorButton).Content = owner.Editor?.Status.Available == true ? "Edit world…" : "Pause to change control…";
            controls["cancel-control-pause"].IsVisible = pauseForControl;
        }
        cityManagement.IsEnabled = view.Command?.Interaction is null;
        if (!wasOpen && cityManagement.IsVisible && cityManagement.IsEnabled)
        {
            cityManagement.Focus();
        }

        map.SetMovementPointer(MouseMover(options) is { } mover && map.Scene?.Locate(mover) is { } at ? (mover, at) : null);
        if (automation is not null)
        {
            var task = automation.State;
            automationStatus.Text = task.Status + " · " + task.Detail;
            controls["script.start"].IsEnabled = task.CanStart;
            controls["script.pause"].IsEnabled = task.CanPause;
            ((Button)controls["script.pause"]).Content = task.Paused ? "Resume script" : "Pause script";
            controls["script.cancel"].IsEnabled = task.CanCancel;
        }
        var scenarioTask = (automation as IDesktopCombinedAutomation)?.ScenarioState;
        scenarioAutomationBar.IsVisible = scenarioTask is not null;
        scenarioAutomationStatus.Text = scenarioTask is null ? "" : scenarioTask.Status + " · " + scenarioTask.Detail;
        controls["scenario-script.pause"].IsEnabled = scenarioTask?.CanPause == true;
        ((Button)controls["scenario-script.pause"]).Content = scenarioTask?.Paused == true ? "Resume scenario scripts" : "Pause scenario scripts";
        controls["scenario-script.cancel"].IsEnabled = scenarioTask?.CanCancel == true;
        if (automation is null && owner.ScenarioScriptCount > 0)
        {
            automationStatus.Text = "Scenario scripts disabled · recovery game";
            controls["script.start"].IsEnabled = false;
            controls["script.pause"].IsEnabled = false;
            controls["script.cancel"].IsEnabled = false;
        }
        dialog.Refresh(map);
        dialog.IsEnabled = !encyclopedia.IsVisible;
        music?.Refresh(TopLevel.GetTopLevel(this) is not null && owner.Ready && !owner.Stopped
            && !dialog.PlayingMedia && !wonderMovie.Playing && !credits.IsVisible && !SeamApp.PreviewingMedia);
        RefreshGameMenu();
    }
    private void RebindEditorPlayer()
    {
        if (owner.Editor is null || owner.Player is not { } current || ReferenceEquals(boundPlayer, current))
        { return; }
        // S03 changes control within the retained turn. Clear controller-owned displays,
        // not the cursor or the session's input continuation as at a hotseat handoff.
        presentation.ClearMovement();
        automation?.PlayerControlChanged();
        ConcealGameMenu();
        boundPlayer = current;
        panel.Bind(current);
        editorMap = null;
        revision = null;
        updating = true;
        try
        {
            ClearConsole();
            help.Text = feedback = "";
            commands.ItemsSource = panel.View.Commands.Select(command => command.Name).ToArray();
            displayedHookFailure = null;
            cityReport.Show(null);
            cityManagement.Conceal();
            ConcealEncyclopedia();
            ConcealThrone();
            ConcealCredits();
            ConcealAdvisors();
            ConcealWonderMovies();
            cityOpen = false;
            cityDirty = true;
            dialog.Conceal(map);
        }
        finally { updating = false; }
    }
    public void RestoreModalFocus() => dialog.RestoreFocus();
    public string Failure => owner is HotseatDesktopGame hotseat ? hotseat.Failure : panel.View.Command?.Code ?? "load_failed";
    public string Snapshot() => JsonSerializer.Serialize(new
    {
        kind = owner is HotseatDesktopGame ? "hotseat" : "generated-single-player",
        handoff = hotseatGate?.IsVisible == true ? hotseatGate.Title : null,
        handoffText = hotseatGate?.IsVisible == true ? hotseatGate.Detail : null,
        handoffControls = hotseatGate?.Controls.ToDictionary(item => item.Key, item => Box(item.Value)),
        ready = owner.Ready,
        terrainWork,
        productionChoices,
        rules = new
        {
            custom = owner.RuleIdentity.CustomMode,
            id = owner.RuleIdentity.BundleId,
            revision = owner.RuleIdentity.Revision,
            gameplay = owner.RuleIdentity.GameplaySha256,
            behavior = owner.RuleIdentity.BehaviorSha256
        },
        automation = automation?.State,
        scenarioAutomation = (automation as IDesktopCombinedAutomation)?.ScenarioState,
        scenarioScripts = new { declared = owner.ScenarioScriptCount, enabled = owner.ScenarioScriptsEnabled },
        play = panel.View.SinglePlayer,
        cities = panel.View.Cities,
        selectedUnit = unit,
        selectedCity = presentation.SelectedCity,
        cursor = boundPlayer is null ? (MapPoint?)null : presentation.Cursor,
        command = panel.View.Command,
        prompt = dialog.Model?.Spec.Prompt,
        message = message.Text,
        city = presentation.SelectedCity is { } city ? owner.Player?.ObserveCity(city) : null,
        mapDrawn = map.LastDraw is not null,
        cityOpen = cityManagement.IsVisible,
        creditsOpen = credits.IsVisible,
        throneOpen = throne.IsVisible,
        encyclopediaOpen = encyclopedia.IsVisible,
        encyclopediaTopic = encyclopedia.Page?.Topic.Id,
        encyclopediaTree = encyclopedia.TreeVisible,
        advisorsOpen = advisors.IsVisible,
        advisorPrepared = advisors.IsVisible && advisors.Report is not null,
        advisorKind = advisors.IsVisible ? (AdvisorKind?)advisors.Kind : null,
        editorOpen = editor?.IsVisible == true,
        editorTile = editor?.IsVisible == true ? editor.Inspection : null,
        editorControls = editor?.Controls.ToDictionary(item => item.Key, item => Box(item.Value)),
        cityControls = cityManagement.Controls.ToDictionary(item => item.Key, item => Box(item.Value)),
        controls = controls.ToDictionary(item => item.Key, item => Box(item.Value)),
        choices = dialog.Choices.ToDictionary(item => item.Key, item => Box(item.Value)),
        textInput = Box(dialog.TextEditor)
    });
    private object? Box(Control control)
    {
        if (!control.IsEffectivelyVisible || control.TranslatePoint(new(0, 0), this) is not { } point)
        { return null; }
        return new
        {
            x = point.X,
            y = point.Y,
            width = control.Bounds.Width,
            height = control.Bounds.Height,
            enabled = control.IsEffectivelyEnabled
        };
    }
}
