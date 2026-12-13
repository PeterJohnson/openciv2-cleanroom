using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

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
    private readonly Dictionary<string, Action> menuHandlers = new(StringComparer.Ordinal);
    private readonly List<MenuLeaf> menuLeaves = [];
    private bool menuLoaded;
    private ulong menuGeneration;
    private MenuContext? menuContext;

    private void AttachGameMenu(StackPanel toolbar)
    {
        AutomationProperties.SetAutomationId(gameMenu, "single-player.menu");
        AutomationProperties.SetAutomationId(menuError, "single-player.menu-error");
        menuBar.Children.Add(gameMenu);
        menuBar.Children.Add(menuError);
        toolbar.Children.Insert(0, menuBar);
        void CaptureContext()
        {
            Refresh();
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
        gameMenu.Closed += (_, _) => menuContext = null;
    }

    private void OnMenuKey(object? sender, KeyEventArgs e)
    {
        if (!gameMenu.IsOpen || menuContext is null || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Alt)
            || string.IsNullOrEmpty(e.KeySymbol))
        { return; }

        var group = gameMenu.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsSubMenuOpen);
        var match = group?.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsVisible && item.IsEffectivelyEnabled
            && item.Header is AccessText caption && string.Equals(caption.AccessKey, e.KeySymbol, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            return;
        }

        e.Handled = true;
        match.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }

    private MenuContext? CurrentMenuContext() => boundPlayer is not null && ReferenceEquals(owner.Player, boundPlayer)
        ? new(boundPlayer.Identity, unit, presentation.SelectedCity, presentation.Cursor) : null;

    private void ConcealGameMenu()
    {
        menuContext = null;
        gameMenu.Close();
        menuBar.IsVisible = false;
        ++menuGeneration;
        menuLoaded = false;
        gameMenu.Items.Clear();
        menuLeaves.Clear();
        menuError.Text = "";
    }

    private bool MenuVisible(string id) => controls.TryGetValue(id, out var control) && control.IsVisible
        && (!id.StartsWith("script.", StringComparison.Ordinal) || automationBar.IsVisible)
        && (!id.StartsWith("scenario-script.", StringComparison.Ordinal) || scenarioAutomationBar.IsVisible);

    private void RefreshGameMenu()
    {
        if (boundPlayer is null || !owner.Ready)
        { ConcealGameMenu(); return; }
        menuBar.IsVisible = true;
        if (!menuLoaded)
        {
            menuLoaded = true;
            try
            {
                var native = owner.ReadMenuContent();
                OwnedList<MenuGroup> groups;
                Dictionary<(string Group, string Entry), int> classicCommands = [];
                if (native is not null)
                {
                    native.RequireActions(DesktopMenuActions.Registered, DesktopMenuActions.Controls.Where(controls.ContainsKey).Select(DesktopMenuActions.Identity));
                    groups = native.Groups;
                }
                else if (owner.ReadClassicMenuContent() is { } classic)
                {
                    var mapped = new HashSet<string>(StringComparer.Ordinal);
                    int unsupported = 0;
                    var selected = classic.Groups.Select(group => new MenuGroup("classic." + group.Section, group.Label,
                        new(group.Items.Select((entry, index) =>
                        {
                            string? control = entry.Command == 0x701 && owner is HotseatDesktopGame
                                ? "toggle-mode" : DesktopMenuActions.ClassicControl(entry.Command);
                            if (entry.Command != 0)
                            { classicCommands.Add(("classic." + group.Section, entry.Command.ToString("x")), entry.Command); }
                            // The general editor also owns mode preparation and world edits.
                            if (control is not null && DesktopMenuActions.ClassicEditor(entry.Command) is null
                                && DesktopMenuActions.ClassicWorldEditor(entry.Command) is null)
                            { mapped.Add(control); }
                            else if (control is null && entry.Command != 0)
                            { ++unsupported; }
                            return new MenuEntry(entry.Command == 0 ? "separator." + index : entry.Command.ToString("x"),
                                entry.Command == 0 ? MenuEntryKind.Separator : MenuEntryKind.Action,
                                control is null ? null : DesktopMenuActions.Identity(control), entry.Label, OwnedList<MenuEntry>.Empty);
                        })))).ToArray();
                    var additional = DefaultMenuGroups(mapped).ToArray();
                    groups = new(selected.Concat(additional.Length == 0 ? [] : new[]
                    {
                        new MenuGroup("group.additional", "More", new(additional.Select(group =>
                            new MenuEntry(group.Id, MenuEntryKind.Submenu, null, group.Label, group.Items))))
                    }));
                    menuError.Text = (classic.MissingSection is null ? "" : "MENU stopped at missing section " + classic.MissingSection + ". ")
                        + (unsupported == 0 ? "" : "Some classic menu commands are not yet supported and are disabled.");
                }
                else
                { groups = new(DefaultMenuGroups(new HashSet<string>(StringComparer.Ordinal))); }
                foreach (var group in groups)
                {
                    var item = new MenuItem { Header = MenuCaption(classicCommands.Count > 0, group.Label) };
                    AutomationProperties.SetAutomationId(item, "single-player.menu/" + group.Id);
                    AddMenuItems(item, group.Items, group.Id, classicCommands);
                    gameMenu.Items.Add(item);
                }
            }
            catch (Exception error) when (error is ContentException or InvalidDataException or TextException or InvalidOperationException)
            {
                gameMenu.Items.Clear();
                menuLeaves.Clear();
                menuError.Text = "Menu content unavailable: " + error.Message;
            }
        }
        foreach (var leaf in menuLeaves)
        {
            bool exists = controls.TryGetValue(leaf.Control, out var control);
            leaf.Item.IsVisible = exists && MenuVisible(leaf.Control);
            leaf.Item.IsEnabled = exists && control!.IsEffectivelyEnabled && leaf.Item.IsVisible && (leaf.Available?.Invoke() ?? true);
            if (leaf.Available is null && exists && control is Button button && button.Content?.ToString() is { } current && current != leaf.LastControlText)
            {
                // Authored text is initial text. Only a real control-label transition replaces it.
                leaf.Item.Header = new TextBlock { Text = current };
                leaf.LastControlText = current;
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

    private IEnumerable<MenuGroup> DefaultMenuGroups(IReadOnlySet<string> excluded) => DesktopMenuActions.Groups.Select((group, index) => new MenuGroup("group." + index, group.Group,
        new(group.Controls.Where(id => controls.ContainsKey(id) && !excluded.Contains(id)).Select(id => new MenuEntry(id, MenuEntryKind.Action,
            DesktopMenuActions.Identity(id), ((Button)controls[id]).Content?.ToString() ?? "", OwnedList<MenuEntry>.Empty)))))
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
            if (entry.Kind == MenuEntryKind.Submenu)
            {
                AddMenuItems(item, entry.Items, group, classicCommands);
            }
            else if (entry.Action is null)
            {
                item.IsEnabled = false;
                ToolTip.SetTip(item, "This classic command is not yet supported.");
            }
            else
            {
                string control = entry.Action!["desktop.".Length..];
                ulong generation = menuGeneration;
                classicCommands.TryGetValue((group, entry.Id), out int command);
                var (route, available) = CommandRoute(command, control);
                menuLeaves.Add(new(control, item, controls.TryGetValue(control, out var source) ? ((Button)source).Content?.ToString() : null, available));
                item.Click += (_, e) => { e.Handled = true; DispatchMenu(control, generation, route, available); };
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

    private void DispatchMenu(string control, ulong generation, Action? route, Func<bool>? available)
    {
        if (generation != menuGeneration)
        {
            return;
        }

        var acceptedContext = menuContext;
        menuContext = null;
        DispatchCommand(control, generation, route, available, acceptedContext);
    }

    private void DispatchCommand(string control, ulong generation, Action? route, Func<bool>? available, MenuContext? acceptedContext)
    {
        Refresh();
        if (generation != menuGeneration || acceptedContext is null || acceptedContext != CurrentMenuContext() || !MenuVisible(control)
            || !controls[control].IsEffectivelyEnabled || !(available?.Invoke() ?? true) || !menuHandlers.TryGetValue(control, out var execute))
        {
            return;
        }

        gameMenu.Close();
        (route ?? execute)();
        Refresh();
    }
}
