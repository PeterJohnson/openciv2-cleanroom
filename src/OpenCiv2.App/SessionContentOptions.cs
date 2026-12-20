using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace OpenCiv2.App;

internal sealed class SessionContentOptions : StackPanel
{
    private readonly ISessionContent content;
    private readonly TextBox folder = new() { PlaceholderText = "Original game folder for Classic" };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox artwork, sound, music, articles;
    private readonly List<ComboBoxItem> classic = [];
    private int revision;

    internal SessionContentOptions(ISessionContent content)
    {
        this.content = content;
        Spacing = 4;
        var current = content.Selection;
        Children.Add(new TextBlock
        {
            Text = "These choices last until you leave the game. As loaded restores the original files. Choose rules when loading a save.",
            TextWrapping = TextWrapping.Wrap
        });
        var browse = new Button { Content = "Browse…" };
        AutomationProperties.SetAutomationId(browse, "options.content.browse");
        AutomationProperties.SetAutomationId(folder, "options.content.folder");
        AutomationProperties.SetName(folder, "Original game folder");
        folder.Text = current.Installation;
        Grid.SetColumn(browse, 1);
        Children.Add(new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 4, Children = { folder, browse } });
        browse.Click += async (_, _) =>
        {
            var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storage?.CanPickFolder != true)
            { status.Text = "Enter the folder path above."; return; }
            try
            {
                var folders = await storage.OpenFolderPickerAsync(new() { Title = "Original game folder", AllowMultiple = false });
                using var selected = folders.FirstOrDefault();
                if (selected?.TryGetLocalPath() is { } path)
                { folder.Text = path; }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            { status.Text = error.Message; }
        };
        var grid = new Grid { ColumnDefinitions = new("*,*"), RowDefinitions = new("Auto,Auto"), ColumnSpacing = 10, RowSpacing = 4 };
        ComboBox Choice(string id, string title, ContentMode mode, int col, int row)
        {
            var installed = new ComboBoxItem { Content = "Classic", IsEnabled = false };
            classic.Add(installed);
            var box = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            box.Items.Add(new ComboBoxItem { Content = "As loaded" });
            box.Items.Add(new ComboBoxItem { Content = "Modern" });
            box.Items.Add(installed);
            box.SelectedIndex = (int)mode;
            AutomationProperties.SetAutomationId(box, "options.content." + id);
            AutomationProperties.SetName(box, title);
            var cell = new StackPanel { Children = { new TextBlock { Text = title }, box } };
            Grid.SetColumn(cell, col);
            Grid.SetRow(cell, row);
            grid.Children.Add(cell);
            return box;
        }
        artwork = Choice("art", "Artwork", current.Art, 0, 0);
        sound = Choice("sound", "Sound effects", current.Sound, 1, 0);
        music = Choice("music", "Music", current.Music, 0, 1);
        articles = Choice("articles", "Civilopedia", current.Articles, 1, 1);
        Children.Add(grid);
        Children.Add(status);
        folder.TextChanged += async (_, _) => await CheckFolder();
        _ = CheckFolder();
    }

    private async Task CheckFolder()
    {
        int request = ++revision;
        string path = folder.Text?.Trim() ?? "";
        foreach (var item in classic)
        { item.IsEnabled = false; }
        bool valid = path.Length > 0 && SeamApp.GraphicsPreferences is { } preferences && await preferences.CheckInstallation(path);
        if (request != revision)
        { return; }
        foreach (var item in classic)
        { item.IsEnabled = valid; }
        status.Text = valid ? "" : "Choose a folder containing RULES.TXT to enable Classic.";
    }

    internal async Task<Action?> Prepare()
    {
        var draft = new SessionContentSelection(folder.Text?.Trim() ?? "", (ContentMode)artwork.SelectedIndex,
            (ContentMode)sound.SelectedIndex, (ContentMode)music.SelectedIndex, (ContentMode)articles.SelectedIndex);
        if (draft == content.Selection)
        { return null; }
        status.Text = "Checking game content…";
        IsEnabled = false;
        try
        { return await content.Prepare(draft); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            status.Text = error.Message;
            throw new InvalidOperationException(error.Message, error);
        }
        finally { IsEnabled = true; }
    }
}
