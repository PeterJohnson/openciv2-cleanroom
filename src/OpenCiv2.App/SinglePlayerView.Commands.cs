using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private enum CommandGroup { Session, World, Turn, Movement, Orders, Terrain, Production, Reports, Map, Automation }

    private sealed class DesktopCommand(CommandGroup group, string label, Action execute)
    {
        public CommandGroup Group { get; } = group;
        public string Label { get; set; } = label;
        public Action Execute { get; } = execute;
        public bool Allowed { get; set; }
        public bool Enabled { get; set; }
        public bool Visible { get; set; } = true;
        public bool? Checked { get; set; }
        public string? Hint { get; set; }
    }

    private readonly Dictionary<string, DesktopCommand> gameCommands = new(StringComparer.Ordinal);

    private void RegisterCommands(Action? newGame, Action? loadGame, Func<string, bool>? saveExists)
    {
        void Register(CommandGroup group, string id, string label, Action execute) =>
            gameCommands.Add(id, new(group, label, execute));

        Register(CommandGroup.Turn, "end", "End turn", () =>
        {
            // The submitting button becomes disabled while the turn resolves.
            // Leave the next arrow with the map, not the first menu heading.
            map.Focus();
            Submit(SinglePlayerSession.EndTurn);
        });
        string[] directions = ["NE", "E", "SE", "S", "SW", "W", "NW", "N"];
        for (int i = 0; i < directions.Length; ++i)
        {
            int direction = i;
            Register(CommandGroup.Movement, "move." + i, directions[i], () => UnitCommand(PlayerMovementCommands.Move, new NamedValue("direction", new CommandValue.Integer(direction))));
        }
        foreach (var job in LocalPlayCommands.WorkJobs)
        {
            int id = job.Id;
            Register(CommandGroup.Terrain, "work." + id, job.Name,
                () => UnitCommand(SinglePlayerSession.Work, new NamedValue("job", new CommandValue.Integer(id))));
        }
        foreach (var (name, title) in new[] { (SinglePlayerSession.Found, "Build city"), (SinglePlayerSession.Wait, "Wait"),
            (SinglePlayerSession.Fortify, "Fortify"), (SinglePlayerSession.Sleep, "Sleep"), (SinglePlayerSession.Home, "Home"),
            (SinglePlayerSession.Automate, "Automate"), (SinglePlayerSession.Pillage, "Pillage"),
            (PlayerMovementCommands.Skip, "Skip turn"),
            (SinglePlayerSession.Unload, "Unload"), (SinglePlayerSession.Airlift, "Airlift") })
        { Register(CommandGroup.Orders, name, title, () => UnitCommand(name)); }
        Register(CommandGroup.Orders, SinglePlayerSession.Disband, "Disband", DisbandSelection);
        Register(CommandGroup.Orders, SinglePlayerSession.Select, "Activate…", () => ActivateStack(false));
        Register(CommandGroup.Orders, "goto", "Go to city…", () => UnitCommand(LocalGameplaySession.GotoCity));
        Register(CommandGroup.Orders, "paradrop", "Paradrop…", () => UnitCommand(LocalGameplaySession.BeginParadrop));
        foreach (var (name, title) in new[] { (SinglePlayerSession.EditRates, "Tax rates"), (SinglePlayerSession.Revolution, "Revolution"),
            (SinglePlayerSession.ResearchGoal, "Research goal"), (SinglePlayerSession.ViewScore, "Score"),
            (SinglePlayerSession.History, "History"), (SinglePlayerSession.Hall, "Hall of Fame"),
            (SinglePlayerSession.Foreign, "Foreign Minister"), (SinglePlayerSession.Council, "High Council"),
            (SinglePlayerSession.Spaceship, "Spaceship"), (SinglePlayerSession.Commodities, "Commodities"),
            (SinglePlayerSession.Retire, "Retire") })
        { Register(CommandGroup.Reports, name, title, () => Submit(name)); }
        Register(CommandGroup.Session, SinglePlayerSession.Quit, "Quit game", QuitGame);
        Register(CommandGroup.Reports, "throne", "Throne room…", OpenThrone);
        Register(CommandGroup.Reports, "music.pick", "Pick music…", PickMusic);
        if (SeamApp.StockMedia is not null)
        { Register(CommandGroup.Reports, "media", "Media…", () => SeamApp.ShowMedia(this)); }
        Register(CommandGroup.Reports, "credits", "About…", OpenCredits);
        Register(CommandGroup.Reports, "encyclopedia", "Civilopedia…", OpenEncyclopedia);
        if (owner is INetworkSetup network)
        {
            Register(CommandGroup.Session, "password", "Change password…", async () => await ChangeNetworkPassword(network));
            Register(CommandGroup.Session, "timer", "Change timer…", () => EditNetworkSettings(network, true));
            Register(CommandGroup.Session, "options.multiplayer", "Multiplayer options…", () => EditNetworkSettings(network, false));
            Register(CommandGroup.Session, "network.sync", "Resynchronize players", () =>
            {
                feedback = !network.Resynchronize() ? "Could not send the current world."
                    : network.ResynchronizationPending ? "Players will resynchronize when everyone finishes moving."
                    : "Sent current world to players.";
                Refresh();
            });
            Register(CommandGroup.Session, "network.transfer", "End turn, transfer host and leave", () =>
            {
                if (network.ScheduleTransfer())
                {
                    map.Focus();
                    Submit(SinglePlayerSession.EndTurn);
                }
            });
            Register(CommandGroup.Reports, "chat", "Chat…", OpenChat);
        }
        Register(CommandGroup.Reports, "advisors", "Advisors…", () => OpenAdvisor(AdvisorKind.CityStatus));
        Register(CommandGroup.Production, "city.prepare", "Refresh selected city", PrepareCity);
        foreach (var (name, title) in new[] { (SinglePlayerSession.ChooseProduction, "Change production"), (SinglePlayerSession.Buy, "Buy production"),
            (SinglePlayerSession.ProductionAdvice, "Production advice") })
        { Register(CommandGroup.Production, name, title, () => CityCommand(name)); }
        Register(CommandGroup.Map, LocalGameplaySession.FocusPieces, "Move pieces", () => ChangeMapMode(true));
        Register(CommandGroup.Map, LocalGameplaySession.ViewPieces, "View pieces", () => ChangeMapMode(false));
        Register(CommandGroup.Map, "map.arrange", "Arrange windows", ArrangeMap);
        Register(CommandGroup.Map, "map.in", "Zoom in", () => map.Preset(map.Camera.Zoom * 1.25));
        Register(CommandGroup.Map, "map.out", "Zoom out", () => map.Preset(map.Camera.Zoom / 1.25));
        Register(CommandGroup.Map, "map.max", "Maximum", () => map.Preset(3));
        Register(CommandGroup.Map, "map.standard", "Standard", () => map.Recenter(presentation.Cursor, 1));
        Register(CommandGroup.Map, "map.medium", "Medium", () => map.Preset(0.625));
        Register(CommandGroup.Map, "map.min", "Minimum", () => map.Preset(0.25));
        Register(CommandGroup.Map, "map.grid", "Toggle grid", ToggleGrid);
        Register(CommandGroup.Map, "map.bare", "Show hidden terrain", ShowTerrain);
        Register(CommandGroup.Map, "map.center", "Center map", CenterMap);
        Register(CommandGroup.World, "locate", "Center on selected unit", Locate);
        Register(CommandGroup.World, "city.manage", "Manage selected city…", OpenCity);
        Register(CommandGroup.World, "find", "Find city…", FindCity);
        Register(CommandGroup.World, "options.game", "Game options", () => EditOptions(OptionGroup.Game));
        Register(CommandGroup.World, "options.graphics", "Graphics", () => EditOptions(OptionGroup.Graphics));
        Register(CommandGroup.World, "options.messages", "City reports", () => EditOptions(OptionGroup.Messages));
        if (saveExists is not null && owner.ManualSave is not null)
        {
            Register(CommandGroup.Session, "save-as", "Save game…", () => ChooseSave(saveExists));
        }

        Register(CommandGroup.Session, "save", "Quick save", Save);
        if (owner.NativeSavePath is not null && owner.NativeSavePath != owner.SavePath)
        { Register(CommandGroup.Session, "save-native", "Save native game", () => SaveNative(owner)); }
        if (owner is HotseatDesktopGame or INetworkSetup)
        {
            Register(CommandGroup.Session, "profile", "Game profile", () =>
            {
                var hotseat = owner as HotseatDesktopGame;
                var prefix = hotseat != null ? "hotseat" : "network";
                var text = hotseat?.Profile() ?? (owner as INetworkSetup)?.Profile();
                if (text == null)
                { return; }
                CloseOptions();
                deskHeading.Text = "Game profile";
                var profile = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
                AutomationProperties.SetAutomationId(profile, prefix + ".profile");
                optionPanel.Children.Add(profile);
                if (hotseat != null)
                {
                    var roster = new StackPanel();
                    AutomationProperties.SetAutomationId(roster, "hotseat.roster");
                    foreach (var seat in hotseat.ProfileRoster())
                    {
                        var row = new Grid { ColumnDefinitions = new("*,90"), Background = seat.Current ? DesktopTheme.Highlight : DesktopTheme.Cream };
                        var ink = seat.Current ? DesktopTheme.Cream : DesktopTheme.Ink;
                        CityOverview.Place(row, new TextBlock { Text = seat.Name, TextWrapping = TextWrapping.Wrap, Foreground = ink, Margin = new(6, 3) }, 0, 0);
                        CityOverview.Place(row, new TextBlock { Text = seat.Current ? "Your turn" : seat.Control, Foreground = ink, Margin = new(6, 3) }, 1, 0);
                        roster.Children.Add(row);
                    }
                    optionPanel.Children.Add(CityOverview.Panel("Civilizations", roster));
                }
                var close = new Button { Content = "Close profile" };
                AutomationProperties.SetAutomationId(close, prefix + ".profile.close");
                close.Click += (_, _) => { if (optionPanel.Children.Contains(close)) { CloseOptions(); } };
                optionPanel.Children.Add(close);
                optionPanel.IsVisible = true;
                UpdateDesk();
                optionPanel.BringIntoView();
            });
        }
        if (owner is HotseatDesktopGame passwords)
        {
            Register(CommandGroup.Session, "exit-hotseat", "Quit hotseat game…", () => ConfirmHotseat(passwords, true));
            Register(CommandGroup.Session, "toggle-mode", "Toggle cheat mode…", () => ConfirmHotseat(passwords, false));
            Register(CommandGroup.Session, "timer", "Change timer…", () =>
            {
                if (passwords.Game.CanChangeTimer)
                { passwords.Game.BeginTimerChange(); Refresh(); }
            });
            Register(CommandGroup.Session, "options.multiplayer", "Hotseat options", () => EditOptions(OptionGroup.Multiplayer));
            Register(CommandGroup.Session, "join", "Join game…", () =>
            {
                if (passwords.Game.CanJoin)
                { passwords.Game.BeginJoin(); Refresh(); }
            });
            Register(CommandGroup.Session, "password", "Change password…", () => { passwords.BeginPasswordChange(); Refresh(); });
        }
        if (loadGame is not null)
        {
            Register(CommandGroup.Session, "load-game", "Load game…", loadGame);
        }

        if (newGame is not null)
        { Register(CommandGroup.Session, "new-game", "New / load game…", newGame); }
        Register(CommandGroup.Automation, "script.start", "Start script", () => { automation?.Start(); Refresh(); });
        Register(CommandGroup.Automation, "script.pause", "Pause script", () => { automation?.TogglePause(); Refresh(); });
        Register(CommandGroup.Automation, "script.cancel", "Cancel script", () => { automation?.Cancel(); Refresh(); });
        Register(CommandGroup.Automation, "scenario-script.pause", "Pause scenario scripts", () => { (automation as IDesktopCombinedAutomation)?.ToggleScenarioPause(); Refresh(); });
        Register(CommandGroup.Automation, "scenario-script.cancel", "Cancel scenario scripts", () => { (automation as IDesktopCombinedAutomation)?.CancelScenarios(); Refresh(); });
        if (owner.Editor is not null)
        {
            Register(CommandGroup.Session, "editor", "Edit world…", OpenEditor);
            Register(CommandGroup.Session, "cancel-control-pause", "Cancel pause", () => { pauseForControl = false; feedback = ""; Refresh(); });
        }
    }

    private void DisableCommands()
    {
        foreach (var (id, command) in gameCommands)
        {
            command.Enabled = false;
            if (controls.TryGetValue(id, out var control))
            {
                control.IsEnabled = false;
            }
        }
    }

    private bool CityDisbandMode(LocalOptions? options) => options?.MovementMode == MovementMode.View
        && owner is SinglePlayerDesktopGame { Editor.Status.Enabled: true };

    private void DisbandSelection()
    {
        if (boundPlayer is not null && CityDisbandMode(Settings?.ReadOptions(boundPlayer)))
        {
            var tile = owner.Editor!.Inspect(presentation.Cursor);
            if (tile is { Units.Count: 0, Cities.Count: 1 })
            {
                Submit(LocalGameplaySession.DisbandCity, new NamedValue("city", new CommandValue.City(tile.Cities[0].Target)));
                return;
            }
            if (tile is null || !tile.Units.Any(u => u.Target == unit))
            { feedback = "Select an owned unit or an unoccupied city."; Refresh(); return; }
        }
        UnitCommand(SinglePlayerSession.Disband);
    }

    private void RefreshCommands(LocalOptions? options, bool worldAvailable)
    {
        var play = panel.View.SinglePlayer;
        var canDrop = play?.ActiveUnit is { } actor && play.Units.Any(u => u.Unit.Slot == actor.Slot && u.Unit.Token == actor.Token && u.Paradrop);
        bool acting = worldAvailable && play?.CanAct == true;
        var task = automation?.State;
        var scenario = (automation as IDesktopCombinedAutomation)?.ScenarioState;
        var seats = owner as HotseatDesktopGame;
        bool local = seats is { Stopped: false } && seats.Game.CanSave && boundPlayer is not null;
        bool ready = owner.Ready && !owner.Stopped && !pauseForControl;
        bool switchAdvisor = ready && CanSwitchAdvisor;
        foreach (var (id, command) in gameCommands)
        {
            command.Visible = command.Group switch
            {
                // P05 and classic-compatibility.json, Combined Arms slot 13.
                CommandGroup.Orders when id == "paradrop" => canDrop || play?.Research.Discovered.Any(a => a.Id == 13) == true,
                CommandGroup.Automation => id.StartsWith("scenario-script.", StringComparison.Ordinal)
                    ? scenario is not null : task is not null || owner.ScenarioScriptCount > 0,
                _ => id != "cancel-control-pause" || pauseForControl
            };
            command.Enabled = command.Group switch
            {
                CommandGroup.Session => id switch
                {
                    "network.sync" => acting && ready && owner is INetworkSetup { CanResynchronize: true },
                    "network.transfer" => acting && ready && owner is INetworkSetup { CanTransfer: true },
                    SinglePlayerSession.Quit => CanQuit,
                    "save-as" => (owner.CanSave || owner.CanSaveNative) && editor?.ContentSessionOpen != true,
                    "save" => owner.CanSave && editor?.ContentSessionOpen != true,
                    "save-native" => owner.CanSaveNative && editor?.ContentSessionOpen != true,
                    "new-game" or "load-game" => owner.Ready && (!owner.Busy || owner.CanSave) && editor?.ContentSessionOpen != true,
                    "profile" when owner is INetworkSetup => ready,
                    "exit-hotseat" or "profile" => local,
                    "toggle-mode" => local && seats!.Game.ModeStatus(boundPlayer!) is not null,
                    "password" => owner is INetworkSetup ? ready && owner.CanSave : local && seats!.CanSave,
                    "timer" when owner is INetworkSetup multiplayer => ready && multiplayer.CanPropose,
                    "options.multiplayer" when owner is INetworkSetup setup => ready && setup.CanEditOptions,
                    "timer" => seats is { Stopped: false } && seats.Game.CanChangeTimer,
                    "join" => seats is { Stopped: false } && seats.Game.CanJoin,
                    "options.multiplayer" => options?.Multiplayer is not null,
                    "editor" => ready && editor?.IsVisible != true,
                    "cancel-control-pause" => pauseForControl,
                    _ => false
                },
                CommandGroup.World => worldAvailable && id switch
                {
                    "find" => options is not null && map.Scene is not null,
                    "locate" => unit is not null,
                    "city.manage" => acting && presentation.SelectedCity is not null,
                    "options.game" or "options.graphics" or "options.messages" => options is not null,
                    _ => ready && acting
                },
                CommandGroup.Reports when id == "chat" => ready,
                CommandGroup.Reports when id == "throne" => seats is null && ready && acting,
                CommandGroup.Reports when id == SinglePlayerSession.Spaceship => ready && acting && options?.ShipsAllowed == true,
                CommandGroup.Reports when IsAdvisorCommand(id) => ready && acting || switchAdvisor,
                CommandGroup.Reports => ready && acting && (id != SinglePlayerSession.Revolution || play!.CanRevolt),
                CommandGroup.Production => acting && presentation.SelectedCity is not null,
                CommandGroup.Orders when id == "paradrop" => acting && canDrop && play!.ActiveUnit == unit && options?.MovementMode == MovementMode.MoveUnits,
                CommandGroup.Orders when id == SinglePlayerSession.Disband && CityDisbandMode(options) =>
                    acting && owner.Editor!.Inspect(presentation.Cursor) is { } tile
                    && (tile is { Units.Count: 0, Cities.Count: 1 } || tile.Units.Any(u => u.Target == unit)),
                CommandGroup.Orders when id == SinglePlayerSession.Select => acting && StackActor(false) is not null,
                CommandGroup.Movement or CommandGroup.Orders when play?.ActiveUnit is null =>
                    acting && id == SinglePlayerSession.Disband && unit is not null,
                CommandGroup.Movement or CommandGroup.Orders => acting && unit is { } target &&
                    (id != PlayerMovementCommands.Skip || play!.Units.Any(u => u.Unit.Slot == target.Slot && u.Unit.Token == target.Token && u.MovesLeft > 0)),
                CommandGroup.Terrain => acting && play?.ActiveUnit is not null && terrainWork?.Ready == true && command.Allowed,
                CommandGroup.Map => worldAvailable && map.Scene is not null && id switch
                {
                    LocalGameplaySession.FocusPieces or LocalGameplaySession.ViewPieces => acting,
                    "map.grid" => options is not null,
                    _ => true
                },
                CommandGroup.Turn => acting,
                CommandGroup.Automation => id switch
                {
                    "script.start" => task?.CanStart == true,
                    "script.pause" => task?.CanPause == true,
                    "script.cancel" => task?.CanCancel == true,
                    "scenario-script.pause" => scenario?.CanPause == true,
                    "scenario-script.cancel" => scenario?.CanCancel == true,
                    _ => false
                },
                _ => false
            };
            command.Checked = id switch
            {
                "map.grid" => map.Display.Grid,
                LocalGameplaySession.FocusPieces => options?.MovementMode == MovementMode.MoveUnits,
                LocalGameplaySession.ViewPieces => options?.MovementMode == MovementMode.View,
                _ => null
            };
            command.Label = id switch
            {
                "editor" => owner.Editor?.Status.Available == true ? "Edit world…" : "Pause to change control…",
                "script.pause" => task?.Paused == true ? "Resume script" : "Pause script",
                "scenario-script.pause" => scenario?.Paused == true ? "Resume scenario scripts" : "Pause scenario scripts",
                _ => command.Label
            };
            if (controls.TryGetValue(id, out var surface) && surface is Button button)
            {
                button.IsEnabled = command.Enabled;
                if (command.Group == CommandGroup.Automation || id == "cancel-control-pause")
                {
                    button.IsVisible = command.Visible;
                }

                button.Content = command.Label;
                if (command.Group == CommandGroup.Terrain)
                {
                    ToolTip.SetTip(button, command.Hint ?? command.Label);
                    ToolTip.SetShowOnDisabled(button, true);
                }
            }
        }
    }

    private Button CommandButton(string id)
    {
        var command = gameCommands[id];
        return Button(id, command.Label, () =>
        {
            if (command.Visible && command.Enabled && boundPlayer is not null)
            { command.Execute(); }
        });
    }

}
