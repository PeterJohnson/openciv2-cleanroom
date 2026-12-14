using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;

/// <summary>Exercise the actual menu and context capture when a test invokes a command
/// that used to live on the toolbar. Ordinary controls still receive their own click.</summary>
internal static class DesktopMenuInput
{
    public static MenuItem? Find(Control root, string id)
    {
        const string prefix = "single-player.";
        if (!id.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var name = id[prefix.Length..];
        return root.GetLogicalDescendants().OfType<MenuItem>().FirstOrDefault(item =>
            item.Tag is string command && command == name &&
            // Classic editor commands share the general command tag but open a specific action.
            (name != "editor" || AutomationProperties.GetAutomationId(item)?.EndsWith("/editor", StringComparison.Ordinal) == true));
    }

    public static MenuItem Require(Control root, string id) => Find(root, id)
        ?? throw new InvalidOperationException("No menu command for " + id + " " +
            root.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(t => AutomationProperties.GetAutomationId(t) == "single-player.menu-error")?.Text);

    public static void Invoke(Control target)
    {
        if (target is MenuItem item)
        {
            var menu = item.GetLogicalAncestors().OfType<Menu>().Single();
            menu.Close();
            menu.Open();
            foreach (var parent in item.GetLogicalAncestors().OfType<MenuItem>().Reverse())
                parent.IsSubMenuOpen = true;
            Dispatcher.UIThread.RunJobs();
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            menu.Close();
        }
        else ((Button)target).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }
}
