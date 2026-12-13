using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private sealed record MenuContext(ClientIdentity Client, UnitTarget? Unit, CityTarget? City, MapPoint Cursor);
    private sealed class MenuLeaf(string control, MenuItem item, string? initial, Func<bool>? available)
    {
        public string Control { get; } = control;
        public MenuItem Item { get; } = item;
        public string? LastControlText { get; set; } = initial;
        public Func<bool>? Available { get; } = available;
    }
    private readonly Menu gameMenu = new();
    private readonly TextBlock menuError = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly StackPanel menuBar = new();
    private readonly List<MenuLeaf> menuLeaves = [];
    private bool menuLoaded;
    private ulong menuGeneration;
    private MenuContext? menuContext;
    private CommandId? previewCouncil;
    private bool menuShift;
    private bool menuCancelledDrop;

    private void AttachGameMenu(StackPanel toolbar)
    {
        AutomationProperties.SetAutomationId(gameMenu, "single-player.menu");
        AutomationProperties.SetAutomationId(menuError, "single-player.menu-error");
        menuBar.Children.Add(gameMenu);
        menuBar.Children.Add(menuError);
        toolbar.Children.Insert(0, menuBar);
        // Focus transfers to the popup before Click, cancelling the map
        // gesture. P05 consumes a repeated Paradrop even after that transfer.
        gameMenu.AddHandler(PointerPressedEvent, (_, _) =>
        {
            if (menuContext is null)
            {
                menuCancelledDrop = map.Dropping;
            }
        }, RoutingStrategies.Tunnel);
        void CaptureContext()
        {
            Refresh();
            menuCancelledDrop |= map.Dropping;
            menuContext = CurrentMenuContext();
        }

        // Access keys can open a submenu without raising Menu.Opened.
        gameMenu.AddHandler(MenuItem.SubmenuOpenedEvent, (_, _) =>
        {
            if (menuContext is null)
            {
                CaptureContext();
            }
        }, handledEventsToo: true);
        AttachGameShortcuts();
        gameMenu.AddHandler(KeyDownEvent, OnMenuKey, RoutingStrategies.Tunnel);
        gameMenu.Opened += (_, _) => CaptureContext();
        gameMenu.Closed += (_, _) => { menuContext = null; menuCancelledDrop = false; menuShift = false; };
    }

    private void OnMenuKey(object? sender, KeyEventArgs e)
    {
        if (!gameMenu.IsOpen || menuContext is null || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Alt)
            || string.IsNullOrEmpty(e.KeySymbol))
        { return; }

        var group = gameMenu.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsSubMenuOpen);
        while (group?.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsSubMenuOpen) is { } child)
        {
            group = child;
        }

        var match = group?.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsVisible && item.IsEffectivelyEnabled
            && item.Header is AccessText caption && string.Equals(caption.AccessKey, e.KeySymbol, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            return;
        }

        e.Handled = true;
        if (match.Items.Count != 0)
        {
            match.IsSubMenuOpen = true;
        }
        else
        {
            match.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
    }

    private MenuContext? CurrentMenuContext() => boundPlayer is not null && ReferenceEquals(owner.Player, boundPlayer)
        ? new(boundPlayer.Identity, unit, presentation.SelectedCity, presentation.Cursor) : null;

    private void ConcealGameMenu()
    {
        menuContext = null;
        menuCancelledDrop = false;
        gameMenu.Close();
        menuBar.IsVisible = false;
        ++menuGeneration;
        menuLoaded = false;
        gameMenu.Items.Clear();
        foreach (var leaf in menuLeaves)
        {
            ToolTip.SetIsOpen(leaf.Item, false);
            ToolTip.SetTip(leaf.Item, null);
        }
        menuLeaves.Clear();
        menuError.Text = "";
    }

    private void RefreshGameMenu()
    {
        if (boundPlayer is null || !owner.Ready)
        { ConcealGameMenu(); return; }
        menuBar.IsVisible = true;
        if (!menuLoaded)
        {
            menuLoaded = true;
            bool localFallback = false;
            try
            {
                var native = owner.ReadMenuContent();
                Dictionary<(string Group, string Entry), int> classicCommands = [];
                native?.RequireActions(DesktopMenuActions.Registered, DesktopMenuActions.Controls.Where(gameCommands.ContainsKey).Select(DesktopMenuActions.Identity));
                bool authored = native is not null && !BundledDesktopMenu.IsDefault(native);
                var classic = (native is null ? owner.ReadClassicMenuContent() : null) ?? BundledDesktopMenu.Create();
                void AddGroup(MenuGroup group, bool useMnemonics, MenuItem? parent = null)
                {
                    var item = new MenuItem { Header = MenuCaption(useMnemonics, group.Label), Padding = new(6, 4) };
                    AutomationProperties.SetAutomationId(item, "single-player.menu/" + group.Id);
                    AddMenuItems(item, group.Items, group.Id, classicCommands);
                    if (parent is null)
                    {
                        gameMenu.Items.Add(item);
                    }
                    else
                    {
                        parent.Items.Add(item);
                    }
                }
                if (authored)
                {
                    foreach (var group in native!.Groups)
                    {
                        AddGroup(group, false);
                    }
                }

                var mapped = new HashSet<string>(StringComparer.Ordinal);
                var selected = classic.Groups.Select(group => new MenuGroup("classic." + group.Section, group.Label,
                    new(SessionItems(group).Select((entry, index) =>
                    {
                        string? control = entry.Command == 0x701 && owner is HotseatDesktopGame
                            ? "toggle-mode" : DesktopMenuActions.ClassicControl(entry.Command);
                        if (entry.Command != 0)
                        { classicCommands.Add(("classic." + group.Section, entry.Command.ToString("x")), entry.Command); }
                        // The general editor also owns mode preparation and world edits.
                        if (control is not null && DesktopMenuActions.ClassicEditor(entry.Command) is null
                            && DesktopMenuActions.ClassicWorldEditor(entry.Command) is null && control != "encyclopedia")
                        { mapped.Add(control); }
                        return new MenuEntry(entry.Command == 0 ? "separator." + index : entry.Command.ToString("x"),
                            entry.Command == 0 ? MenuEntryKind.Separator : MenuEntryKind.Action,
                            control is null ? null : DesktopMenuActions.Identity(control), entry.Label, OwnedList<MenuEntry>.Empty);
                    })))).ToArray();
                if (authored)
                {
                    var supplement = new MenuItem { Header = MenuCaption(true, "&Commands"), Padding = new(6, 4) };
                    AutomationProperties.SetAutomationId(supplement, "single-player.menu/supplement");
                    foreach (var group in selected)
                    {
                        AddGroup(group, true, supplement);
                    }

                    gameMenu.Items.Add(supplement);
                }
                else
                {
                    foreach (var group in selected)
                    {
                        AddGroup(group, true);
                    }

                    var additional = DefaultMenuGroups(mapped).ToArray();
                    if (additional.Length > 0)
                    {
                        AddGroup(new MenuGroup("group.additional", "&More", new(additional.Select(group =>
                            new MenuEntry(group.Id, MenuEntryKind.Submenu, null, group.Label, group.Items)))), true);
                    }
                    menuError.Text = classic.MissingSection is null ? "" : "MENU stopped at missing section " + classic.MissingSection + ".";
                }
            }
            catch (Exception error) when (error is ContentException or InvalidDataException or TextException or InvalidOperationException)
            {
                gameMenu.Items.Clear();
                menuLeaves.Clear();
                localFallback = error is ContentException;
                menuError.Text = "Menu content unavailable: " + error.Message;
            }
            if (gameMenu.Items.Count > 0 || localFallback)
            {
                // Installed and authored menus keep their own labels and ordering. Offer
                // local controls absent from that menu without changing the authored schema.
                var listed = menuLeaves.Select(leaf => leaf.Control).ToHashSet(StringComparer.Ordinal);
                var remaining = gameCommands.Where(pair => !listed.Contains(pair.Key))
                    .GroupBy(pair => pair.Value.Group).ToArray();
                if (remaining.Length != 0)
                {
                    var extra = new MenuItem { Header = new TextBlock { Text = localFallback ? "Local commands (menu unavailable)" : "Local" } };
                    AutomationProperties.SetAutomationId(extra, "single-player.menu/local");
                    foreach (var set in remaining)
                    {
                        var category = new MenuItem { Header = new TextBlock { Text = set.Key.ToString() } };
                        AddMenuItems(category, new(set.Select(pair => new MenuEntry(pair.Key, MenuEntryKind.Action,
                            DesktopMenuActions.Identity(pair.Key), pair.Value.Label, OwnedList<MenuEntry>.Empty))), "local", new Dictionary<(string, string), int>());
                        extra.Items.Add(category);
                    }
                    gameMenu.Items.Add(extra);
                }
            }
        }
        foreach (var leaf in menuLeaves)
        {
            bool exists = gameCommands.TryGetValue(leaf.Control, out var command);
            leaf.Item.IsVisible = exists && command!.Visible;
            leaf.Item.IsEnabled = leaf.Item.IsVisible && command!.Enabled && (leaf.Available?.Invoke() ?? true);
            if (command?.Group == CommandGroup.Terrain)
            {
                ToolTip.SetTip(leaf.Item, command.Hint ?? command.Label);
                ToolTip.SetShowOnDisabled(leaf.Item, true);
            }
            if (command?.Checked is { } mark)
            {
                leaf.Item.ToggleType = MenuItemToggleType.CheckBox;
                leaf.Item.IsChecked = mark;
            }
            if (leaf.Available is null && command is not null && command.Label != leaf.LastControlText)
            {
                leaf.Item.Header = new TextBlock { Text = command.Label };
                leaf.LastControlText = command.Label;
            }
        }
        bool RefreshGroup(MenuItem item)
        {
            if (item.Items.Count == 0)
            {
                return item.IsVisible;
            }

            bool any = false;
            foreach (var child in item.Items.OfType<MenuItem>())
            {
                any |= RefreshGroup(child);
            }

            item.IsVisible = any;
            return any;
        }
        foreach (var group in gameMenu.Items.OfType<MenuItem>())
        {
            RefreshGroup(group);
        }

        gameMenu.IsVisible = gameMenu.Items.Count > 0;
        menuError.IsVisible = !string.IsNullOrEmpty(menuError.Text);
    }

    private IEnumerable<ClassicMenuItem> SessionItems(ClassicMenuGroup group)
    {
        foreach (var item in group.Items)
        {
            yield return item;
        }

        if (group.Section == "GAME" && owner is HotseatDesktopGame && group.Items.All(e => e.Command != 0x1f2))
        {
            yield return new ClassicMenuItem(0x1f2, "Exit &hotseat…|Ctrl+H");
        }
    }

    private IEnumerable<MenuGroup> DefaultMenuGroups(IReadOnlySet<string> excluded) => DesktopMenuActions.Groups.Select((group, index) => new MenuGroup("group." + index, group.Group,
        new(group.Controls.Where(id => gameCommands.ContainsKey(id) && !excluded.Contains(id)).Select(id => new MenuEntry(id, MenuEntryKind.Action,
            DesktopMenuActions.Identity(id), gameCommands[id].Label, OwnedList<MenuEntry>.Empty)))))
        .Where(group => group.Items.Count != 0);

    private static TextBlock MenuCaption(bool classic, string label)
    {
        // Classic MENU uses & for access keys. Native labels and tab-separated
        // shortcut hints are literal, and never define command bindings.
        if (classic)
        {
            label = label.Replace('|', '\t');
        }

        if (!classic || !label.Contains('&'))
        { return new TextBlock { Text = label }; }

        int end = label.IndexOf('\t');
        if (end < 0)
        {
            end = label.Length;
        }

        var text = new System.Text.StringBuilder();
        int key = -1;
        for (int i = 0; i < end; i++)
        {
            if (label[i] == '&' && i + 1 < end)
            {
                if (label[i + 1] == '&')
                {
                    ++i;
                }
                else if (key < 0 && !char.IsWhiteSpace(label[i + 1]))
                {
                    key = text.Length;
                    continue;
                }
            }
            text.Append(label[i]);
        }
        text.Append(label.AsSpan(end));
        if (key < 0)
        {
            return new TextBlock { Text = text.ToString() };
        }

        var caption = new AccessText
        {
            Text = text.ToString(0, key).Replace("_", "__") + "_" + text.ToString(key, text.Length - key).Replace("_", "__")
        };
        caption.SetValue(AccessText.ShowAccessKeyProperty, true);
        return caption;
    }

    private void AddMenuItems(MenuItem parent, OwnedList<MenuEntry> entries, string group,
        IReadOnlyDictionary<(string Group, string Entry), int> classicCommands)
    {
        foreach (var entry in entries)
        {
            if (entry.Kind == MenuEntryKind.Separator)
            { parent.Items.Add(new Separator()); continue; }
            var item = new MenuItem { Header = MenuCaption(classicCommands.ContainsKey((group, entry.Id)), entry.Label) };
            AutomationProperties.SetAutomationId(item, "single-player.menu/" + group + "/" + entry.Id);
            if (classicCommands.ContainsKey((group, entry.Id)))
            {
                item.Padding = new(6, 1);
                item.MinHeight = 22;
            }
            if (entry.Kind == MenuEntryKind.Submenu)
            {
                AddMenuItems(item, entry.Items, group, classicCommands);
            }
            else if (entry.Action is null)
            {
                item.IsEnabled = false;
                ToolTip.SetTip(item, entry.Id == "507" ? "Chat requires a network game." : "This command is unavailable.");
            }
            else
            {
                string control = entry.Action!["desktop.".Length..];
                item.Tag = control;
                ulong generation = menuGeneration;
                classicCommands.TryGetValue((group, entry.Id), out int command);
                var (route, available) = CommandRoute(command, control);
                menuLeaves.Add(new(control, item, gameCommands.GetValueOrDefault(control)?.Label, available));
                if (control == LocalGameplaySession.Council || command is 0x601 or 0x602 or 0x603 or 0x605 or 0x606)
                {
                    item.AddHandler(PointerReleasedEvent, (_, e) => menuShift = e.KeyModifiers.HasFlag(KeyModifiers.Shift), RoutingStrategies.Tunnel);
                    item.AddHandler(KeyDownEvent, (_, e) => menuShift = e.KeyModifiers.HasFlag(KeyModifiers.Shift), RoutingStrategies.Tunnel);
                }
                item.Click += (_, e) => { e.Handled = true; DispatchMenu(command, control, generation, route, available, menuShift); menuShift = false; };
            }
            parent.Items.Add(item);
        }
    }

    private (Action? Route, Func<bool>? Available) CommandRoute(int command, string control)
    {
        Action? route = null;
        Func<bool>? available = null;
        if (DesktopMenuActions.ClassicAdvisor(command) is { } advisor)
        { route = () => OpenAdvisor(advisor); }
        else if (DesktopMenuActions.ClassicEncyclopedia(command) is { } category)
        { route = () => OpenEncyclopedia(null, null, category); }
        else if (DesktopMenuActions.ClassicEditor(command) is { } section)
        {
            available = () => editor?.CanOpenClassicSection(section) == true;
            route = () => OpenEditor(section);
        }
        else if (control != "toggle-mode" && DesktopMenuActions.ClassicWorldEditor(command) is { } action)
        {
            available = () => owner is SinglePlayerDesktopGame && editor?.CanOpenClassicAction(action, presentation.Cursor) == true;
            route = () => OpenEditor(null, action);
        }
        return (route, available);
    }

    // Read-only native input probe. Popup roots are separate native windows.
    private object? MenuBounds(MenuItem item)
    {
        if (!item.IsEffectivelyVisible || TopLevel.GetTopLevel(item) is null ||
            item.Bounds.Width <= 0 || item.Bounds.Height <= 0 || TopLevel.GetTopLevel(this) is not { } root)
        {
            return null;
        }

        var origin = this.PointToScreen(default);
        var point = item.PointToScreen(default);
        return new
        {
            x = (point.X - origin.X) / root.RenderScaling,
            y = (point.Y - origin.Y) / root.RenderScaling,
            width = item.Bounds.Width,
            height = item.Bounds.Height,
            enabled = item.IsEffectivelyEnabled
        };
    }

    private object? MenuSnapshot()
    {
        if (!menuBar.IsEffectivelyVisible || boundPlayer is null || !ReferenceEquals(owner.Player, boundPlayer))
        {
            return null;
        }

        var paths = new Dictionary<string, object[]>();
        void Visit(MenuItem item, object[] parents, bool visible)
        {
            if (!item.IsVisible)
            {
                return;
            }

            object[] path = [..parents,new { id = AutomationProperties.GetAutomationId(item), open = item.IsSubMenuOpen,
                bounds = visible ? MenuBounds(item) : null, enabled = item.IsEnabled }];
            if (item.Tag is string command)
            {
                paths.TryAdd(command, path);
                if (AutomationProperties.GetAutomationId(item) is { } id)
                {
                    paths.TryAdd(id, path);
                }
            }

            foreach (var child in item.Items.OfType<MenuItem>())
            {
                Visit(child, path, visible && item.IsSubMenuOpen);
            }
        }
        foreach (var top in gameMenu.Items.OfType<MenuItem>())
        {
            Visit(top, [], true);
        }

        return paths;
    }

    private void DispatchMenu(int command, string control, ulong generation, Action? route, Func<bool>? available, bool shifted)
    {
        if (generation != menuGeneration)
        {
            return;
        }

        var acceptedContext = menuContext;
        menuContext = null;
        if (shifted && owner is SinglePlayerDesktopGame local && local.Editor.Status.Enabled)
        {
            // Only mouse/keyboard menu activation samples Shift here. Accelerator
            // dispatch retains its own Shift+function-key editor mappings.
            route = command switch
            {
                0x601 => () => ChooseWonderMovie(local),
                0x602 => () => Preview(WorldPreview.Defeat),
                0x603 => () => Preview(WorldPreview.Conquest),
                0x605 => () => Preview(WorldPreview.RivalArrival),
                0x606 => () => Preview(WorldPreview.Arrival),
                _ => route
            };
        }
        DispatchCommand(control, generation, route, available, acceptedContext, shifted);

        void Preview(WorldPreview ending) => Submit(LocalGameplaySession.PreviewEnding,
            new NamedValue("ending", new CommandValue.Integer((int)ending)));
    }

    private void DispatchCommand(string control, ulong generation, Action? route, Func<bool>? available, MenuContext? acceptedContext, bool shifted = false)
    {
        Refresh();
        if (generation != menuGeneration || acceptedContext is null || acceptedContext != CurrentMenuContext() || !gameCommands.TryGetValue(control, out var command)
            || !command.Enabled || !command.Visible || !(available?.Invoke() ?? true))
        {
            return;
        }

        bool cancelDrop = map.Dropping || menuCancelledDrop && gameMenu.IsOpen;
        gameMenu.Close();
        if (cancelDrop)
        {
            map.CancelGesture();
            if (control == "paradrop")
            {
                Refresh();
                return;
            }
        }
        if (desk.IsVisible)
        {
            CloseDesk();
        }

        bool preview = control == LocalGameplaySession.Council && owner is SinglePlayerDesktopGame local && local.Editor.Status.Enabled && shifted;
        var before = panel.View.Command?.Correlation.Command;
        (route ?? command.Execute)();
        if (control == LocalGameplaySession.Council)
        {
            var id = panel.View.Command?.Correlation.Command;
            previewCouncil = preview && id != before ? id : null;
        }
        Refresh();
    }
}
