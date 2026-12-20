using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private sealed record MenuContext(ClientIdentity Client, UnitTarget? Unit, CityTarget? City, MapPoint Cursor, InteractionId? Interaction);
    private sealed class MenuLeaf(string control, MenuItem item, int command, string caption, Func<bool>? available)
    {
        public string Control { get; } = control;
        public MenuItem Item { get; } = item;
        public int Command { get; } = command;
        public string Caption { get; } = caption;
        public string CurrentCaption { get; set; } = caption;
        public Func<bool>? Available { get; } = available;
    }
    private readonly Menu gameMenu = new()
    {
        Height = double.NaN,
        ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel { ItemHeight = 32 })
    };
    private readonly TextBlock menuError = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly StackPanel menuBar = new();
    private readonly List<MenuLeaf> menuLeaves = [];
    private bool menuLoaded;
    private ulong menuGeneration;
    private MenuContext? menuContext;
    private CommandId? previewCouncil;
    private bool menuShift;
    private bool menuCancelledDrop;

    private string? PlayControl(int id) => id == 0x1f4 && owner is INetworkSetup ? "network.sync" :
        id == 0x1f3 && owner is INetworkSetup ? "network.transfer" :
        id == 0x507 && owner is INetworkSetup ? "chat" :
        id == 0x110 && gameCommands.ContainsKey("save-as") ? "save-as" : DesktopMenuActions.ClassicControl(id);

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
        if (!gameMenu.IsOpen || menuContext is null || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Alt))
        { return; }

        var group = gameMenu.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsSubMenuOpen);
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            // Leave nested popups to the toolkit. On the last level return
            // focus to play so the next letter cannot activate a heading.
            if (group?.Items.OfType<MenuItem>().Any(item => item.IsSubMenuOpen) == true)
            { return; }
            e.Handled = true;
            gameMenu.Close();
            if (boundPlayer is not null && hotseatGate?.IsVisible != true)
            {
                if (dialog.IsVisible)
                { dialog.RestoreFocus(); }
                else if (!desk.IsVisible && !finder.IsVisible && !optionPanel.IsVisible &&
                    map.IsEffectivelyVisible && map.IsEffectivelyEnabled)
                { map.Focus(); }
            }
            return;
        }
        if (string.IsNullOrEmpty(e.KeySymbol))
        { return; }

        while (group?.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsSubMenuOpen) is { } child)
        {
            group = child;
        }

        var candidates = group?.Items.OfType<MenuItem>().Where(item => item.IsVisible
            && item.Header is AccessText caption && string.Equals(caption.AccessKey, e.KeySymbol, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (candidates is not { Length: > 0 })
        {
            return;
        }

        // A disabled mnemonic still belongs to this popup. Letting the plain
        // letter bubble can open an unrelated heading (Chat → Cheat).
        var matches = candidates.Where(item => item.IsEffectivelyEnabled).ToArray();
        if (matches.Length == 0)
        {
            e.Handled = e.KeyModifiers == KeyModifiers.None;
            return;
        }

        e.Handled = true;
        if (matches.Length > 1)
        {
            // As with duplicate heading letters, cycle the focus and let Enter
            // decide. Recompute from the open group after every context change.
            int current = Array.FindIndex(matches, item => item.IsKeyboardFocusWithin);
            matches[(current + 1) % matches.Length].Focus(NavigationMethod.Directional);
            return;
        }

        var match = matches[0];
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
        ? new(boundPlayer.Identity, unit, presentation.SelectedCity, presentation.Cursor, panel.View.Command?.Interaction?.Id) : null;

    private TextBlock? cityMenuHeading;
    private string? SelectedCityLabel() => presentation.SelectedCity is { } target &&
        panel.View.Cities?.Records.FirstOrDefault(c => c.Slot == target.Slot && c.Token == target.Token) is { } city
        ? $"{city.Name}  ·  #{city.Slot.Value + 1}" : null;

    private void ConcealGameMenu()
    {
        menuContext = null;
        menuCancelledDrop = false;
        gameMenu.Close();
        menuBar.IsVisible = false;
        ++menuGeneration;
        menuLoaded = false;
        cityMenuHeading = null;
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
                // Retain captured groups and their diagnostic. Supply only absent
                // sections with owned captions, never by rereading an installation.
                int captured = classic.Groups.Count;
                var sections = classic.MissingSection is null ? classic.Groups.AsEnumerable()
                    : classic.Groups.Concat(BundledDesktopMenu.Create().Groups.Where(g => classic.Groups.All(c => c.Section != g.Section)));
                var selected = sections.Select(group => new MenuGroup("classic." + group.Section, group.Label,
                    new(SessionItems(group).Select((entry, index) =>
                    {
                        string? control = entry.Command == 0x701 && owner is HotseatDesktopGame
                            ? "toggle-mode" : PlayControl(entry.Command);
                        if (entry.Command != 0)
                        { classicCommands.Add(("classic." + group.Section, entry.Command.ToString("x")), entry.Command); }
                        // The general editor also owns mode preparation and world edits.
                        if ((classic.MissingSection is null || captured == 0 || classic.Groups.Contains(group)) && control is not null && DesktopMenuActions.ClassicEditor(entry.Command) is null
                            && DesktopMenuActions.ClassicWorldEditor(entry.Command) is null && control != "encyclopedia" && !(control == "credits" && owner is HotseatDesktopGame))
                        { mapped.Add(control); }
                        return new MenuEntry(entry.Command == 0 ? "separator." + index : entry.Command.ToString("x"),
                            entry.Command == 0 ? MenuEntryKind.Separator : MenuEntryKind.Action,
                            control is null ? null : DesktopMenuActions.Identity(control), BundledDesktopMenu.DisplayLabel(entry), OwnedList<MenuEntry>.Empty);
                    })))).ToArray();
                int direct = authored ? 0 : captured == 0 ? selected.Length : captured;
                foreach (var group in selected.Take(direct))
                {
                    AddGroup(group, true);
                }

                if (direct < selected.Length)
                {
                    var supplement = new MenuItem { Header = MenuCaption(true, "&Commands"), Padding = new(6, 4) };
                    AutomationProperties.SetAutomationId(supplement, "single-player.menu/supplement");
                    foreach (var group in selected.Skip(direct))
                    {
                        AddGroup(group, true, supplement);
                    }

                    gameMenu.Items.Add(supplement);
                }
                if (!authored)
                {
                    var additional = DefaultMenuGroups(mapped).ToArray();
                    if (additional.Length > 0)
                    {
                        AddGroup(new MenuGroup("group.additional", "&More", new(additional.Select(group =>
                            new MenuEntry(group.Id, MenuEntryKind.Submenu, null, group.Label, group.Items)))), true);
                    }
                    menuError.Text = classic.MissingSection is null ? "" : "MENU stopped at missing section " + classic.MissingSection + ". Using bundled commands for missing groups.";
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
        if (cityMenuHeading is not null)
        {
            cityMenuHeading.Text = SelectedCityLabel() is { } city ? "City  ·  " + city : "City  ·  Select a city first";
        }
        foreach (var leaf in menuLeaves)
        {
            bool exists = gameCommands.TryGetValue(leaf.Control, out var command);
            // P05 keeps the last order visibility when there is no active unit.
            // The entire menu is discarded at a seat change.
            if (leaf.Command is < 0x401 or > 0x480 || OrderFacts is not null || !exists)
            {
                leaf.Item.IsVisible = exists ? command!.Visible && MenuVisible(leaf.Command) : leaf.Command is 0x104 or 0x105 or 0x120 or 0x130 or 0x132;
            }
            leaf.Item.IsEnabled = exists && leaf.Item.IsVisible && command!.Enabled && (leaf.Available?.Invoke() ?? true);
            if (leaf.Command == 0x401)
            {
                ToolTip.SetTip(leaf.Item, OrderFacts?.FoundingHint);
                ToolTip.SetShowOnDisabled(leaf.Item, true);
            }
            if (command?.Group == CommandGroup.Terrain)
            {
                ToolTip.SetTip(leaf.Item, command.Hint ?? command.Label);
                ToolTip.SetShowOnDisabled(leaf.Item, true);
            }
            if (leaf.Command == 0x701)
            {
                leaf.Item.ToggleType = MenuItemToggleType.CheckBox;
                leaf.Item.IsChecked = owner is SinglePlayerDesktopGame game && game.Editor.Status.Enabled;
            }
            else if (command?.Checked is { } mark)
            {
                leaf.Item.ToggleType = MenuItemToggleType.CheckBox;
                leaf.Item.IsChecked = mark;
            }
            string caption = leaf.Command == 0 && command?.Group == CommandGroup.Automation ? command.Label : OrderCaption(leaf.Command, leaf.Caption);
            if (caption != leaf.CurrentCaption)
            {
                leaf.Item.Header = MenuCaption(leaf.Command != 0, caption);
                leaf.CurrentCaption = caption;
            }
        }
        bool RefreshGroup(MenuItem item)
        {
            if (item.Items.Count == 0)
            {
                return item.IsVisible;
            }

            bool any = false;
            Separator? divider = null;
            foreach (var entry in item.Items)
            {
                if (entry is Separator separator)
                {
                    separator.IsVisible = false;
                    if (any)
                    {
                        divider = separator;
                    }
                }
                else if (entry is MenuItem child && RefreshGroup(child))
                {
                    if (divider is not null)
                    {
                        divider.IsVisible = true;
                    }

                    divider = null;
                    any = true;
                }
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

    // The direct key controller has its own P05 predicates. Re-evaluate
    // popup-only eligibility on dispatch as well as when drawing the item.
    private OrderMenuFacts? OrderFacts => panel.View.SinglePlayer?.ActiveUnit is { } active &&
        terrainWork?.Unit == active ? terrainWork.Menu : null;

    private bool MenuVisible(int id)
    {
        if (OrderFacts is not { } facts)
        {
            return true;
        }

        return id switch
        {
            0x401 or 0x41b => facts.Settler,
            0x450 or 0x430 or 0x421 => !facts.Settler,
            0x418 => facts.Settler && facts.Construction,
            0x417 => facts.Settler && facts.Radio,
            0x442 => facts.Radio,
            0x413 => !facts.Settler || facts.CanProduceEngineers,
            _ => true
        };
    }

    private bool MenuEnabled(int id)
    {
        // World reports share the advisor control, including its Shift previews.
        if (id >= 0x600 && DesktopMenuActions.ClassicAdvisor(id) is not null && !main.IsEnabled)
        { return false; }
        if (!MenuVisible(id))
        {
            return false;
        }

        if (id is 0x301 or 0x302)
        {
            return gameCommands[DesktopMenuActions.ClassicControl(id)!].Checked != true;
        }

        if (id is 0x120 or 0x9f0)
        {
            return owner is not HotseatDesktopGame;
        }

        if (id is < 0x401 or > 0x480 || id is 0x460 or 0x468)
        {
            return true;
        }

        if (OrderFacts is not { } facts)
        {
            return false;
        }

        return id switch
        {
            0x401 => facts.CanFound,
            0x410 or 0x411 or 0x412 or 0x420 => facts.Settler,
            0x413 => facts.Settler && facts.Engineer && facts.TransformationTarget is not null,
            0x421 => facts.CanPillage,
            0x430 => facts.Holds,
            0x442 => facts.InCity,
            _ => true
        };
    }

    private string OrderCaption(int id, string original)
    {
        if (OrderFacts is not { } f)
        {
            return original;
        }

        string? title = id switch
        {
            0x401 when f.InCity => "Join city (&B)",
            0x410 when f.Railroad => "Build &railroad",
            0x411 when f.IrrigationTarget is { } target => "&Irrigate to " + Literal(target),
            0x411 when f.Irrigated => "Build farmland (&I)",
            0x412 when f.MiningTarget is { } target => "&Mine to " + Literal(target),
            0x413 when f.TransformationTarget is { } target => "Transf&orm to " + Literal(target),
            0x445 when !f.InCity => "Go &home",
            0x445 when panel.View.SinglePlayer is { ActiveUnit: { } current } play &&
                play.Units.FirstOrDefault(u => u.Unit.Slot == current.Slot && u.Unit.Token == current.Token) is { } active &&
                panel.View.Cities?.Records.FirstOrDefault(c => c.Position == active.Unit.Position) is { } city
                => "Set &home to " + Literal(city.Name),
            _ => null
        };
        if (title is null)
        {
            return original;
        }

        int hint = original.IndexOfAny(['|', '\t']);
        return title + (hint < 0 ? "" : original[hint..]);
        static string Literal(string text) => text.Replace("&", "&&").Replace('|', ' ').Replace('\t', ' ');
    }

    private IEnumerable<ClassicMenuItem> SessionItems(ClassicMenuGroup group)
    {
        foreach (var item in group.Items)
        {
            yield return item;
        }

        if (group.Section == "GAME" && owner is INetworkSetup && group.Items.All(e => e.Command != 0x1f3))
        {
            yield return new ClassicMenuItem(0x1f4, "Resynchronize players");
            yield return new ClassicMenuItem(0x1f3, "End turn, transfer host and leave");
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
        // Keep authored labels inside the popup template even with a long shortcut.
        static TextBlock Caption(TextBlock text)
        {
            text.MaxWidth = 380;
            text.TextWrapping = TextWrapping.Wrap;
            return text;
        }

        // Classic MENU uses & for access keys. Native labels and tab-separated
        // shortcut hints are literal, and never define command bindings.
        if (classic)
        {
            label = label.Replace('|', '\t');
        }

        if (!classic || !label.Contains('&'))
        { return Caption(new TextBlock { Text = label }); }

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
            return Caption(new TextBlock { Text = text.ToString() });
        }

        var caption = new AccessText
        {
            Text = text.ToString(0, key).Replace("_", "__") + "_" + text.ToString(key, text.Length - key).Replace("_", "__")
        };
        caption.SetValue(AccessText.ShowAccessKeyProperty, true);
        return Caption(caption);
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
                if (group == "group.additional" && entry.Items.Any(child => child.Action == "desktop.city.manage"))
                {
                    cityMenuHeading = (TextBlock)item.Header!;
                }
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
                if (command != 0)
                {
                    var supported = available;
                    available = () => MenuEnabled(command) && (supported?.Invoke() ?? true);
                }
                menuLeaves.Add(new(control, item, command, entry.Label, available));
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

    private (Action? Route, Func<bool>? Available) CommandRoute(int command, string control, KeyModifiers? shortcut = null)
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
            route = action switch
            {
                DesktopWorldEditorAction.Terrain => () => ChangeTerrain(shortcut == (KeyModifiers.Control | KeyModifiers.Shift)),
                DesktopWorldEditorAction.DestroyUnits => () => DeleteStack(refocus: shortcut is null),
                _ => () => OpenEditor(null, action)
            };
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

            object[] path = [..parents,new { id = AutomationProperties.GetAutomationId(item), open = item.IsSubMenuOpen, focused = item.IsFocused,
                bounds = visible ? MenuBounds(item) : null, enabled = item.IsEnabled, marked = item.IsChecked }];
            if (item.Tag is string command)
            {
                paths.TryAdd(command, path);
            }
            // Disabled entries such as local Chat have an ID but no command delegate.
            if (item.Items.Count == 0 && AutomationProperties.GetAutomationId(item) is { } id)
            {
                paths.TryAdd(id, path);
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

        if (IsAdvisorCommand(control) && acceptedContext.Interaction is not null)
        {
            // The Council and Foreign Minister occupy the command channel.
            // Finish their actual Close choice before dispatching the new report.
            if (panel.View.Command is { } current && dialog.CloseAdvisor())
            {
                pendingAdvisor = (current.Correlation, () => DispatchCommand(control, generation, route, available,
                    acceptedContext with { Interaction = null }, shifted));
            }
            Refresh();
            return;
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
