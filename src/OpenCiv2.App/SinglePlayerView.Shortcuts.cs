using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using OpenCiv2.Contracts;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private readonly HashSet<Key> heldShortcuts = [];

    private void AttachGameShortcuts()
    {
        // The window may still own focus after startup or closing a popup.
        Window? host = null;
        AttachedToVisualTree += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not Window window)
            {
                return;
            }

            host = window;
            window.KeyDown += GameKeyDown;
            window.AddHandler(KeyDownEvent, ObserveEscape, RoutingStrategies.Tunnel, handledEventsToo: true);
            window.AddHandler(KeyDownEvent, ChatShortcut, RoutingStrategies.Tunnel);
            window.AddHandler(KeyUpEvent, GameKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true);
            window.Deactivated += ClearShortcuts;
        };
        DetachedFromVisualTree += (_, _) =>
        {
            if (host is not { } window)
            {
                return;
            }

            host = null;
            window.KeyDown -= GameKeyDown;
            window.RemoveHandler(KeyDownEvent, ObserveEscape);
            window.RemoveHandler(KeyDownEvent, ChatShortcut);
            window.RemoveHandler(KeyUpEvent, GameKeyUp);
            window.Deactivated -= ClearShortcuts;
            heldShortcuts.Clear();
        };
    }

    private void ObserveEscape(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && owner is INetworkSetup network)
        { network.AutoplayEscape(); }
    }

    private void ClearShortcuts(object? sender, EventArgs e) { heldShortcuts.Clear(); map.CancelGesture(); }
    private void GameKeyUp(object? sender, KeyEventArgs e) => heldShortcuts.Remove(e.Key);

    private void ChatShortcut(object? sender, KeyEventArgs e)
    {
        if (owner is not INetworkSetup || e.KeyModifiers != KeyModifiers.Control || e.Key != Key.C ||
            e.Handled || !IsEffectivelyVisible || !main.IsEffectivelyEnabled || dialog.IsVisible ||
            gameMenu.IsOpen || input.IsKeyboardFocusWithin || e.Source is TextBox or ComboBox ||
            !owner.Ready || owner.Stopped || boundPlayer == null || pauseForControl)
        {
            return;
        }
        e.Handled = true;
        if (heldShortcuts.Add(e.Key))
        {
            OpenChat();
        }
    }

    private void GameKeyDown(object? sender, KeyEventArgs e)
    {
        if (terrainLayer.IsEffectivelyVisible)
        {
            if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
            {
                DismissTerrain();
            }
            e.Handled = true;
            return;
        }
        if (saveLayer.IsVisible)
        {
            return;
        }
        // Menu commands that can run with the map disabled still go through
        // dispatch so an overlay cannot bypass the current player's checks.
        if (!e.Handled && playLayer.IsEffectivelyEnabled && !gameMenu.IsOpen &&
            (e.Key == Key.Q && e.KeyModifiers == KeyModifiers.Control && CanQuit || CanSwitchAdvisor) &&
            (e.Source == sender || e.Source == this || e.Source is Control origin && this.IsVisualAncestorOf(origin)))
        {
            int shortcut = ShortcutCommand(e);
            if (PlayControl(shortcut) is { } target &&
                (target == SinglePlayerSession.Quit || shortcut is >= 0x500 and < 0x600 && IsAdvisorCommand(target)))
            {
                e.Handled = true;
                if (heldShortcuts.Add(e.Key))
                {
                    var action = CommandRoute(shortcut, target, e.KeyModifiers);
                    DispatchCommand(target, menuGeneration, action.Route, action.Available, CurrentMenuContext(), e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                }
                return;
            }
        }
        // A pending decision still allows its authorized Save Game command.
        if (!e.Handled && e.Key == Key.S && e.KeyModifiers == KeyModifiers.Control &&
            dialog.IsEffectivelyVisible && playLayer.IsEffectivelyEnabled && !gameMenu.IsOpen &&
            hotseatGate?.IsVisible != true && !pauseForControl && owner.Ready && !owner.Stopped &&
            boundPlayer is not null && ReferenceEquals(boundPlayer, owner.Player) &&
            panel.View.Command?.Interaction is not null && e.Source is not (TextBox or ComboBox) &&
            (e.Source == sender || e.Source == this || e.Source is Control sourceControl && this.IsVisualAncestorOf(sourceControl)) &&
            gameCommands.GetValueOrDefault("save-as") is { Visible: true, Enabled: true })
        {
            e.Handled = true;
            if (heldShortcuts.Add(e.Key))
            { DispatchCommand("save-as", menuGeneration, null, null, CurrentMenuContext()); }
            return;
        }
        if (credits.IsEffectivelyVisible)
        {
            if (!e.Handled && credits.IsEffectivelyEnabled && !gameMenu.IsOpen && !dialog.IsVisible &&
                hotseatGate?.IsVisible != true && boundPlayer is not null && owner.Ready && !owner.Stopped && !pauseForControl)
            { credits.HandleKey(e); }
            return;
        }
        if (!e.Handled && e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None
            && !gameMenu.IsOpen && !dialog.IsVisible && hotseatGate?.IsVisible != true
            && editor?.CancelFocusedAction() == true)
        { e.Handled = true; return; }
        // A popup or the window can retain focus when the underlying map is disabled.
        if (!e.Handled && e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None
            && advisors.IsEffectivelyVisible && advisors.IsEffectivelyEnabled && AdvisorAccess
            && !gameMenu.IsOpen && !dialog.IsVisible && !cityManagement.IsVisible
            && !encyclopedia.IsVisible && hotseatGate?.IsVisible != true)
        {
            CloseAdvisors();
            e.Handled = true;
            return;
        }
        if (e.Handled || !IsEffectivelyVisible || !main.IsVisible || !main.IsEffectivelyEnabled
            || !owner.Ready || owner.Stopped || owner.Busy || boundPlayer is null || pauseForControl
            || gameMenu.IsOpen || desk.IsVisible || finder.IsVisible || optionPanel.IsVisible || dialog.IsVisible || hotseatGate?.IsVisible == true
            || e.Source is TextBox or ComboBox || input.IsKeyboardFocusWithin
            || e.Source is Control source && source != sender && source != this && !this.IsVisualAncestorOf(source))
        { return; }

        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && !map.Targeting && !map.Dropping &&
            map.SkipBattle())
        {
            e.Handled = true;
            return;
        }
        if ((e.Key == Key.Escape && map.Targeting) || (map.Dropping && e.Key == Key.P && e.KeyModifiers == KeyModifiers.None && e.KeySymbol != "P"))
        {
            if (e.Key == Key.P && !heldShortcuts.Add(e.Key))
            {
                e.Handled = true;
                return;
            }
            map.CancelGesture();
            Refresh();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && guidePanel.IsEffectivelyVisible)
        {
            if (heldShortcuts.Add(e.Key))
            { DismissGuide(); }
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Q && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift
            && !map.Targeting && !map.Dropping && owner is SinglePlayerDesktopGame game
            && game.Editor.Status is { Enabled: true, Available: true }
            && Settings?.ReadOptions(boundPlayer)?.MovementMode == MovementMode.MoveUnits
            && panel.View.SinglePlayer is { CanAct: true, ActiveUnit: { } actor } && unit == actor)
        {
            e.Handled = true;
            if (heldShortcuts.Add(e.Key))
            { UpgradeThrone(game); }
            return;
        }
        // P05 character Y changes only the full-map bit. Shift+F2 owns the view chooser.
        if (e.Key == Key.Y && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift
            && owner is SinglePlayerDesktopGame local && editor?.IsVisible != true
            && !cityManagement.IsVisible && !advisors.IsVisible && !map.Targeting && !map.Dropping
            && local.Editor.InspectControl() is { } current)
        {
            e.Handled = true;
            if (heldShortcuts.Add(e.Key))
            {
                var result = local.Editor.ApplyControl(new(ControlWorldEditKind.ToggleReveal, current.Revision));
                feedback = result.Accepted ? "" : "Map view unavailable";
                Refresh();
            }
            return;
        }
        if (e.KeyModifiers == KeyModifiers.None && HandlePlayKey(e))
        {
            return;
        }

        int command = ShortcutCommand(e);
        string? control = command switch
        {
            0x701 when owner is HotseatDesktopGame => "toggle-mode",
            0 when e.KeyModifiers == KeyModifiers.Control && e.Key == Key.H && owner is HotseatDesktopGame => "exit-hotseat",
            _ => PlayControl(command)
        };
        if (control is null || !gameCommands.ContainsKey(control))
        {
            return;
        }

        e.Handled = true;
        if (!heldShortcuts.Add(e.Key))
        {
            return;
        }

        if (command == 0x401 && OrderFacts is { CanFound: false, FoundingHint: { } explanation })
        {
            feedback = explanation;
            Refresh();
            return;
        }
        if (gameCommands[control] is { Group: CommandGroup.Terrain, Enabled: false, Hint: { Length: > 0 } reason }
            && terrainWork is { Ready: true } work && work.Unit == unit)
        {
            feedback = reason;
            Refresh();
            return;
        }
        var (route, available) = CommandRoute(command, control, shortcut: e.KeyModifiers);
        DispatchCommand(control, menuGeneration, route, available, CurrentMenuContext(), e.KeyModifiers.HasFlag(KeyModifiers.Shift));
    }

    private bool HandlePlayKey(KeyEventArgs e)
    {
        if (boundPlayer is null || panel.View.SinglePlayer is not { CanAct: true } play ||
            Settings?.ReadOptions(boundPlayer) is not { } options || map.Scene is not { } scene)
        {
            return false;
        }

        int direction = e.Key switch
        {
            Key.PageUp or Key.NumPad9 => 0,
            Key.Right or Key.NumPad6 => 1,
            Key.PageDown or Key.NumPad3 => 2,
            Key.Down or Key.NumPad2 => 3,
            Key.End or Key.NumPad1 => 4,
            Key.Left or Key.NumPad4 => 5,
            Key.Home or Key.NumPad7 => 6,
            Key.Up or Key.NumPad8 => 7,
            _ => -1
        };
        bool moving = options.MovementMode == MovementMode.MoveUnits;
        if (direction < 0 && e.Key != Key.Enter && (moving || e.Key != Key.Space))
        {
            return false;
        }

        e.Handled = true;
        if (!heldShortcuts.Add(e.Key))
        {
            return true;
        }

        if (direction >= 0)
        {
            if (moving)
            {
                if (play.ActiveUnit is { } actor && actor == unit)
                {
                    DispatchCommand("move." + direction, menuGeneration, null, null, CurrentMenuContext());
                }
            }
            else if (scene.Neighbor(presentation.Cursor, direction) is { } point)
            {
                Inspect(point);
                Refresh();
            }
        }
        else if (e.Key == Key.Enter && owner is INetworkSetup && play.ActiveUnit is null &&
            options is { EndOfTurn: true, ResumeMovement: false })
        {
            // An exhausted network army can reach idle input while still in Move Units.
            DispatchCommand("end", menuGeneration, null, null, CurrentMenuContext());
        }
        else if (!moving && e.Key == Key.Enter && options.EndOfTurn)
        {
            Submit(LocalGameplaySession.AcceptWait);
        }
        else if (scene.PermitsPick(new(presentation.Cursor, MapPickKind.City)))
        {
            Pick(new(presentation.Cursor, MapPickKind.City));
        }

        return true;
    }

    // P05 §8 determines commands independently of localized MENU hint text.
    private int ShortcutCommand(KeyEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.Control)
        {
            return e.Key switch
            {
                Key.D => 0x508,
                Key.E => 0x103,
                Key.F when owner is SinglePlayerDesktopGame => 0x801,
                Key.G => 0x327,
                Key.L when owner is SinglePlayerDesktopGame => 0x120,
                Key.N => 0x490,
                Key.O => 0x101,
                Key.P => 0x102,
                Key.Q => 0x1f1,
                Key.R => 0x1f0,
                Key.S => 0x110,
                Key.T => 0x132,
                Key.W => 0x131,
                Key.X => 0x324,
                Key.Z => 0x320,
                Key.Y => 0x104,
                Key.J => 0x130,
                Key.K => 0x701,
                _ => 0
            };
        }
        if (e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift) && e.Key == Key.T)
        {
            return 0x500;
        }

        if (owner is SinglePlayerDesktopGame && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift))
        {
            return e.Key switch
            {
                >= Key.D1 and <= Key.D8 => 0x802 + (e.Key - Key.D1),
                Key.C => 0x760,
                Key.D => 0x750,
                Key.K => 0x765,
                Key.P => 0x768,
                Key.S => 0x770,
                Key.U => 0x755,
                Key.F6 => 0x732,
                Key.F8 => 0x748,
                _ => 0
            };
        }
        if (owner is SinglePlayerDesktopGame && e.KeyModifiers == KeyModifiers.Shift && e.Key is >= Key.F1 and <= Key.F9)
        {
            return e.Key switch
            {
                Key.F1 => 0x711,
                Key.F2 => 0x712,
                Key.F3 => 0x713,
                Key.F4 => 0x721,
                Key.F5 => 0x722,
                Key.F6 => 0x731,
                Key.F7 => 0x740,
                Key.F8 => 0x748,
                Key.F9 => 0x752,
                _ => 0
            };
        }
        if (e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift))
        {
            return 0;
        }

        if (e.KeyModifiers == KeyModifiers.None)
        {
            int report = e.Key switch
            {
                Key.F1 => 0x501,
                Key.F2 => 0x502,
                Key.F3 => 0x503,
                Key.F4 => 0x504,
                Key.F5 => 0x505,
                Key.F6 => 0x506,
                Key.F7 => 0x601,
                Key.F8 => 0x602,
                Key.F9 => 0x603,
                Key.F11 => 0x605,
                Key.F12 => 0x606,
                _ => 0
            };
            if (report != 0)
            {
                return report;
            }
        }

        if (e.Key is not (>= Key.A and <= Key.Z) && e.Key != Key.Space)
        {
            return 0;
        }

        bool upper = e.KeySymbol is { Length: 1 } symbol ? char.IsUpper(symbol[0]) : e.KeyModifiers == KeyModifiers.Shift;
        if (upper)
        {
            int global = e.Key switch
            {
                Key.C => 0x210,
                Key.D => 0x460,
                Key.H when owner is SinglePlayerDesktopGame => 0x205,
                Key.R => 0x220,
                Key.S => 0x110,
                Key.T => 0x201,
                Key.X => 0x322,
                Key.Z => 0x321,
                _ => 0
            };
            if (global != 0 || e.Key == Key.H)
            {
                return global;
            }
        }

        bool moving = boundPlayer is { } player && Settings?.ReadOptions(player)?.MovementMode == MovementMode.MoveUnits;
        switch (e.Key)
        {
            case Key.V:
                return moving ? 0x302 : 0x301;
            case Key.X:
                return 0x311;
            case Key.Z:
                return 0x310;
            case Key.A:
                return 0x468;
            case Key.T:
                return 0x330;
            case Key.C:
                return 0x340;
        }
        if (!moving || panel.View.SinglePlayer is not { CanAct: true, ActiveUnit: { } active } play || unit != active)
        { return 0; }
        var status = play.Units.FirstOrDefault(u => u.Unit.Slot == active.Slot && u.Unit.Token == active.Token);
        if (status is null)
        {
            return 0;
        }

        return e.Key switch
        {
            Key.Space => 0x480,
            Key.W => 0x470,
            Key.B => 0x401,
            Key.E => 0x417,
            Key.I => 0x411,
            Key.M => 0x412,
            Key.O => 0x413,
            Key.R => 0x410,
            Key.F => status.Settler ? 0x418 : 0x450,
            Key.G => 0x440,
            Key.H => 0x445,
            Key.K => 0x41b,
            Key.L => 0x442,
            Key.S => 0x451,
            Key.U => 0x430,
            Key.P when !upper && status.Paradrop => 0x441,
            Key.P when status.Settler => 0x420,
            Key.P when upper => 0x421,
            _ => 0
        };
    }
}
