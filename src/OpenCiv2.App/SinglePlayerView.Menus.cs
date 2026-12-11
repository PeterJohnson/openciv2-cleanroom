using Avalonia.Automation;
using Avalonia.Controls;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private sealed record MenuContext(ClientIdentity Client, UnitTarget? Unit, CityTarget? City, MapPoint Cursor);
    private sealed class MenuLeaf(string control, MenuItem item, TextBlock caption, string? initial)
    {
        public string Control { get; } = control;
        public MenuItem Item { get; } = item;
        public TextBlock Caption { get; } = caption;
        public string? LastControlText { get; set; } = initial;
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
        gameMenu.Opened += (_, _) => { Refresh(); menuContext = CurrentMenuContext(); };
        gameMenu.Closed += (_, _) => menuContext = null;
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
                if (native is not null)
                {
                    native.RequireActions(DesktopMenuActions.Registered, DesktopMenuActions.Controls.Where(controls.ContainsKey).Select(DesktopMenuActions.Identity));
                    groups = native.Groups;
                }
                else
                {
                    groups = new(DesktopMenuActions.Groups.Select((group, index) => new MenuGroup("group." + index, group.Group,
                        new(group.Controls.Where(controls.ContainsKey).Select(id => new MenuEntry(id, MenuEntryKind.Action,
                            DesktopMenuActions.Identity(id), ((Button)controls[id]).Content?.ToString() ?? "", OwnedList<MenuEntry>.Empty))))));
                }
                foreach (var group in groups)
                {
                    var item = new MenuItem { Header = new TextBlock { Text = group.Label } };
                    AutomationProperties.SetAutomationId(item, "single-player.menu/" + group.Id);
                    AddMenuItems(item, group.Items, group.Id);
                    gameMenu.Items.Add(item);
                }
            }
            catch (ContentException error)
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
            leaf.Item.IsEnabled = exists && control!.IsEffectivelyEnabled && leaf.Item.IsVisible;
            if (exists && control is Button button && button.Content?.ToString() is { } current && current != leaf.LastControlText)
            {
                // Authored text is initial text. Only a real control-label transition replaces it.
                leaf.Caption.Text = current;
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

    private void AddMenuItems(MenuItem parent, OwnedList<MenuEntry> entries, string group)
    {
        foreach (var entry in entries)
        {
            if (entry.Kind == MenuEntryKind.Separator)
            { parent.Items.Add(new Separator()); continue; }
            var caption = new TextBlock { Text = entry.Label };
            var item = new MenuItem { Header = caption };
            AutomationProperties.SetAutomationId(item, "single-player.menu/" + group + "/" + entry.Id);
            if (entry.Kind == MenuEntryKind.Submenu)
            {
                AddMenuItems(item, entry.Items, group);
            }
            else
            {
                string control = entry.Action!["desktop.".Length..];
                menuLeaves.Add(new(control, item, caption, controls.TryGetValue(control, out var source) ? ((Button)source).Content?.ToString() : null));
                ulong generation = menuGeneration;
                item.Click += (_, e) => { e.Handled = true; DispatchMenu(control, generation); };
            }
            parent.Items.Add(item);
        }
    }

    private void DispatchMenu(string control, ulong generation)
    {
        if (generation != menuGeneration)
        {
            return;
        }

        var acceptedContext = menuContext;
        menuContext = null;
        Refresh();
        if (generation != menuGeneration || acceptedContext is null || acceptedContext != CurrentMenuContext() || !MenuVisible(control)
            || !controls[control].IsEffectivelyEnabled || !menuHandlers.TryGetValue(control, out var execute))
        {
            return;
        }

        gameMenu.Close();
        execute();
        Refresh();
    }
}
