using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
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
    private MapObservation? tradeSource, tradeMap;
    private MapPoint tradeOrigin;
    private string? tradeHint;

    private readonly SinglePlayerDesktopPresentation presentation;
    private readonly SessionPanel panel = new(observeMap: true);
    private readonly MapControl map;
    private readonly MapArtSelection? baselineArt;
    private ClassicAssetArchive? appliedGraphics;
    private MapArtSelection? appliedBaseline;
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
    private readonly StackPanel noticeRows = new() { Spacing = 4 };
    private string noticeLog = "";
    private PlayerNotice? newestNotice;
    private ulong? noticeRevision;
    private ClientIdentity? returnToLog;
    private readonly TextBlock help = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBox input = new() { PlaceholderText = "Enter a game command", IsUndoEnabled = false };
    private bool leftReleasedSeat;
    internal bool GameClosed => leftReleasedSeat || owner is SinglePlayerDesktopGame { Game.GameClosed: true }
        or INetworkSetup { GameClosed: true }
        or HotseatDesktopGame { Stopped: true, Failure.Length: 0 };
    private readonly List<string> commandHistory = [];
    private int historyIndex;
    private string unfinishedCommand = "";
    private readonly ComboBox commands = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox units = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly StackPanel finder = new() { IsVisible = false, Spacing = 4 };
    private readonly ListBox knownCities = new() { HorizontalAlignment = HorizontalAlignment.Stretch, Height = 216 };
    private readonly TextBox citySearch = new() { PlaceholderText = "City name or coordinates" };
    private readonly TextBlock locationStatus = new();
    private CityLocation[] candidates = [];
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
    private (IPlayerClient Player, CommandId Command, bool Refocus)? deletingStack;
    private CommandUpdate? lastMovement;
    private bool cityOpen { get => presentation.CityOpen; set => presentation.CityOpen = value; }
    private bool cityDirty { get => presentation.CityDirty; set => presentation.CityDirty = value; }
    private CommandId? displayedHookFailure;
    private readonly Control main;
    private UnitTarget? unit { get => presentation.SelectedUnit; set => presentation.SelectedUnit = value; }
    private UnitTarget? lastActive;
    private MapPoint? lastActivePosition;
    private ulong? revision;
    private bool updating;
    private bool exportingWorld;
    private bool pauseForControl;
    private bool suppressDialogMovies;
    private readonly TurnStatus turnStatus;
    private readonly Grid playfield = new() { ColumnDefinitions = new("*,230"), RowDefinitions = new("*,Auto"), Background = DesktopTheme.Ink };
    private readonly TextBlock deskHeading = new()
    {
        Background = DesktopTheme.Highlight,
        Foreground = DesktopTheme.Cream,
        FontFamily = DesktopTheme.Display,
        FontWeight = FontWeight.Bold,
        FontSize = 19,
        Padding = new(8, 5),
        Margin = new(0, 0, 0, 6)
    };
    private readonly Border desk = new() { IsVisible = false };
    private readonly StackPanel tools = new() { Spacing = 8, IsVisible = false };
    private readonly TextBlock turnMessage = new()
    {
        MaxLines = 2,
        LineHeight = 16,
        TextWrapping = TextWrapping.Wrap,
        TextTrimming = TextTrimming.CharacterEllipsis,
        Foreground = DesktopTheme.Cream,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new(8, 0)
    };

    private void UpdateDesk()
    {
        bool wasOpen = desk.IsVisible;
        if (tools.IsVisible)
        {
            deskHeading.Text = "Messages and tools";
        }

        if (finder.IsVisible)
        {
            deskHeading.Text = "Find city";
        }

        desk.IsVisible = tools.IsVisible || finder.IsVisible || optionPanel.IsVisible;
        playfield.IsEnabled = !desk.IsVisible;
        if (!wasOpen && desk.IsVisible)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (!desk.IsEffectivelyVisible || desk.IsKeyboardFocusWithin)
                {
                    return;
                }

                if (finder.IsVisible)
                {
                    citySearch.Focus();
                }
                else if (tools.IsVisible)
                {
                    cities.Focus();
                }
                else
                {
                    optionPanel.Children.FirstOrDefault(c => c.Focusable && c.IsEffectivelyEnabled)?.Focus();
                }
            });
        }
        if (wasOpen && !desk.IsVisible && map.IsEffectivelyVisible && map.IsEffectivelyEnabled)
        {
            map.Focus();
        }
    }

    private void CloseDesk()
    {
        tools.IsVisible = false;
        CloseOptions();
        CloseFinder();
    }

    private void OpenTools()
    {
        if (!main.IsEffectivelyEnabled || boundPlayer is null)
        {
            return;
        }

        tools.IsVisible = true;
        CloseFinder();
        CloseOptions();
        cities.Focus();
    }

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
        Func<Task<string?>>? choosePackagePath = null, IScenarioPackageWorkspace? packageWorkspace = null, Action? loadGame = null, Func<string, bool>? saveExists = null)
    {
        this.owner = owner;
        this.baselineArt = owner.BaselineArt?.Over(baselineArt) ?? baselineArt;
        icons = new(iconAtlas) { CustomRules = owner.RuleIdentity.CustomMode };
        icons.Select(this.baselineArt);
        this.chooseScenarioPath = chooseScenarioPath;
        this.exportScenario = exportScenario;
        this.choosePackagePath = choosePackagePath;
        this.packageWorkspace = packageWorkspace;
        this.chooseMapPath = chooseMapPath;
        this.exportMap = exportMap;
        this.presentation = presentation;
        wonderMovie = new(videoPlayer ?? SeamApp.Video, SeamApp.AudioDecoder, CompleteWonderMovie, icons);
        panel.Bind(boundPlayer = owner.Player);
        map = new(painter, clock: () => checked((long)SeamApp.Clock.Milliseconds)) { PlayInput = true, DismissGuide = DismissGuide };
        map.NetworkDrag = (owner as INetworkSetup)?.Drag;
        map.Display = new(FollowActive: true);
        dialog = new(panel, pinnedFonts, consoleReplies: true, icons: icons, videoPlayer: videoPlayer ?? SeamApp.Video,
            preview: identity => owner is SinglePlayerDesktopGame local && local.Player?.Identity == identity.Client && previewCouncil == identity.Command.Command ? local.Game.PreviewCouncil(identity.Command.Command, identity.Interaction) : null,
            throneContent: identity => owner.Player?.Identity == identity.Client ? owner.ReadThrone() : null,
            council: identity => owner.Player?.Identity == identity.Client ? owner.ReadCouncil(identity.Command.Command, identity.Interaction) : null,
            heraldContent: identity => !suppressDialogMovies && owner.Player?.Identity == identity.Client ? owner.ReadHerald(identity.Command.Command, identity.Interaction) : null,
            endingContent: identity => !suppressDialogMovies && owner.Player?.Identity == identity.Client ? owner.ReadEnding(identity.Command.Command, identity.Interaction) : null,
            launchContent: identity => !suppressDialogMovies && owner.Player?.Identity == identity.Client ? owner.ReadLaunch(identity.Command.Command, identity.Interaction) : null)
        { ShipArt = presentation.ShipArt, CalendarDate = year => boundPlayer is null ? null : Settings?.CalendarDate(boundPlayer, year) };
        cityManagement = new((name, city, arguments) => Submit(name, [new("city", new CommandValue.City(city)), .. arguments]),
            CloseCity, map, CycleCity, CityUnitAction);
        encyclopedia = new(RefreshEncyclopedia, CloseEncyclopedia, icons);
        throne = new(CloseThrone, icons);
        credits = new(CloseCredits);
        advisors = new(icons, OpenAdvisor, OpenAdvisorCity, CloseAdvisors, OpenAdvisorReference, RunAdvisorAction, LocateAdvisorCasualty);
        if (owner is INetworkSetup)
        {
            presentation.DisplayedAdvisor = () => advisors.IsVisible ? advisors.Kind : null;
            presentation.RefreshAdvisor = () => networkAdvisorUpdates++;
        }
        DetachedFromVisualTree += (_, _) => { chatWindow?.Close(); StopSound(); ConcealGameMenu(); ConcealAdvisors(); ConcealWonderMovies(); };
        dialog.ReferenceRequested += OpenEncyclopediaReference;
        AutomationProperties.SetAutomationId(this, "single-player");
        AutomationProperties.SetAutomationId(input, "single-player.command");
        AutomationProperties.SetAutomationId(units, "single-player.units");
        AutomationProperties.SetAutomationId(cities, "single-player.cities");
        RegisterCommands(newGame, loadGame, saveExists);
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
        controls.Add("console", console);
        controls.Add("input", input);
        controls.Add("cities", cities);

        AutomationProperties.SetAutomationId(knownCities, "single-player.find.locations");
        AutomationProperties.SetName(knownCities, "Known city");
        AutomationProperties.SetName(citySearch, "Search known cities");
        AutomationProperties.SetAutomationId(citySearch, "single-player.find.search");
        controls.Add("find.search", citySearch);
        citySearch.TextChanged += (_, _) => FilterCities();
        knownCities.SelectionChanged += (_, _) => RefreshCityChoice();
        finder.KeyDown += (_, e) =>
        {
            if (e.Handled)
            {
                return;
            }

            if (e.Key == Key.Escape)
            { e.Handled = true; CloseFinder(); }
            else if (e.Key == Key.Down && citySearch.IsKeyboardFocusWithin && locations.Length > 0)
            { e.Handled = true; knownCities.Focus(); }
            else if (e.Key == Key.Enter && (citySearch.IsKeyboardFocusWithin || knownCities.IsKeyboardFocusWithin))
            { e.Handled = true; CenterCity(e.KeyModifiers == KeyModifiers.Control); }
        };
        finder.Children.Add(citySearch);
        finder.Children.Add(locationStatus);
        finder.Children.Add(knownCities);
        finder.Children.Add(new TextBlock { Text = "Enter to center  ·  Ctrl+Enter to open when available", TextWrapping = TextWrapping.Wrap });
        finder.Children.Add(new WrapPanel
        {
            Children = {
            Button("find.center", "Center", ()=>CenterCity()), Button("find.open","Open city",()=>CenterCity(true)), Button("find.cancel", "Cancel", CloseFinder) }
        });
        tools.Children.Add(new TextBlock { Text = "Recent messages", FontWeight = FontWeight.Bold });
        tools.Children.Add(new ScrollViewer { Content = noticeRows, MaxHeight = 210 });
        tools.Children.Add(new TextBlock { Text = "Your cities" });
        tools.Children.Add(cities);
        tools.Children.Add(Button("inspect-city", "Open selected city", () =>
        {
            if (!tools.IsEffectivelyVisible || !gameCommands["city.manage"].Enabled)
            {
                return;
            }

            CloseDesk();
            gameCommands["city.manage"].Execute();
        }));
        tools.Children.Add(new TextBlock { Text = "Your units" });
        tools.Children.Add(units);
        tools.Children.Add(console);
        if (owner.Music is { } playback)
        {
            music = new(playback);
            tools.Children.Add(music);
            controls.Add("music.toggle", music.Toggle);
            controls.Add("music.next", music.NextTrack);
        }

        tools.Children.Add(status);
        tools.Children.Add(selection);
        tools.Children.Add(cityReport);
        var leave = Button("desk.close", "Back to map", CloseDesk);
        DockPanel.SetDock(leave, Dock.Bottom);
        DockPanel.SetDock(deskHeading, Dock.Top);
        leave.Background = DesktopTheme.Gold;
        leave.Foreground = DesktopTheme.Ink;
        leave.HorizontalAlignment = HorizontalAlignment.Right;
        leave.Bind(IsVisibleProperty, tools.GetObservable(IsVisibleProperty));
        desk.Background = DesktopTheme.Cream;
        desk.BorderBrush = DesktopTheme.Gold;
        desk.BorderThickness = new(3);
        desk.Padding = new(12);
        desk.Margin = new(18);
        desk.MaxWidth = 530;
        desk.VerticalAlignment = VerticalAlignment.Center;
        desk.Child = new DockPanel { Children = { deskHeading, leave, new ScrollViewer { Content = new StackPanel { Children = { tools, finder, optionPanel } } } } };
        Avalonia.Input.KeyboardNavigation.SetTabNavigation(desk, Avalonia.Input.KeyboardNavigationMode.Cycle);
        desk.KeyDown += (_, e) => { if (!e.Handled && e.Key == Key.Escape) { CloseDesk(); e.Handled = true; } };
        turnStatus = new(map, painter, icons);
        turnStatus.UnitHelp.Click += (_, _) =>
        {
            if (boundPlayer is not null && map.IsEffectivelyEnabled && !owner.Busy &&
                turnStatus.UnitType is int slot && panel.View.SinglePlayer?.CanAct == true)
            { OpenEncyclopedia(null, new(EncyclopediaSubjectKind.Unit, slot)); }
        };
        playfield.SizeChanged += (_, _) => playfield.ColumnDefinitions[1].Width = new(Math.Clamp(playfield.Bounds.Width * .24, 215, 300));
        playfield.Children.Add(map);
        playfield.Children.Add(guidePanel);
        CityOverview.Place(playfield, turnStatus, 1, 0);
        var end = CommandButton("end");
        end.HorizontalAlignment = HorizontalAlignment.Stretch;
        end.HorizontalContentAlignment = HorizontalAlignment.Center;
        end.Background = DesktopTheme.Gold;
        end.Foreground = DesktopTheme.Ink;
        end.FontWeight = FontWeight.Bold;
        CityOverview.Place(playfield, end, 1, 1);
        var recent = Button("tools", "Log & tools", OpenTools);
        recent.Background = DesktopTheme.Highlight;
        recent.Foreground = DesktopTheme.Cream;
        DockPanel.SetDock(recent, Dock.Left);
        AutomationProperties.SetAutomationId(turnMessage, "single-player.turn-message");
        var strip = new DockPanel { Children = { recent, turnMessage } };
        CityOverview.Place(playfield, strip, 0, 1);
        main = new Grid { Children = { playfield, desk } };
        automationBar.Children.Add(CommandButton("script.start"));
        automationBar.Children.Add(CommandButton("script.pause"));
        automationBar.Children.Add(CommandButton("script.cancel"));
        automationBar.Children.Add(automationStatus);
        scenarioAutomationBar.Children.Add(CommandButton("scenario-script.pause"));
        scenarioAutomationBar.Children.Add(CommandButton("scenario-script.cancel"));
        scenarioAutomationBar.Children.Add(scenarioAutomationStatus);
        var body = new Grid { Children = { main, cityManagement, advisors, dialog, encyclopedia, throne, credits, wonderMovie } };
        if (owner.Editor is { } editorPort)
        {
            editor = new(editorPort, () =>
            {
                cityDirty = true;
                Refresh();
            }, () =>
            {
                Refresh();
                if (main.IsEffectivelyEnabled && main.IsEffectivelyVisible)
                { map.Focus(); }
            }, id => { panel.Follow(id); Refresh(); },
                owner is SinglePlayerDesktopGame && chooseScenarioPath is not null && exportScenario is not null ? ExportScenario : null, scenarioMode, eventEditor, ruleEditor, improvementEditor, unitRuleEditor, terrainRuleEditor, tribeRuleEditor, cosmicRuleEditor,
                (owner as SinglePlayerDesktopGame)?.UnitSoundEditor, (owner as SinglePlayerDesktopGame)?.UnitAssetImporter, (owner as SinglePlayerDesktopGame)?.RuleAssetImporter, icons,
                exportMap: owner is SinglePlayerDesktopGame && chooseMapPath is not null && exportMap is not null ? ExportMap : null,
                eventMap: map, exportPackage: owner is SinglePlayerDesktopGame { CanExportScenarioPackage: true } && choosePackagePath is not null && packageWorkspace is not null ? () => ExportWorld(false, true) : null);
            body.Children.Insert(2, editor);
        }
        if (owner is HotseatDesktopGame hotseat)
        {
            hotseatGate = new(hotseat);
            var privateView = body;
            privateView.IsVisible = !hotseatGate.IsVisible;
            hotseatGate.PropertyChanged += (_, e) =>
            {
                if (e.Property == IsVisibleProperty)
                { privateView.IsVisible = !hotseatGate.IsVisible; }
            };
            body = new Grid { Children = { privateView, hotseatGate } };
        }
        Grid.SetRow(body, 1);
        tools.Children.Add(automationBar);
        tools.Children.Add(scenarioAutomationBar);
        var toolbar = new StackPanel();
        AttachGameMenu(toolbar);
        if (hotseatGate is { } gate)
        {
            toolbar.IsVisible = !gate.IsVisible;
            gate.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) { toolbar.IsVisible = !gate.IsVisible; } };
        }
        playLayer = new Grid { RowDefinitions = new("Auto,*"), Children = { toolbar, body } };
        var restore = Button("terrain.close", "Return to map", DismissTerrain);
        restore.Background = DesktopTheme.Gold;
        restore.Foreground = DesktopTheme.Ink;
        restore.FontWeight = FontWeight.Bold;
        DockPanel.SetDock(restore, Dock.Right);
        terrainLayer.Child = new DockPanel
        {
            Background = DesktopTheme.Ink,
            VerticalAlignment = VerticalAlignment.Bottom,
            Children =
            {
                restore,
                new TextBlock
                {
                    Text = "Hidden terrain   ·   Units and cities hidden   ·   Esc to return",
                    Foreground = DesktopTheme.Cream, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new(12, 6), TextWrapping = TextWrapping.Wrap
                }
            }
        };
        Content = new Grid { Children = { playLayer, terrainLayer, saveLayer } };
        if (cancelLoad is not null)
        {
            var cancel = Button("cancel-load", "Cancel loading", cancelLoad);
            cancel.Background = DesktopTheme.Cream;
            cancel.Foreground = DesktopTheme.Ink;
            cancel.Margin = new(12);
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
            CloseDesk();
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
            CloseDesk();
            var selected = records.Records[cities.SelectedIndex];
            presentation.SelectedCity = new(selected.Slot, selected.Token);
            presentation.Cursor = selected.Position;
            map.Select(new(selected.Position, MapPickKind.City));
            map.Recenter(selected.Position);
            OpenCity();
        };
        map.SelectionChanged += Pick;
        map.InspectionRequested += point =>
        {
            if (boundPlayer is null || !main.IsEffectivelyEnabled || desk.IsVisible ||
                panel.View.SinglePlayer?.CanAct != true || map.Scene?.InRegion(point) != true)
            {
                return;
            }

            Inspect(point);
            map.Recenter(point);
            if (Settings?.ReadOptions(boundPlayer)?.MovementMode == MovementMode.MoveUnits)
            {
                ChangeMapMode(false);
            }
            else
            {
                Refresh();
            }
        };
        map.TerrainHelpRequested += point =>
        {
            if (boundPlayer is not null && map.IsEffectivelyEnabled && !owner.Busy && map.Scene?.InRegion(point) == true &&
                Settings?.TerrainHelp(boundPlayer, point) is { } slot)
            {
                OpenEncyclopedia(null, null, terrainSlot: slot);
            }
        };
        map.DropCancelled += () => presentation.ParadropUnit = null;
        map.DestinationRequested += (target, goal, drop) =>
        {
            if (boundPlayer is null || !map.IsEffectivelyEnabled || panel.View.SinglePlayer is not { CanAct: true } play
                || play.ActiveUnit != target || Settings?.ReadOptions(boundPlayer)?.MovementMode != MovementMode.MoveUnits)
            {
                return;
            }

            Submit(drop ? SinglePlayerSession.Paradrop : SinglePlayerSession.Goto, new("unit", new CommandValue.Unit(target)),
                new("x", new CommandValue.Integer(goal.X)), new("y", new CommandValue.Integer(goal.Y)));
        };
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
            // P05 city letters are case-insensitive. Preserve modified navigation
            // and editing gestures for their focused control.
            bool shiftedLetter = key.KeyModifiers == KeyModifiers.Shift && key.Key is >= Key.A and <= Key.Z;
            if ((key.KeyModifiers != KeyModifiers.None && !shiftedLetter) || key.Handled || !cityManagement.IsEffectivelyVisible
                || !cityManagement.IsEffectivelyEnabled || dialog.IsVisible || optionPanel.IsVisible || finder.IsVisible
                || boundPlayer is not { } player)
            {
                return;
            }

            if (cityManagement.Guiding)
            {
                if (key.Key == Key.Escape)
                { cityManagement.EndGuide(); key.Handled = true; }
                return;
            }
            if (cityManagement.Viewing)
            {
                key.Handled = cityManagement.ViewKey(key.Key);
                return;
            }
            if (cityManagement.OrdersOpen)
            {
                if (key.Key == Key.Escape)
                {
                    key.Handled = true;
                    cityManagement.CancelOrders();
                }
                return;
            }
            if (key.Key == Key.Escape)
            {
                key.Handled = true;
                CloseCity();
                map.Focus();
                return;
            }
            if (cityManagement.AssigningWorkersIn is not null || cityManagement.Controls["name"].IsKeyboardFocusWithin ||
                Settings?.ReadOptions(player)?.Game.EnterClosesCity != true)
            {
                return;
            }

            if (key.Key == Key.W && cityManagement.Controls.TryGetValue("tile.20", out var center))
            {
                key.Handled = true;
                center.Focus();
                return;
            }

            if (key.Key == Key.S &&
                cityManagement.Controls.FirstOrDefault(pair => pair.Key.StartsWith("citizen.", StringComparison.Ordinal)).Value is { } specialist)
            {
                key.Handled = true;
                specialist.Focus();
                return;
            }

            string? action = key.Key switch
            {
                Key.Enter or Key.E or Key.X => "close",
                Key.Down or Key.Right or Key.NumPad2 or Key.NumPad6 => "previous",
                Key.Up or Key.Left or Key.NumPad8 or Key.NumPad4 => "next",
                Key.A or Key.C => "production",
                Key.B => "buy",
                Key.R => "name",
                Key.V => "view",
                Key.H => "happiness",
                Key.I => "units",
                Key.M => "support-map",
                _ => null
            };
            if (action is null)
            {
                return;
            }

            key.Handled = true;
            if (!cityManagement.Controls.TryGetValue(action, out var control) || !control.IsEffectivelyEnabled)
            {
                return;
            }

            if (control is TabItem tab)
            {
                tab.IsSelected = true;
            }

            if (control is TextBox field)
            { field.Focus(); field.SelectAll(); }
            if (control is Button button)
            {
                button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
            }
        };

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
        ClearTerrain();
        music?.Refresh(false);
        CloseOptions();
        boundPlayer = null;
        previewCouncil = null;
        lastMovement = null;
        mapResult = null;
        ConcealGameMenu();
        panel.Bind(null);
        deletingStack = null;
        focusCommand = null;
        presentation.ClearPrivateView();
        map.Display = new(FollowActive: true);
        updating = true;
        try
        {
            units.ItemsSource = cities.ItemsSource = commands.ItemsSource = null;
            CloseFinder();
            ClearConsole();
            status.Text = selection.Text = message.Text = help.Text = automationStatus.Text = "";
            returnToLog = null;
            StopSound();
            reports.Clear();
            ClearNotices();
            ClearGuide();
            terrainWork = null;
            productionChoices = null;
            foreach (var job in LocalPlayCommands.WorkJobs)
            {
                gameCommands["work." + job.Id].Hint = null;
                if (controls.TryGetValue("work." + job.Id, out var control))
                {
                    ToolTip.SetIsOpen(control, false);
                    ToolTip.SetTip(control, null);
                }
            }
            feedback = "";
            displayedHookFailure = null;
            lastActive = null;
            lastActivePosition = null;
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
            CloseDesk();
            turnStatus.Clear();
            turnMessage.Text = "";
            ToolTip.SetIsOpen(turnMessage, false);
            ToolTip.SetTip(turnMessage, null);
            map.Conceal();
            dialog.Conceal(map);
            automationBar.IsVisible = false;
            scenarioAutomationStatus.Text = "";
            scenarioAutomationBar.IsVisible = false;
            DisableCommands();
        }
        finally { updating = false; }
    }

    private bool followSeatActivation;
    internal void BindPlayer(bool followActivation = false)
    {
        if (boundPlayer is not null)
        { throw new InvalidOperationException("Conceal the previous binding before attaching another seat"); }
        followSeatActivation = followActivation;
        suppressDialogMovies = false;
        boundPlayer = owner.Player ?? throw new InvalidOperationException("The incoming player is not authenticated");
        panel.Bind(boundPlayer);
        commands.ItemsSource = panel.View.Commands.Select(command => command.Name).ToArray();
        main.IsVisible = true;
        Refresh();
    }
    private void CheckNetworkWindows()
    {
        if (owner is not INetworkSetup network)
        { return; }
        panel.Refresh();
        if (network.TimerClosedWindows(panel.View.Command?.Interaction?.Spec, out bool acknowledge))
        {
            // N03 §10 closes the city, intelligence, throne and encyclopedia in
            // order. Keep unrelated private choices and the Parley editor alive.
            CloseTimerCity();
            parleyIntelligence?.Close();
            if (acknowledge)
            { panel.Reply(0); }
            ConcealThrone();
            ConcealEncyclopedia();
            if (acknowledge)
            { RefreshTimerDecision(); }
        }
        if (panel.View.SinglePlayer?.CanAct == true && network.TakeCasualtyReview())
        { OpenAdvisor(AdvisorKind.Casualties); }
        else if (networkAdvisorUpdates > 0 && advisors.IsVisible && AdvisorAccess &&
            advisorCommand == null && panel.View.SinglePlayer?.CanAct == true)
        {
            // Prepare through the player command lane. P07 calculation may
            // mutate gameplay, so consume each requested update only once.
            networkAdvisorUpdates--;
            restoreReportRow = advisors.SavePosition();
            OpenAdvisor(advisors.Kind);
        }
    }
    private void CloseTimerCity()
    {
        cityOpen = false;
        presentation.ZoomCity = presentation.PendingCity = null;
        cityManagement.Close();
    }
    internal void CloseCityForTimer()
    { ConcealGameMenu(); suppressDialogMovies = true; dialog.StopMovies(); CloseTimerCity(); ConcealEncyclopedia(); ConcealThrone(); ConcealCredits(); ConcealAdvisors(); ConcealWonderMovies(); }
    internal void RefreshTimerDecision()
    { panel.Refresh(); dialog.Refresh(map); }
    internal void Activate()
    {
        RefreshGraphics(force: true);
        map.Activate();
        Refresh();
        // Give the newly attached map its first key without waiting for a click.
        // A pending decision, private handoff or open desk owns its own focus.
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (map.IsEffectivelyVisible && map.IsEffectivelyEnabled && !IsKeyboardFocusWithin
                && hotseatGate?.IsVisible != true && !dialog.IsVisible && !desk.IsVisible && !gameMenu.IsOpen)
            {
                map.Focus();
            }
        }, Avalonia.Threading.DispatcherPriority.Input);
    }

    private void RefreshGraphics(bool force = false)
    {
        var archive = owner.Graphics;
        var baseline = owner.SessionContent is { Selection.Art: not ContentMode.GameDefault } content
            ? content.Artwork : baselineArt;
        if (archive is null && baseline is null && appliedBaseline is null)
        { return; }
        archive ??= ClassicAssetArchive.Empty;
        if (!ReferenceEquals(appliedGraphics, archive) || !ReferenceEquals(appliedBaseline, baseline))
        {
            selectedArt = MapArtSelection.ApplyAccepted(baseline, archive);
            appliedBaseline = baseline;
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
        button.Click += (_, _) => action();
        return button;
    }
    private void Submit(string name, params NamedValue[] arguments)
    {
        feedback = "";
        Issue(new(name, new(arguments)));
        Refresh();
    }
    private (CommandCorrelation Id, string Name, CityTarget? City)? mapResult;

    // Supplemental commands can run without the city or advisor panel that
    // normally presents the result. A prompt takes ownership if one appears.
    private void ShowMapResult(CommandUpdate update)
    {
        if (mapResult is not { } pending || pending.Id != update.Correlation ||
            update.Interaction is null && !update.Status.Terminal())
        { return; }
        mapResult = null;
        if (update.Status != CommandStatus.Completed || cityOpen)
        { return; }
        if (pending.Name == SinglePlayerSession.Commodities)
        {
            feedback = "Supply search requires knowledge of Trade.";
            return;
        }
        if (pending.City != presentation.SelectedCity || SelectedCityLabel() is not { } city)
        { return; }
        if (pending.Name == SinglePlayerSession.PrepareCity)
        {
            feedback = $"{city}  ·  City report refreshed";
        }
        else if (ProductionAdviceDisplay.Read(update.Result) is { } advice && advice.City == pending.City)
        {
            var choice = advice.Options.FirstOrDefault(o => o.Preferred) ?? advice.Options.FirstOrDefault();
            feedback = choice is null ? $"{city}  ·  No production recommendation"
                : $"{city}  ·  Suggested production  ·  {choice.Name}";
        }
    }

    private void Issue(CommandRequest request)
    {
        if (!panel.Submit(request))
        { return; }
        if (!cityOpen && request.Name is SinglePlayerSession.PrepareCity or SinglePlayerSession.ProductionAdvice or SinglePlayerSession.Commodities
            && panel.View.Command is { } submitted)
        {
            mapResult = (submitted.Correlation, request.Name, presentation.SelectedCity);
        }
        if (request.Name != SinglePlayerSession.PrepareCity)
        { cityManagement.SetAdvice(null); }
        if (request.Name == SinglePlayerSession.Paradrop)
        {
            focusCommand = panel.View.Command?.Correlation.Command;
        }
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
    private void PrepareCity() => CityCommand(SinglePlayerSession.PrepareCity);
    private void FindCity()
    {
        if (!main.IsEnabled || map.Scene is not { } scene || boundPlayer is null || Settings is not { } settings)
        { return; }
        finderRevision = scene.Map.Revision;
        candidates = settings.FindCities(boundPlayer).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Slot.Value).ToArray();
        if (candidates.Length == 0)
        { CloseFinder(); feedback = "No known cities."; return; }
        finder.IsVisible = true;
        FilterCities();
        UpdateDesk();
        citySearch.Focus();
    }
    private void FilterCities()
    {
        if (!finder.IsVisible)
        {
            return;
        }

        string text = citySearch.Text?.Trim() ?? "";
        locations = candidates.Where(c => CityLabel(c).Contains(text, StringComparison.OrdinalIgnoreCase)).ToArray();
        knownCities.ItemsSource = locations.Select(CityLabel).ToArray();
        knownCities.SelectedIndex = locations.Length == 0 ? -1 : 0;
        RefreshCityChoice();
        static string CityLabel(CityLocation city) => $"{city.Name} ({city.Position.X}, {city.Position.Y})";
    }
    private CityLocation? CityChoice() => finder.IsVisible && knownCities.SelectedIndex is var index && index >= 0 && index < locations.Length ? locations[index] : null;
    private bool CanOpenCity(CityLocation choice) => choice.Inspect || panel.View.Cities?.Records.Any(c => c.Slot == choice.Slot && c.Token == choice.Token) == true;
    private void RefreshCityChoice()
    {
        if (!finder.IsVisible)
        {
            return;
        }

        var choice = CityChoice();
        controls["find.center"].IsEnabled = choice is not null;
        controls["find.open"].IsEnabled = choice is not null && CanOpenCity(choice);
        locationStatus.Text = locations.Length == 0 ? "No cities match." : $"Matches: {locations.Length} of {candidates.Length}";
    }
    private void CloseFinder()
    {
        finder.IsVisible = false;
        knownCities.ItemsSource = null;
        candidates = locations = [];
        locationStatus.Text = "";
        citySearch.Text = "";
        UpdateDesk();
    }
    private void CenterCity(bool open = false)
    {
        if (CityChoice() is not { } chosen || open && !CanOpenCity(chosen))
        {
            return;
        }

        CloseFinder();
        if (!main.IsEnabled || boundPlayer is null || !ReferenceEquals(owner.Player, boundPlayer) || Settings is not { } settings ||
            !settings.FindCities(boundPlayer).Contains(chosen))
        { return; }
        presentation.Cursor = chosen.Position;
        map.Select(new(chosen.Position, MapPickKind.City));
        map.Recenter(chosen.Position);
        if (open && chosen.Inspect)
        {
            Submit(SinglePlayerSession.InspectScoredCity, new NamedValue("city", new CommandValue.City(new(chosen.Slot, chosen.Token))));
        }
        else if (open)
        {
            presentation.SelectedCity = new(chosen.Slot, chosen.Token);
            OpenCity();
        }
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
    private void CityUnitAction(CityTarget current, UnitTarget target, string action)
    {
        if (!cityOpen || cityDirty || presentation.SelectedCity != current || panel.View.SinglePlayer?.CanAct != true ||
            panel.View.Units?.Records.FirstOrDefault(u => u.Slot == target.Slot && u.Token == target.Token) is not { } live ||
            owner.Player?.ObserveCity(current)?.City is not { } city ||
            !(city.SupportedUnits.Any(u => u.Target == target && u.Owned is not null)
              || city.PresentUnits.Any(u => u.Target == target && u.Owned is not null)))
        {
            return;
        }

        if (action == "open-home")
        {
            if (live.Position == city.Position && panel.View.Cities?.Records.FirstOrDefault(c => c.Slot == live.Home) is { } home)
            {
                presentation.SelectedCity = new(home.Slot, home.Token);
                presentation.Cursor = home.Position;
                map.Select(new(home.Position, MapPickKind.City));
                map.Recenter(home.Position);
                OpenCity();
            }
            return;
        }
        if (action is SinglePlayerSession.CitySleep or SinglePlayerSession.CityClear or SinglePlayerSession.CityFortify or
            SinglePlayerSession.CityHome or SinglePlayerSession.CityRecall)
        {
            Submit(action, new("city", new CommandValue.City(current)), new("unit", new CommandValue.Unit(target)));
            return;
        }
        if (action is "locate" or "activate-close")
        {
            unit = target;
            presentation.Cursor = live.Position;
            map.Select(new(live.Position, MapPickKind.Unit));
            map.Recenter(live.Position);
            returnToLog = null;
            returnToAdvisor = null;
            CloseCity();
            map.Focus();
            if (action == "locate")
            {
                return;
            }
        }
        Submit(action == "activate-close" ? SinglePlayerSession.Select : action, new NamedValue("unit", new CommandValue.Unit(target)));
    }

    private void CycleCity(CityTarget current, bool next)
    {
        if (!cityOpen || cityDirty || presentation.SelectedCity != current || panel.View.SinglePlayer?.CanAct != true ||
            panel.View.Cities?.Records is not { } roster)
        {
            return;
        }

        var origin = roster.FirstOrDefault(c => c.Slot == current.Slot && c.Token == current.Token);
        if (origin is null)
        {
            return;
        }

        var comparer = StringComparer.OrdinalIgnoreCase;
        var ordered = next ? roster.OrderBy(c => c.Name, comparer) : roster.OrderByDescending(c => c.Name, comparer);
        var destination = ordered.FirstOrDefault(c => (next ? 1 : -1) * comparer.Compare(c.Name, origin.Name) > 0) ?? ordered.First();
        if (destination == origin)
        {
            return;
        }

        presentation.SelectedCity = new(destination.Slot, destination.Token);
        presentation.Cursor = destination.Position;
        map.Select(new(destination.Position, MapPickKind.City));
        map.Recenter(destination.Position);
        OpenCity();
    }
    private void OpenCity()
    {
        ConcealAdvisors();
        returnToLog = null;
        cityOpen = true;
        PrepareCity();
    }
    // P05 §7 is a temporary inspection. Never change the observer or persist a bare map.
    private readonly Border terrainLayer = new() { IsVisible = false, Background = Brushes.Transparent };
    private void ShowTerrain()
    {
        if (!playLayer.IsEffectivelyEnabled || saveLayer.IsVisible || map.Scene is null || !main.IsEnabled || boundPlayer is null)
        {
            return;
        }

        map.CancelGesture();
        map.Display = map.Display with { Bare = true };
        terrainLayer.IsVisible = true;
        playLayer.IsEnabled = false;
        controls["terrain.close"].Focus();
    }
    private void ClearTerrain()
    {
        if (!terrainLayer.IsVisible)
        {
            return;
        }

        terrainLayer.IsVisible = false;
        map.Display = map.Display with { Bare = false };
        playLayer.IsEnabled = !saveLayer.IsVisible;
    }
    private void DismissTerrain()
    {
        if (!terrainLayer.IsVisible)
        {
            return;
        }

        ClearTerrain();
        Refresh();
        if (main.IsEffectivelyEnabled)
        {
            map.Focus();
        }
    }
    private void CenterMap()
    {
        var point = presentation.Cursor;
        if (boundPlayer is { } player && Settings?.ReadOptions(player)?.MovementMode == MovementMode.MoveUnits &&
            panel.View.SinglePlayer?.ActiveUnit is { } active && map.Scene?.Locate(active) is { } position)
        {
            point = position;
        }

        map.Recenter(point);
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
        var origin = returnToLog;
        returnToLog = null;
        cityOpen = false;
        cityManagement.Close();
        var reportOrigin = returnToAdvisor;
        returnToAdvisor = null;
        if (reportOrigin is { } saved && boundPlayer is not null && ReferenceEquals(boundPlayer, owner.Player)
            && saved.Observer == panel.View.Identity && panel.View.SinglePlayer?.CanAct == true)
        {
            restoreReportRow = saved.Position;
            OpenAdvisor(saved.Position.Kind);
            if (advisorCommand is null)
            {
                restoreReportRow = null;
            }

            if (advisors.IsVisible)
            {
                return;
            }
        }
        Refresh();
        if (origin is not null && origin == panel.View.Identity && boundPlayer is not null && ReferenceEquals(boundPlayer, owner.Player))
        {
            OpenTools();
            return;
        }
        if (map.IsEffectivelyEnabled)
        {
            map.Focus();
        }
    }

    private UnitTarget? MouseMover(LocalOptions? options) =>
        main.IsEnabled && !finder.IsVisible && !optionPanel.IsVisible && !dialog.IsVisible
        && panel.View.SinglePlayer is { CanAct: true, ActiveUnit: { } active }
        && options is { MovementMode: MovementMode.MoveUnits, Game.MouseGoTo: true }
        ? active : null;

    private void Inspect(MapPoint point)
    {
        var scene = map.Scene;
        if (scene is null || !scene.Contains(point) || !scene.InRegion(point))
        {
            return;
        }

        presentation.Cursor = point;
        var kind = map.Display.Bare ? MapPickKind.Tile
            : scene.PermitsPick(new(point, MapPickKind.City)) ? MapPickKind.City
            : scene.ShowsUnit(point) ? MapPickKind.Unit : MapPickKind.Tile;
        map.Select(new(point, kind));
        map.Reveal(point);
    }

    private UnitTarget? StackActor(bool inspect)
    {
        if (boundPlayer is null || panel.View.SinglePlayer is not { CanAct: true } play || map.Scene is not { } scene)
        {
            return null;
        }

        if (!inspect && Settings?.ReadOptions(boundPlayer)?.MovementMode == MovementMode.MoveUnits)
        {
            return play.ActiveUnit;
        }

        return scene.Contains(presentation.Cursor) && scene.InRegion(presentation.Cursor)
            ? scene.Objects(presentation.Cursor).Unit?.Target : null;
    }

    private void ActivateStack(bool inspect)
    {
        if (StackActor(inspect) is not { } target || map.Scene?.Locate(target) is not { } at)
        {
            return;
        }

        Submit(LocalGameplaySession.ActivateStack, new("unit", new CommandValue.Unit(target)),
            new("x", new CommandValue.Integer(at.X)), new("y", new CommandValue.Integer(at.Y)),
            new("inspect", new CommandValue.Integer(inspect ? 1 : 0)));
    }

    private void InspectForeignCity(MapCityClick access, MapPoint point)
    {
        if (access.Visit is { } city)
        {
            Submit(LocalGameplaySession.InspectMapCity, new NamedValue("city", new CommandValue.City(city)));
            return;
        }
        if (access.Information is not { } brief)
        {
            return;
        }

        deskHeading.Text = brief.Name;
        var picture = new RuleIconControl { Width = 112, Height = 84 };
        if (map.Scene?.Objects(point).City?.Details?.Appearance.Value is { } appearance)
        {
            picture.Show(icons.City(appearance), brief.Name);
        }

        var details = new StackPanel { Spacing = 6 };
        details.Children.Add(new TextBlock { Text = brief.Owner, FontWeight = FontWeight.Bold, FontSize = 18, TextWrapping = TextWrapping.Wrap });
        details.Children.Add(new TextBlock { Text = $"Tile {point.X}, {point.Y}" });
        var heading = new Grid { ColumnDefinitions = new("Auto,*"), Margin = new(0, 10) };
        CityOverview.Place(heading, picture, 0, 0);
        CityOverview.Place(heading, details, 1, 0);
        optionPanel.Children.Add(heading);
        optionPanel.Children.Add(new TextBlock { Text = "Demand", FontWeight = FontWeight.Bold });
        var demand = new TextBlock { Text = brief.Demand.Count == 0 ? "None listed" : string.Join("   ·   ", brief.Demand), TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetAutomationId(demand, "city.demand");
        optionPanel.Children.Add(demand);
        var back = new Button { Content = "Back to map", Background = DesktopTheme.Gold, Margin = new(0, 12, 0, 0) };
        AutomationProperties.SetAutomationId(back, "options.city.close");
        back.Click += (_, _) => { if (optionPanel.Children.Contains(back)) { CloseOptions(); } };
        optionPanel.Children.Add(back);
        optionPanel.IsVisible = true;
        UpdateDesk();
    }

    private void Pick(MapPick? pick)
    {
        if (pick is not { } selected)
        { return; }
        presentation.Cursor = selected.Position;
        if (selected.Kind == MapPickKind.City && panel.View.Cities?.Records.FirstOrDefault(city => city.Position == selected.Position) is { } city)
        { presentation.SelectedCity = new(city.Slot, city.Token); OpenCity(); }
        else if (boundPlayer is { } player && Settings?.InspectMap(player, selected.Position) is { } access)
        {
            map.Select(new(selected.Position, map.Scene?.PermitsPick(new(selected.Position, MapPickKind.City)) == true ? MapPickKind.City : MapPickKind.Tile));
            InspectForeignCity(access, selected.Position);
        }
        else if (selected.Kind == MapPickKind.Unit)
        {
            // A lone spent unit has nothing to activate. Keep its inspection
            // and the current camera, but still allow waking orders and stacks.
            var spent = map.Scene?.Objects(selected.Position) is { Count: 1, Unit.Target: { } target }
                ? panel.View.SinglePlayer?.Units.FirstOrDefault(row => row.Unit.Slot == target.Slot &&
                    row.Unit.Token == target.Token && row.Unit.Position == selected.Position && row.MovesLeft == 0)
                : null;
            if (spent is null)
            { map.Recenter(selected.Position); }
            if (spent is { Unit.Orders: UnitOrder.None, Automated: false })
            { feedback = $"{spent.Name}  ·  Movement spent"; }
            else
            { ActivateStack(true); }
        }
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
    private bool HasScenarioArt => owner.ExternalContent || selectedArt?.Sources.Any(s => s.Source.StartsWith("scenario/", StringComparison.Ordinal)) == true;
    private void Save()
    {
        try
        {
            feedback = owner.Save() == CoreSaveStatus.Success ? "Saved to " + owner.SavePath +
            (HasScenarioArt && owner.SavePath != owner.NativeSavePath ? " · Use native save to retain artwork, sounds and articles." : "") : "Could not save the game.";
        }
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
    private void DeleteStack(bool refocus)
    {
        if (deletingStack is not null || owner is not SinglePlayerDesktopGame game || boundPlayer is not { } player
            || editor?.CanOpenClassicAction(DesktopWorldEditorAction.DestroyUnits, presentation.Cursor) != true
            || game.Editor.InspectControl() is not { } current)
        { return; }
        var update = game.Editor.SubmitDestruction(new(current.Revision, presentation.Cursor, Refocus: refocus));
        if (update.Status == CommandStatus.Rejected)
        { feedback = "Cannot remove units here. Check the current turn and cheat mode."; }
        else
        {
            deletingStack = (player, update.Correlation.Command, refocus);
            panel.Follow(update.Correlation.Command);
        }
        Refresh();
    }

    private void FinishStackDeletion(CommandUpdate update)
    {
        if (deletingStack is not { } pending || pending.Command != update.Correlation.Command)
        { return; }
        deletingStack = null;
        if (!ReferenceEquals(boundPlayer, pending.Player) || update.Status != CommandStatus.Completed)
        { return; }
        feedback = "Stack cleared.";
        if (pending.Refocus)
        {
            focusCommand = pending.Command;
            map.Display = map.Display with { FollowActive = true };
        }
        map.Focus();
    }

    private void ChangeTerrain(bool repeat)
    {
        if (editor?.CanOpenClassicAction(DesktopWorldEditorAction.Terrain, presentation.Cursor) != true)
        { return; }
        if (!repeat)
        { editor.ResetTerrain(); }
        else if (editor.RepeatTerrain(presentation.Cursor))
        {
            feedback = $"Repeated terrain features at {presentation.Cursor.X}, {presentation.Cursor.Y}.";
            Refresh();
            map.Focus();
            return;
        }
        OpenEditor(null, DesktopWorldEditorAction.Terrain);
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
        { map.Focus(); }
    }
    private bool CurrentReference(DialogIdentity identity, EncyclopediaSubject subject) =>
        dialog.Model is { Submitted: false } displayed && displayed.Identity == identity
        && panel.View.Identity == identity.Client
        && panel.View.Command is { Status: CommandStatus.AwaitingInteraction, Interaction: { } interaction } command
        && command.Correlation == identity.Command && interaction.Id == identity.Interaction
        && interaction.Recipient == identity.Client.Participant && interaction.Observer == identity.Client.Observer
        && (ProductionDisplay.Reference(interaction.Spec, subject) is not null
            || EncyclopediaSubject.FromTarget(interaction.Spec.Target) == subject
            || subject.Kind == EncyclopediaSubjectKind.Advance && AudienceDisplay.Read(interaction.Spec)?.Advances.Any(a => a.Value == subject.Slot) == true);
    private void OpenEncyclopedia() => OpenEncyclopedia(null, null);
    private void RefreshEncyclopedia() => OpenEncyclopedia(encyclopediaInteraction, encyclopediaSubject, encyclopedia.SelectedCategory);
    private void OpenEncyclopediaReference(DialogIdentity identity, EncyclopediaSubject subject) => OpenEncyclopedia(identity, subject);
    private void OpenEncyclopedia(DialogIdentity? interaction, EncyclopediaSubject? subject, EncyclopediaKind? category = null, int? terrainSlot = null, string? fallbackFacts = null)
    {
        panel.Refresh();
        bool reference = interaction is not null && subject is not null && CurrentReference(interaction, subject);
        if (boundPlayer is null || !owner.Ready || owner.Stopped || pauseForControl
            || interaction is not null && !reference
            || !reference && (editor?.IsVisible == true || panel.View.Command?.Interaction is not null))
        { ConcealEncyclopedia(); return; }
        var product = reference ? ProductionDisplay.Reference(dialog.Model?.Spec, subject!) : null;
        if (product is null)
        {
            cityOpen = false;
            cityManagement.Close();
        }
        ConcealAdvisors();
        ConcealThrone();
        ConcealCredits();
        encyclopediaInteraction = interaction;
        encyclopediaSubject = subject;
        string? ruleDetails = interaction is not null && subject?.Kind == EncyclopediaSubjectKind.Advance
            ? AudienceDisplay.Read(dialog.Model?.Spec)?.Advances.FirstOrDefault(a => a.Value == subject.Slot)?.Reference : product ?? fallbackFacts ?? (wonderHelp ? encyclopedia.RuleReference :
                guideNotice is not null && TutorialGuide.Read(guideNotice) is { } guide && guide.Subject == subject ? guide.Reference : null);
        try
        {
            var pages = owner.PrepareEncyclopediaPages();
            if (pages is null)
            { encyclopedia.Reset("Civilopedia content is unavailable for this game.", ruleDetails); }
            else
            {
                encyclopediaObserver = pages.Observer;
                encyclopediaRevision = panel.View.Map?.Revision ?? panel.View.Units?.Observation.Revision;
                string? topic = terrainSlot is int terrain ? pages.Link(EncyclopediaKind.Terrain, terrain).TopicId : subject is null ? null : pages.Link(subject.Kind switch
                {
                    EncyclopediaSubjectKind.Advance => OpenCiv2.Formats.Content.EncyclopediaKind.Advance,
                    EncyclopediaSubjectKind.Unit => OpenCiv2.Formats.Content.EncyclopediaKind.Unit,
                    _ => subject.Slot >= 39 ? OpenCiv2.Formats.Content.EncyclopediaKind.Wonder : OpenCiv2.Formats.Content.EncyclopediaKind.Improvement
                }, subject.Slot).TopicId;
                if ((subject is not null || terrainSlot is not null) && topic is null)
                { encyclopedia.Reset("No Civilopedia entry is available for this subject.", ruleDetails); }
                else
                { encyclopedia.Open(pages, topic, category); }
            }
        }
        catch (Exception problem) { encyclopedia.Reset("Unable to load Civilopedia: " + problem.Message, ruleDetails); }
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
    private void NotifyExecutionBoundary()
    {
        if (owner is INetworkSetup network && dialog.IsVisible && dialog.TextEditor.IsVisible
            && dialog.Model is { Submitted: false } view && FoundingDisplay.Read(view.Spec)?.Settler != null
            && owner.Player?.Identity == view.Identity.Client)
        {
            network.NotifyExecutionBoundary(new(view.Identity.Command, view.Identity.Interaction, dialog.TextEditor.Text ?? ""));
        }
        else
        { owner.NotifyExecutionBoundary(); }
    }

    internal string? DisconnectReason { get; private set; }

    private bool EndDisconnectedSession()
    {
        if (!owner.Stopped || owner is not INetworkSetup { GameClosed: false, ConnectionFailure: { } reason })
        { return false; }

        // Do not acknowledge a timer window or resume a private decision
        // after losing its authority. The shell will dispose the session.
        DisconnectReason = reason;
        RefreshChat();
        RefreshVote();
        RefreshParley();
        panel.Refresh();
        automation?.Tick();
        return true;
    }

    public void Tick(bool resume = true)
    {
        if (saveLayer.IsVisible && owner is not INetworkSetup)
        {
            return;
        }

        RebindEditorPlayer();
        if (exportingWorld)
        {
            return;
        }

        NotifyExecutionBoundary();
        if (EndDisconnectedSession())
        { return; }
        CheckNetworkWindows();
        RefreshChat();
        RefreshVote();
        RefreshParley();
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
        NotifyExecutionBoundary();
        if (EndDisconnectedSession())
        { return; }
        CheckNetworkWindows();
        if (owner is HotseatDesktopGame { Decision: { } decision })
        { panel.Follow(decision.Correlation.Command); }
        panel.Refresh();
        if (pauseForControl && owner.Editor?.Status.ControlAvailable == true)
        {
            pauseForControl = false;
            feedback = "";
            editor!.Open(presentation.Cursor, controlOnly: !owner.Editor.Status.Available);
        }
        if (panel.View.Command is { } update)
        { ShowMapResult(update); }
        if (cityOpen && panel.View.Command is { Status: CommandStatus.Completed } completedCity &&
            ProductionAdviceDisplay.Read(completedCity.Result) is { } advice && advice.City == presentation.SelectedCity)
        { cityManagement.SetAdvice(advice); }
        ResumeAdvisorAction();
        CompleteAdvisor();
        // An automatic turn segment replaces the current receipt. Keep the
        // settled order observable for this binding across that transition.
        if (panel.View.Command is { Status: CommandStatus.Completed } action &&
            action.Committed.Any(e => e.Name is "unit-orders.completed" or "movement.completed" or "unit.move.completed"))
        {
            lastMovement = action;
        }

        if (panel.View.Command is { } completed && completed.Status.Terminal() && automation?.Retains(completed.Correlation.Command) != true)
        {
            owner.RetireCommand(completed.Correlation.Command);
            FinishStackDeletion(completed);
        }
        ResumeAdvisorSwitch();
        // The clock may have ended the player phase while the session
        // still accepts saves. Release the picker before submitting Advance.
        if (closeNetworkSave != null && (!owner.CanSave ||
            panel.View.SinglePlayer is { PlayerPhase: false, CanAdvance: true }))
        { closeNetworkSave(); }
        if (!saveLayer.IsVisible && !paused && !pauseForControl && editor?.IsVisible != true)
        { automation?.Tick(); }
        panel.Refresh();
        var play = panel.View.SinglePlayer;
        bool resumeView = !saveLayer.IsVisible && !paused && resume && !wonderMovie.IsVisible && !presentation.HasWonderMovie && !wonderHelp && !credits.IsVisible && !pauseForControl && editor?.IsVisible != true && !advisors.IsVisible;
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
            presentation.ZoomCity = presentation.PendingCity = null;
        }
        if (resumeView && play is { CanAct: true } && presentation.PendingCity is { } city)
        {
            bool zoom = presentation.ZoomCity == city;
            presentation.ZoomCity = presentation.PendingCity = null;
            if (panel.View.Cities?.Records.FirstOrDefault(c => c.Slot == city.Slot && c.Token == city.Token) is { } live)
            {
                presentation.SelectedCity = city;
                if (zoom)
                {
                    presentation.Cursor = live.Position;
                    map.Select(new(live.Position, MapPickKind.City));
                    map.Recenter(live.Position);
                    if (presentation.DisorderVisit == city)
                    { cityManagement.RequestGuide(city); }
                    cityManagement.BeginTurnVisit();
                    OpenCity();
                }
                else
                {
                    PrepareCity();
                }
            }
        }
        else if (resumeView && play is { CanAct: true } && cityOpen && presentation.SelectedCity is { } selectedCity
            && (cityDirty || owner.Player?.ObserveCity(selectedCity) is null)
            && panel.View.Cities?.Records.Any(value => value.Slot == selectedCity.Slot && value.Token == selectedCity.Token) == true)
        {
            if (panel.View.Command is { Status: CommandStatus.Failed or CommandStatus.Rejected } error)
            { feedback = FailureMessage(error); }
            // P06 relevant state changes require a new preparation on the command lane.
            // Painting and pure observation never schedule this operation.
            Issue(new(SinglePlayerSession.PrepareCity, new([new("city", new CommandValue.City(selectedCity))])));
        }
        else if (resumeView && play is { CanAct: true } && presentation.PendingShip is not null)
        {
            // Preserve older view state through authentication. Only a backed
            // negative launch or slot zero enters the automatic window.
            if (presentation.PendingShip is > 0 or <= -EntityLimits.Civilizations)
            {
                presentation.PendingShip = null;
            }
            Submit(SinglePlayerSession.Spaceship);
        }
        else if (!paused && (resumeView || !owner.Ready) && play is { CanAdvance: true, Stopped: false }
            && (!play.InputRequired || !play.PlayerPhase ||
                !cityOpen && !desk.IsVisible && !gameMenu.IsOpen && !encyclopedia.IsVisible && !finder.IsVisible &&
                presentation.Slide is null && map.CurrentFrame.Effects.Count == 0 &&
                boundPlayer is not null && Settings?.ReadOptions(boundPlayer)?.ResumeMovement == true))
        { Submit(SinglePlayerSession.Advance); }
        Refresh();
        map.AdvancePresentation(checked((long)SeamApp.Clock.Milliseconds));
    }
    private ulong slideSequence;
    private static string FailureMessage(CommandUpdate error) =>
        error.Result.FirstOrDefault(value => value.Name == "message")?.Value is CommandValue.Text explanation ? explanation.Value : error.Code switch
        {
            "city_too_small" => "Tax collectors and scientists require a city of size 5.",
            "invalid_city_name" => "Enter a city name with visible text and no control characters.",
            "worker_not_available" => "A citizen cannot work this tile.",
            "citizen_not_specialist" => "Select a specialist to change their role.",
            "city_not_available" => "This city is no longer available.",
            "caravan_home_fixed" => "A trade unit with a home city cannot change it.",
            "order_not_available" => "This unit cannot carry out that order here.",
            _ => error.Code
        };

    private MapObservation? WithTradeLinks(MapObservation? source)
    {
        if (source is null || boundPlayer is null || source.Identity != boundPlayer.Identity)
        { return source; }
        if (ReferenceEquals(source, tradeSource) && tradeOrigin == presentation.Cursor)
        { return tradeMap; }
        tradeSource = tradeMap = source;
        tradeOrigin = presentation.Cursor;
        tradeHint = null;
        if (source.Cities.FirstOrDefault(c => c.Position == tradeOrigin && c.Details?.Knowledge == CityKnowledge.Own) is { } city &&
            boundPlayer.ObserveTradePaths(new(city.Slot, city.Token), source.Revision) is { Count: > 0 } paths)
        {
            var names = paths.Where(p => p.Kind == MapPathKind.TradePartner)
                .Select(p => source.Cities.First(c => c.Position == p.Points.Last()).Name);
            var key = paths.Any(p => p.Kind == MapPathKind.TradeBonusSatisfied)
                ? paths.Any(p => p.Kind == MapPathKind.TradeBonusUnsatisfied) ? "Green link · Dashed gap" : "Green road link"
                : paths.Any(p => p.Kind == MapPathKind.TradeBonusUnsatisfied) ? "Dashed road gap" : "Partner only";
            tradeHint = $"Known trade · {string.Join(", ", names)} · {key}";
            tradeMap = source with { Annotations = (source.Annotations ?? MapAnnotations.Stock) with { Paths = paths }, Delta = null };
        }
        return tradeMap;
    }

    private void Refresh()
    {
        RefreshGraphics();
        RebindEditorPlayer();
        hotseatGate?.Refresh();
        if (controls.TryGetValue("cancel-load", out var cancelLoad))
        { cancelLoad.IsVisible = !owner.Ready; }
        if (boundPlayer is null)
        { DisableCommands(); music?.Refresh(false); ConcealGameMenu(); return; }
        panel.Refresh();
        var view = panel.View;
        // A worker change and the following city preparation are separate
        // commands. Keep the current city and backdrop steady between them.
        // A prompt, failure, loss of ownership or new binding still refreshes.
        if (cityOpen && cityManagement.AssigningWorkersIn is { } working && presentation.SelectedCity == working &&
            view.Command is { Status: CommandStatus.Pending, Interaction: null } && !owner.Stopped &&
            view.Map is { } published && published.Identity == map.Scene?.Map.Identity &&
            view.Cities?.Records.Any(c => c.Slot == working.Slot && c.Token == working.Token) == true)
        {
            return;
        }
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
        map.Show(WithTradeLinks(observedMap));
        if (!reboundMap && presentation.Following is { } step && step.Viewer == boundPlayer.Identity.Observer.Value &&
            before is not null && map.Scene is { } current && !cityOpen && !desk.IsVisible)
        {
            var movement = step.Move;
            // The U02 visibility decision can include one endpoint only. Follow
            // the disclosed unit, never a hidden continuation of its journey.
            bool Disclosed(MapScene scene, MapPoint point) => scene.Contains(point) && scene.InRegion(point) &&
                scene.Objects(point).Unit is { } shown && shown.Owner.Value == step.Owner &&
                (shown.Target is null || shown.Target == movement.Unit);
            bool ownMovement = step.Owner == step.Viewer;
            bool inspecting = lastActive == movement.Unit && lastActivePosition is { } prior && presentation.Cursor != prior;
            if (ownMovement ? CameraFollow.Local && map.Display.FollowActive && !inspecting : CameraFollow.Foreign)
            {
                if (Disclosed(current, movement.Destination))
                { map.Reveal(movement.Destination); }
                else if (Disclosed(before, movement.Origin))
                { map.Reveal(movement.Origin); }
            }
        }
        if (presentation.Slide is { } slide)
        {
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
        presentation.ClearSlide();
        if (reboundMap)
        { map.Recenter(presentation.Cursor); }
        if (focusCommand is { } requested && view.Command is { } receipt && receipt.Correlation.Command == requested
            && receipt.Status.Terminal())
        {
            focusCommand = null;
            var landing = receipt.Result.FirstOrDefault(r => r.Name == "landed")?.Value as CommandValue.Boolean;
            if (receipt.Status == CommandStatus.Completed && landing?.Value != false && play?.ActiveUnit is { } active && map.Scene?.Locate(active) is { } location)
            {
                unit = active;
                presentation.Cursor = location;
                map.Select(new(location, MapPickKind.Unit));
                map.Recenter(location);
                if (landing is not null)
                {
                    feedback = $"Paradrop completed at ({location.X}, {location.Y}).";
                }
            }
        }
        // A ship entering port can keep the same activation. Follow a moved
        // actor only if the cursor was still inspecting it when it moved.
        var activePosition = play?.ActiveUnit is { } actorTarget ? map.Scene?.Locate(actorTarget) : null;
        if (play is { CanAct: true, ActiveUnit: { } nextActive } &&
            (nextActive != lastActive || unit == nextActive && presentation.Cursor == lastActivePosition && activePosition != lastActivePosition) &&
            (positioned || !presentation.Restored || followSeatActivation) &&
            (owner is HotseatDesktopGame local ? local.MovingUnits : Settings?.ReadOptions(boundPlayer)?.MovementMode == MovementMode.MoveUnits) &&
            activePosition is { } nextPosition && !cityOpen && !desk.IsVisible)
        {
            unit = nextActive;
            presentation.Cursor = nextPosition;
            map.Select(new(nextPosition, MapPickKind.Unit));
            if (CameraFollow.Local)
            { map.Reveal(nextPosition); }
        }
        if (play?.CanAct == true)
        {
            followSeatActivation = false;
            lastActive = play.ActiveUnit;
            lastActivePosition = activePosition;
        }

        if (!positioned && owner.Ready && map.Bounds.Width > 0 && map.Bounds.Height > 0)
        {
            MapPoint? center = presentation.Restored ? presentation.Cursor
                : play?.ActiveUnit is { } initial && map.Scene?.Locate(initial) is { } activePoint ? activePoint
                : play?.Units.FirstOrDefault()?.Unit.Position ?? view.Cities?.Records.FirstOrDefault()?.Position;
            if (center is { } point)
            {
                Inspect(owner is INetworkSetup { Setup.RestoredCursor: not null } ? presentation.Cursor : point);
                map.Recenter(point);
                positioned = true;
            }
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
        var date = play is null ? null : Settings?.CalendarDate(boundPlayer, play.Year) ?? play.Year.ToString();
        status.Text = play is null ? "Preparing game…" : $"{play.RulerTitle} {play.Ruler} · {play.Civilization}\n" +
            $"Turn {play.Turn} · {date} · {play.Gold} gold · {play.Government.Name}\n" +
            $"Research: {play.Research.Name ?? "None"} ({play.Research.Progress}/{play.Research.Cost})";
        if (TimerText.Length != 0)
        { status.Text += "\n" + TimerText; }
        if (owner.RuleIdentity.CustomMode)
        {
            status.Text += "\nCustom rules: " + owner.RuleIdentity.BundleId;
        }

        selection.Text = $"Selected tile: {presentation.Cursor.X}, {presentation.Cursor.Y}" +
            (unit is { } selected && play?.Units.FirstOrDefault(value => value.Unit.Slot == selected.Slot && value.Unit.Token == selected.Token) is { } info
                ? $"\n{info.Name}: {info.HitPoints}/{info.MaximumHitPoints} hit points, {info.MovesLeft} movement remaining" : "");
        terrainWork = unit is { } workTarget ? Observe(() => owner.Player?.ObserveTerrainWorkChoices(workTarget)) : null;
        foreach (var job in LocalPlayCommands.WorkJobs)
        {
            var option = terrainWork?.Options.FirstOrDefault(value => value.Id == job.Id);
            var command = gameCommands["work." + job.Id];
            command.Hint = option?.Message;
            command.Allowed = option is { Rejection: null };
            command.Label = option?.Name ?? job.Name;
        }
        if (presentation.Interruption is { } stop)
        {
            presentation.Interruption = null;
            if (boundPlayer.Identity.Observer.Value == stop.Observer && !reboundMap)
            {
                feedback = stop.Reason;
            }
        }
        message.Text = owner.Stopped && owner is INetworkSetup { NetworkStatus: { } reason } ? reason
            : feedback.Length != 0 ? feedback : view.Command is { Status: CommandStatus.Failed or CommandStatus.Rejected } error
            ? FailureMessage(error)
            : owner is INetworkSetup { NetworkStatus: { } networkStatus } ? networkStatus
            : play?.Stopped == true ? "The game has stopped." : owner.Busy ? "Resolving command…" : "";
        RefreshSound(reboundMap);
        ShowBattles(reboundMap);
        RefreshNotices(view.Notices);
        var prepared = presentation.SelectedCity is { } own ? Observe(() => owner.Player?.ObserveCity(own)) : null;
        var report = prepared?.City;
        cityReport.Show(cityDirty ? null : report, icons, play: play);
        productionChoices = presentation.SelectedCity is { } productionTarget
            ? Observe(() => owner.Player?.ObserveProductionChoices(productionTarget)) : null;
        if (observationError is not null)
        { message.Text = observationError; }
        bool wasOpen = cityManagement.IsVisible;
        cityManagement.Show(report, cityOpen, play?.CanAct == true && !cityDirty, message.Text ?? "", productionChoices, icons, report is null ? null : owner.Player?.ObserveCityDetails(report.City),
            view.Command is { } running && !running.Status.Terminal() ? presentation.SelectedCity : null, play, view.Cities);
        bool worldAvailable = !wonderMovie.IsVisible && !credits.IsVisible && !cityManagement.IsVisible && !throne.IsVisible && !encyclopedia.IsVisible && !advisors.IsVisible && view.Command?.Interaction is null && editor?.IsVisible != true;
        if (!worldAvailable || owner.Stopped || hotseatGate?.IsVisible == true)
        {
            ClearTerrain();
        }

        main.IsEnabled = worldAvailable;
        if (!worldAvailable)
        {
            tools.IsVisible = false;
        }

        var options = worldAvailable && !owner.Stopped ? Settings?.ReadOptions(boundPlayer) : null;
        RefreshCommands(options, worldAvailable);
        controls["inspect-city"].IsEnabled = gameCommands["city.manage"].Enabled;
        if (options is null && optionPanel.IsVisible)
        { CloseOptions(); }
        if (options is not null && map.Display.Grid != options.Grid)
        { map.Display = map.Display with { Grid = options.Grid }; }
        if (finder.IsVisible && (!gameCommands["find"].Enabled || finderRevision != map.Scene!.Map.Revision))
        { CloseFinder(); }
        UpdateDesk();
        UpdateGuide(view.Notices, options?.Game.Tutorial == true && play?.CanAct == true && !desk.IsVisible &&
            !map.Targeting && !map.Dropping && !owner.Busy && !pauseForControl);
        if (play is not null)
        {
            var inspected = productionChoices;
            if (map.Selection is { Kind: MapPickKind.City } pick &&
                view.Cities?.Records.FirstOrDefault(c => c.Position == pick.Position) is { } city &&
                inspected?.City != new CityTarget(city.Slot, city.Token))
            {
                inspected = Observe(() => owner.Player?.ObserveProductionChoices(new(city.Slot, city.Token)));
            }

            turnStatus.Show(play, date!, view.Cities, presentation.Cursor, unit, options?.MovementMode ?? MovementMode.View, inspected, TimerText);
        }
        else
        {
            turnStatus.Clear();
        }

        map.SetNavigation(options is not null && !desk.IsVisible && !gameMenu.IsOpen && !pauseForControl && !finder.IsVisible && !optionPanel.IsVisible);
        map.SetActor(options?.MovementMode == MovementMode.MoveUnits && !desk.IsVisible && !gameMenu.IsOpen && !pauseForControl &&
            play is { CanAct: true, ActiveUnit: { } currentActor } &&
            play.Units.FirstOrDefault(u => u.Unit.Slot == currentActor.Slot && u.Unit.Token == currentActor.Token) is { MovesLeft: > 0 } acting
            ? (currentActor, acting.Unit.Position, acting.Domain, play.Observation.Revision) : null);
        if (options is not null && presentation.ParadropUnit is { } pendingDrop && map.CanStartDrop(pendingDrop) &&
            play!.Units.Any(u => u.Unit.Slot == pendingDrop && u.Paradrop))
        {
            map.StartDrop(options.ParadropRange);
        }

        var waiting = options is { EndOfTurn: true, ResumeMovement: false } && play is { CanAct: true, ActiveUnit: null };
        turnMessage.Text = map.Dropping ? map.TargetHint
            : map.Targeting ? "Go to — click a destination or press Esc to cancel"
            : !string.IsNullOrEmpty(message.Text) ? message.Text
            : guidePanel.IsVisible ? (waiting ? "End of turn  ·  " : "") + "Esc  ·  Dismiss tip"
            : map.Scene is not null && tradeHint is not null && !map.Display.Bare ? tradeHint
            : waiting ? "End of turn  ·  " + (view.Notices?.Items.LastOrDefault()?.Text ?? "Review your cities or finish the turn")
            : view.Command?.Interaction?.Spec.Prompt
            ?? view.Notices?.Items.LastOrDefault()?.Text ?? (play?.CanAct == true ? "Ready for orders" : "Waiting for turn");
        if (owner is SinglePlayerDesktopGame single && single.Editor.Status.Enabled)
        { turnMessage.Text = (single.Editor.InspectControl()?.Revealed == true ? "Cheat mode · Full map  ·  " : "Cheat mode  ·  ") + turnMessage.Text; }
        ToolTip.SetTip(turnMessage, turnMessage.Text);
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
        }
        var scenarioTask = (automation as IDesktopCombinedAutomation)?.ScenarioState;
        scenarioAutomationBar.IsVisible = scenarioTask is not null;
        scenarioAutomationStatus.Text = scenarioTask is null ? "" : scenarioTask.Status + " · " + scenarioTask.Detail;
        if (automation is null && owner.ScenarioScriptCount > 0)
        {
            automationStatus.Text = "Scenario scripts disabled · recovery game";
        }
        dialog.Refresh(map);
        dialog.IsEnabled = !encyclopedia.IsVisible;
        music?.Refresh(TopLevel.GetTopLevel(this) is not null && owner.Ready && !owner.Stopped
            && !dialog.PlayingMedia && !wonderMovie.Playing && !credits.IsVisible && !SeamApp.PreviewingMedia);
        refreshPlaylist?.Invoke();
        RefreshGameMenu();
    }
    private void RebindEditorPlayer()
    {
        if (owner.Editor is null || owner.Player is not { } current || ReferenceEquals(boundPlayer, current))
        { return; }
        // S03 changes control within the retained turn. Clear controller-owned displays,
        // not the cursor or the session's input continuation as at a hotseat handoff.
        presentation.ClearMovement();
        StopSound();
        reports.Clear();
        ClearNotices();
        ClearGuide();
        ClearTerrain();
        automation?.PlayerControlChanged();
        ConcealGameMenu();
        boundPlayer = current;
        previewCouncil = null;
        lastMovement = null;
        panel.Bind(current);
        editorMap = tradeSource = tradeMap = null;
        tradeOrigin = default;
        tradeHint = null;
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
    // Password changes keep the same authenticated player. Do not expose
    // their concealed map or observation while either secret field is active.
    public string Snapshot() => DisconnectReason is { } reason
        ? JsonSerializer.Serialize(new
        {
            kind = "network-disconnected",
            message = reason,
            play = panel.View.SinglePlayer,
            cities = panel.View.Cities,
            automation = automation?.State,
            scenarioAutomation = (automation as IDesktopCombinedAutomation)?.ScenarioState
        })
        : hotseatGate is { IsVisible: true } gate && owner is HotseatDesktopGame { PasswordChange: not null }
        ? JsonSerializer.Serialize(new
        {
            kind = "hotseat",
            handoff = gate.Title,
            handoffFocused = gate.IsKeyboardFocusWithin,
            handoffText = gate.Detail,
            handoffControls = gate.Controls.ToDictionary(item => item.Key, item => Box(item.Value)),
            ready = owner.Ready,
            play = (object?)null,
            cities = (object?)null,
            cursor = (object?)null,
            mapDrawn = false
        })
        : GameplaySnapshot();

    private string TimerText => (owner as HotseatDesktopGame)?.TimerText ?? (owner as INetworkSetup)?.TimerText ?? "";
    private string GameplaySnapshot() => JsonSerializer.Serialize(new
    {
        kind = owner is HotseatDesktopGame ? "hotseat" : owner is INetworkSetup ? "network" : "generated-single-player",
        handoff = hotseatGate?.IsVisible == true ? hotseatGate.Title : null,
        handoffFocused = hotseatGate?.IsKeyboardFocusWithin == true,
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
        lastMovement = boundPlayer is null ? null : lastMovement,
        audience = AudienceDisplay.Read(dialog.Model?.Spec),
        termsHelp = boundPlayer is not null && dialog.IsVisible && AudienceDisplay.Read(dialog.Model?.Spec) is not null ?
            dialog.GetLogicalDescendants().OfType<Button>().Where(b => AutomationProperties.GetAutomationId(b)?.StartsWith("dialog.about.", StringComparison.Ordinal) == true)
              .ToDictionary(b => AutomationProperties.GetAutomationId(b)!, b => Box(b)) : null,
        foreignHelp = dialog.ForeignHelp is { } help ? Box(help) : null,
        embassyCities = dialog.EmbassyCities is { } cities ? Box(cities) : null,
        embassyCity = dialog.EmbassyDetail?.Text,
        dialogHelp = boundPlayer is not null && dialog.IsVisible && dialog.Reference is { } linkButton ? Box(linkButton) : null,
        focusedReply = dialog.Choices.Where(item => item.Value.IsKeyboardFocusWithin).Select(item => (int?)item.Key).FirstOrDefault(),
        prompt = dialog.Model?.Spec.Prompt,
        dialogCaption = dialog.IsVisible ? dialog.Caption : null,
        visiblePrompt = dialog.IsVisible ? dialog.VisiblePrompt : null,
        message = message.Text,
        resynchronizationPending = owner is INetworkSetup { ResynchronizationPending: true },
        networkVote = owner is INetworkSetup votes ? new { votes.TimerSeconds, votes.Voting, votes.Question, votes.VoteNotice, votes.CurrentOptions } : null,
        turnTimer = boundPlayer is null ? null : TimerText,
        meeting = owner is INetworkSetup { Parley: { } parley } ? new
        {
            stage = parley.Stage.ToString(),
            parley.Balance,
            parley.Notice,
            draft = !string.IsNullOrEmpty(parleyInput?.Text),
            units = parley.Disclosed(OpenCiv2.Network.OfferKind.Units, true),
            cities = parley.Disclosed(OpenCiv2.Network.OfferKind.Cities, true)
        } : null,
        chat = owner is INetworkSetup { Chat: { } chat } ? new { chat.Open, chat.Unread, contacts = chat.Contacts().Count() } : null,
        strip = boundPlayer is null ? null : turnMessage.Text,
        battles = boundPlayer is not null ? reports.Select(Summary).ToArray() : null,
        environment = boundPlayer is not null && tools.IsVisible && map.Scene is { } observed && observed.Map.Identity == boundPlayer.Identity
            ? new
            {
                terrain = observed.Map.Tiles.Where(t => t.Terrain.HasValue).GroupBy(t => t.Terrain!.Value).ToDictionary(g => g.Key, g => g.Count()),
                pollution = observed.Map.Tiles.Count(t => t.Terrain.HasValue && (t.Improvements & MapFeatures.Pollution) != 0)
            } : null,
        cityNews = boundPlayer is not null && tools.IsVisible ? panel.View.Notices?.Items.Where(n => CityTurnDisplay.Read(n) != null).Select(n => new
        {
            n.Text,
            details = CityTurnDisplay.Read(n),
            zoom = noticeRows.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => AutomationProperties.GetAutomationId(b) == "notice.city." + n.Sequence) is { } link ? Box(link) : null
        }).ToArray() : null,
        locateSite = boundPlayer is not null && tools.IsVisible && noticeRows.GetLogicalDescendants().OfType<Button>()
            .FirstOrDefault(b => AutomationProperties.GetAutomationId(b)?.StartsWith("notice.site.", StringComparison.Ordinal) == true) is { } site ? Box(site) : null,
        locateBattle = boundPlayer is not null && tools.IsVisible && noticeRows.GetLogicalDescendants().OfType<Button>()
            .FirstOrDefault(b => AutomationProperties.GetAutomationId(b) == "notice.battle.0") is { } locate ? Box(locate) : null,
        lastSound = boundPlayer is null ? null : lastSound,
        reducedMotion = map.Display.ReducedMotion,
        followLocal = CameraFollow.Local,
        followForeign = CameraFollow.Foreign,
        mapNotices = boundPlayer is not null ? map.CurrentFrame.Notices.Count : 0,
        enemyPause = boundPlayer is not null && presentation.ShowingEnemyPause(boundPlayer.Identity.Observer.Value),
        impacts = boundPlayer is not null ? map.CurrentFrame.Effects.Select(e => e.Effect.Kind.ToString()).ToArray() : null,
        log = boundPlayer is not null && tools.IsVisible ? noticeLog : null,
        turnOptions = boundPlayer is not null && Settings?.ReadOptions(boundPlayer) is { } liveOptions ?
            new { liveOptions.Game.Wait, liveOptions.EndOfTurn, liveOptions.ResumeMovement } : null,
        cityDetails = cityManagement.IsVisible && presentation.SelectedCity is { } selected ? owner.Player?.ObserveCityDetails(selected) : null,
        city = presentation.SelectedCity is { } city ? owner.Player?.ObserveCity(city) : null,
        artwork = boundPlayer is null || selectedArt is null ? null : new { selectedArt.Sources, selectedArt.Diagnostics },
        mapDrawn = map.LastDraw is not null,
        mapFocused = map.IsKeyboardFocusWithin,
        cityOpen = cityManagement.IsVisible,
        creditsOpen = credits.IsVisible,
        creditPage = boundPlayer is not null && credits.IsVisible ? new
        {
            selection = credits.Selection,
            blocks = credits.Document?.Blocks.Count,
            openingText = credits.HasOpeningText,
            error = credits.Diagnostic,
            offset = credits.Scroll.Offset.Y,
            extent = credits.Scroll.Extent.Height,
            viewport = credits.Scroll.Viewport.Height,
            editions = credits.Editions.ToDictionary(p => p.Key, p => Box(p.Value)),
            close = Box(credits.Done)
        } : null,
        scoring = boundPlayer is not null && dialog.Model is { } question ? (object?)ScoreDisplay.Read(question.Spec) : null,
        spaceship = boundPlayer is not null ? dialog.Ship : null,
        throneOpen = throne.IsVisible,
        throneOffers = throne.IsVisible && boundPlayer is not null
            ? throne.Offers.ToDictionary(pair => pair.Key, pair => Box(pair.Value)) : null,
        throneRoom = boundPlayer is not null && throne.IsVisible ? throne.Presentation?.Room : null,
        encyclopediaOpen = encyclopedia.IsVisible,
        encyclopediaReference = encyclopedia.RuleReference,
        encyclopediaTopic = encyclopedia.Page?.Topic.Id,
        encyclopediaTree = encyclopedia.TreeVisible,
        encyclopediaSelection = boundPlayer is not null && encyclopedia.IsVisible && encyclopedia.Page is { } article
            ? new
            {
                article.Topic.Kind,
                article.Topic.RuleSlot,
                article.Topic.Name,
                category = encyclopedia.SelectedCategory,
                offset = ((ScrollViewer)encyclopedia.Controls["article"]).Offset.Y,
                selected = ((ListBox)encyclopedia.Controls["topics"]).SelectedIndex,
                count = encyclopedia.VisibleTopics.Count,
                description = article.Description is not null
            } : null,
        encyclopediaControls = boundPlayer is not null && encyclopedia.IsVisible ? encyclopedia.Controls.ToDictionary(x => x.Key, x => Box(x.Value)) : null,
        encyclopediaLinks = boundPlayer is not null && encyclopedia.IsVisible ? encyclopedia.GetLogicalDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible && AutomationProperties.GetAutomationId(b) is string id &&
                (id.StartsWith("encyclopedia.link.", StringComparison.Ordinal) || id.StartsWith("encyclopedia.branch.", StringComparison.Ordinal)))
            .Select(b => new { id = AutomationProperties.GetAutomationId(b), bounds = Box(b) }).ToArray() : null,
        advisorsOpen = advisors.IsVisible,
        treasury = boundPlayer is not null && advisors.IsVisible && advisors.Report is TradeAdvisorReport trade
            ? new { trade.Tax, trade.Science, trade.Upkeep } : null,
        advisorRows = boundPlayer is not null && advisors.IsVisible && advisors.Report is not null
            ? advisors.VisibleRows.Select(row => new { row.Key, row.Name, row.Detail, row.Era, row.Rank }).ToArray() : null,
        defenseActions = advisors.IsVisible && boundPlayer is not null && advisors.Report is MilitaryReport or MilitaryLossReport or CasualtyReport ? advisors.GetLogicalDescendants().OfType<Button>()
            .Where(b => AutomationProperties.GetAutomationId(b) is string id && (id == "advisors.compare" || id.StartsWith("advisors.location.", StringComparison.Ordinal)))
            .ToDictionary(b => AutomationProperties.GetAutomationId(b)!, b => Box(b)) : null,
        researchGoals = advisors.IsVisible && boundPlayer is not null && advisors.GetLogicalDescendants().OfType<Button>()
            .FirstOrDefault(b => AutomationProperties.GetAutomationId(b) == "advisors.research-goals") is { } goals ? Box(goals) : null,
        supplySearch = advisors.IsVisible && boundPlayer is not null && advisors.GetLogicalDescendants().OfType<Button>()
            .FirstOrDefault(b => AutomationProperties.GetAutomationId(b) == "advisors.supply-search") is { } searchAction ? Box(searchAction) : null,
        advisorCities = advisors.IsVisible && boundPlayer is not null ? advisors.GetLogicalDescendants().OfType<Button>()
            .Where(b => AutomationProperties.GetAutomationId(b)?.StartsWith("advisors.city.", StringComparison.Ordinal) == true)
            .ToDictionary(b => AutomationProperties.GetAutomationId(b)!, b => Box(b)) : null,
        advisorPrepared = advisors.IsVisible && advisors.Report is not null,
        advisorKind = advisors.IsVisible ? (AdvisorKind?)advisors.Kind : null,
        editorOpen = editor?.IsVisible == true,
        editorHeading = editor?.IsVisible == true ? editor.Heading : null,
        editorConfirming = editor?.Confirming == true,
        civilizationDetails = editor?.CivilizationDetails,
        tribeDetails = editor?.TribeDetails,
        scenarioDetails = editor?.ScenarioDetails,
        objectDetails = editor?.ObjectDetails,
        objectActions = editor?.Controls["actions"] is WrapPanel { IsEffectivelyVisible: true } list ?
            list.Children.OfType<RadioButton>().ToDictionary(b => b.Content!.ToString()!, b => Box(b)) : null,
        terrainFeatures = editor?.TerrainFeatures,
        editorTechnology = editor?.Technology,
        editorStatus = editor?.IsVisible == true ? editor.ActionStatus : null,
        creationDraft = editor?.IsVisible == true && editor.TypeCount is { } count
            ? new { types = count, feedback = editor.CreationFeedback } : null,
        editorView = owner is SinglePlayerDesktopGame local && boundPlayer is not null && owner.Ready
            && local.Editor.InspectControl() is { } control
            ? new { control.Revealed, control.ViewCivilization, control.LocalHuman, control.PlayerActive } : null,
        editMode = owner is SinglePlayerDesktopGame game && boundPlayer is not null && owner.Ready
            ? new { game.Editor.Status.Enabled, game.Editor.Status.EverCheated } : null,
        editorTile = editor?.IsVisible == true ? editor.Inspection : null,
        editorControls = editor?.Controls.ToDictionary(item => item.Key, item => Box(item.Value)),
        cityDetail = cityManagement.IsVisible ? cityManagement.Controls.FirstOrDefault(pair => pair.Value is TabItem { IsSelected: true }).Key : null,
        cityHeading = cityManagement.Heading,
        cityFeedback = cityManagement.Feedback,
        cityExitAction = cityManagement.IsVisible ? cityManagement.ExitAction : null,
        productionAdvice = boundPlayer is not null && cityManagement.IsVisible ? cityManagement.Advice : null,
        workTile = cityManagement.WorkTile,
        panorama = cityManagement.IsVisible && cityManagement.Panorama is { } viewCity
            ? new { offset = viewCity.Offset, close = Box(viewCity.ReturnButton) } : null,
        cityFocus = cityManagement.IsVisible ? cityManagement.Controls.FirstOrDefault(pair => pair.Value.IsKeyboardFocusWithin).Key : null,
        cityControls = cityManagement.Controls.ToDictionary(item => item.Key, item => Box(item.Value)),
        menu = MenuSnapshot(),
        commandState = gameCommands.ToDictionary(pair => pair.Key, pair => new
        {
            enabled = boundPlayer is not null && pair.Value.Enabled,
            visible = boundPlayer is not null && pair.Value.Visible
        }),
        savePicker = saveLayer.IsVisible ? new { message = saveMessage, pathFocused = saveControls.GetValueOrDefault("path")?.IsKeyboardFocusWithin, controls = saveControls.ToDictionary(x => x.Key, x => Box(x.Value)) } : null,
        findResults = finder.IsEffectivelyVisible ? knownCities.Items.Cast<string>().ToArray() : null,
        playlist = refreshPlaylist is not null && optionPanel.IsEffectivelyVisible && boundPlayer is not null && owner.Music is { } playerMusic ?
            new { focus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement()?.GetType().Name, selected = playerMusic.SelectedTrack, enabled = playerMusic.Enabled, status = playerMusic.Status, tracks = playerMusic.Tracks.Select(t => t.Number).ToArray() } : null,
        optionFields = boundPlayer is not null && optionPanel.IsEffectivelyVisible ?
            optionPanel.GetLogicalDescendants().OfType<Control>().Where(c => AutomationProperties.GetAutomationId(c)?.StartsWith("options.", StringComparison.Ordinal) == true || AutomationProperties.GetAutomationId(c) is "hotseat.confirm" or "hotseat.decline" or "network.profile.close")
                .ToDictionary(c => AutomationProperties.GetAutomationId(c)!, c => new { box = Box(c), value = (c as CheckBox)?.IsChecked }) : null,
        market = boundPlayer is not null && optionPanel.IsEffectivelyVisible &&
            optionPanel.Children.OfType<TextBlock>().FirstOrDefault(t => AutomationProperties.GetAutomationId(t) == "city.demand") is { } marketDemand
            ? new { name = deskHeading.Text, demand = marketDemand.Text } : null,
        optionsOpen = optionPanel.IsEffectivelyVisible,
        wonderSkip = boundPlayer is not null && wonderMovie.IsVisible && wonderMovie.Skip.IsVisible ? Box(wonderMovie.Skip) : null,
        wonderFrames = boundPlayer is not null && wonderMovie.IsVisible ? wonderMovie.Frames : 0,
        wonderStatus = boundPlayer is not null && wonderMovie.IsVisible ? wonderMovie.Status : null,
        wonderContinue = boundPlayer is not null && wonderMovie.IsVisible ? Box(wonderMovie.Continue) : null,
        wonderPlaying = boundPlayer is not null && wonderMovie.IsVisible ? wonderMovie.Notice?.Wonder : null,
        wonderChoice = boundPlayer is not null && optionPanel.IsEffectivelyVisible ? optionPanel.GetLogicalDescendants().OfType<Button>().Where(b => AutomationProperties.GetAutomationId(b) == "wonder.play").Select(b => Box(b)).FirstOrDefault() : null,
        mode = boundPlayer is { } player && main.IsEffectivelyEnabled ? Settings?.ReadOptions(player)?.MovementMode.ToString() : null,
        targeting = boundPlayer is null ? null : map.TargetSnapshot,
        terrainOnly = boundPlayer is not null && map.Display.Bare,
        tradePaths = boundPlayer is null ? null : map.Scene?.Annotations.Paths?.Select(path =>
            new { kind = path.Kind.ToString(), points = path.Points.ToArray() }).ToArray(),
        radiusShown = boundPlayer is not null && map.Display.CityRadius,
        ownershipShown = boundPlayer is not null && map.Display.Ownership,
        gridShown = boundPlayer is not null && map.Display.Grid,
        camera = boundPlayer is null ? (MapCamera?)null : map.Camera,
        overview = boundPlayer is not null && map.Scene is { } currentMap
            ? new { bounds = Box(turnStatus.Overview), currentMap.Map.Width, currentMap.Map.Height, currentMap.Map.Flat } : null,
        researchGuide = boundPlayer is not null && dialog.IsVisible &&
            dialog.GetLogicalDescendants().OfType<DockPanel>().Any(p => AutomationProperties.GetAutomationId(p) == "guide.research" && p.IsEffectivelyVisible),
        tutorialGuide = boundPlayer is not null && guidePanel.IsEffectivelyVisible && guideNotice is { } shown &&
            guideHelp is not null && guideDismiss is not null ? new
            {
                shown.Sequence,
                shown.Text,
                subject = TutorialGuide.Read(shown)?.Subject,
                help = Box(guideHelp),
                dismiss = Box(guideDismiss)
            } : null,
        unitHelp = boundPlayer is not null && turnStatus.UnitHelp.IsVisible ? Box(turnStatus.UnitHelp) : null,
        inspectedSubject = boundPlayer is not null ? turnStatus.Subject : null,
        inspectedArtwork = boundPlayer is not null && turnStatus.HasArtwork,
        worldMap = boundPlayer is not null ? Box(map) : null,
        controls = controls.ToDictionary(item => item.Key, item => Box(item.Value)),
        councilPage = boundPlayer is not null && dialog.Council is { } council ? new { council.Chapter, council.Caption } : null,
        councilControls = boundPlayer is not null && dialog.Council is { } bench ? bench.GetLogicalDescendants().OfType<Button>()
            .Where(b => AutomationProperties.GetAutomationId(b)?.StartsWith("council.", StringComparison.Ordinal) == true)
            .ToDictionary(b => AutomationProperties.GetAutomationId(b)!, b => Box(b)) : null,
        discoveries = boundPlayer is not null && (tools.IsVisible || dialog.IsVisible) ?
            (dialog.IsVisible ? (Control)dialog : noticeRows).GetLogicalDescendants().OfType<AdvanceCard>()
                .Select(c => new { c.Info.Subject, c.Info.Name, help = Box(c.Help), reference = c.Details.IsVisible ? c.Details.Text : null }).ToArray() : null,
        caravan = boundPlayer is not null && dialog.IsVisible ? CaravanDisplay.Read(dialog.Model?.Spec) : null,
        governmentDecision = boundPlayer is not null && dialog.IsVisible ? GovernmentDisplay.Read(dialog.Model?.Spec) : null,
        rateDraft = boundPlayer is not null && dialog.IsVisible ? RateDisplay.Read(dialog.Model?.Spec) : null,
        mission = boundPlayer is not null && dialog.IsVisible ? MissionDisplay.Read(dialog.Model?.Spec) : null,
        productHelp = dialog.ProductHelp.ToDictionary(item => item.Key, item => Box(item.Value)),
        restrictions = dialog.BlockedProducts is { } unavailable ? new { box = Box(unavailable), open = unavailable.IsExpanded } : null,
        choices = dialog.Choices.ToDictionary(item => item.Key, item => Box(item.Value)),
        founding = boundPlayer is not null && dialog.ShowingSettlement,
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
