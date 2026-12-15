using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private Grid playLayer = null!;
    private readonly Border saveLayer = new() { IsVisible = false, Background = Brush.Parse("#93102231") };
    private readonly Dictionary<string, Control> saveControls = [];
    private string saveMessage = "";
    internal string? LastManualSave { get; private set; }

    private void ChooseSave(Func<string, bool> exists)
    {
        if (saveLayer.IsVisible || owner.ManualSave is not { } target || boundPlayer is null || !ReferenceEquals(boundPlayer, owner.Player))
        {
            return;
        }

        var player = boundPlayer;
        var play = panel.View.SinglePlayer;
        var details = Settings?.ReadSaveDetails(player);
        var window = TopLevel.GetTopLevel(this);
        var oldFocus = window?.FocusManager?.GetFocusedElement();
        var formats = new List<(string Path, bool Native)>();
        if (owner.CanSave)
        {
            formats.Add((owner.SavePath, owner.SavePath == owner.NativeSavePath));
        }

        if (owner.CanSaveNative && owner.NativeSavePath is { } other && formats.All(f => f.Path != other))
        {
            formats.Add((other, true));
        }

        if (formats.Count == 0)
        {
            return;
        }

        var format = new ComboBox
        {
            ItemsSource = formats.Select(f => f.Native || Extension(f.Path) == ".oc2save" ? "OpenCiv2 native game (.oc2save)" :
            $"Classic game ({Path.GetExtension(f.Path)})").ToArray(),
            SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var name = new TextBox();
        var notice = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = DesktopTheme.Ink, MaxHeight = 110 };
        var box = new StackPanel
        {
            Spacing = 10,
            Children ={
            new TextBlock{Text="Save Game",FontFamily=DesktopTheme.Display,FontSize=24,FontWeight=FontWeight.Bold,Foreground=DesktopTheme.Ink},
            new TextBlock{Text=play is null ? owner.ModeName : $"{play.RulerTitle} {play.Ruler}  ·  {play.Civilization}  ·  Turn {play.Turn}", TextWrapping=TextWrapping.Wrap},
            new TextBlock{Text=details is null?"":$"{details.Date}  ·  {details.Difficulty}",Foreground=DesktopTheme.Highlight},
            format,new TextBlock{Text="Destination"},name}
        };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        var browse = new Button { Content = "Browse folder…" };
        var save = new Button { Content = "Save", Background = DesktopTheme.Highlight, Foreground = DesktopTheme.Cream };
        var cancel = new Button { Content = "Cancel" };
        var replace = new Button { Content = "Replace file", IsVisible = false };
        var back = new Button { Content = "Keep existing file", IsVisible = false };
        foreach (var button in new[] { browse, cancel, save, back, replace })
        {
            actions.Children.Add(button);
        }

        var dependency = new TextBlock
        {
            Text = "Classic saves depend on external files. Moving them may lose scenario artwork, sounds or articles. Use native save to keep these inputs.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = DesktopTheme.Ink,
            IsVisible = false
        };
        box.Children.Add(dependency);
        box.Children.Add(notice);
        box.Children.Add(actions);
        void Identify(string id, Control control)
        {
            saveControls.Add(id, control);
            AutomationProperties.SetAutomationId(control, "save-game." + id);
        }
        Identify("path", name);
        Identify("format", format);
        Identify("save", save);
        Identify("cancel", cancel);
        Identify("replace", replace);
        Identify("back", back);
        Identify("browse", browse);
        string? proposed = null;
        bool Current() => saveLayer.IsVisible && ReferenceEquals(player, owner.Player) && saveControls.GetValueOrDefault("path") == name;
        void Message(string text) => notice.Text = saveMessage = text;
        void Confirm(string? path)
        {
            proposed = path;
            name.IsEnabled = format.IsEnabled = browse.IsVisible = save.IsVisible = cancel.IsVisible = path is null;
            back.IsVisible = replace.IsVisible = path is not null;
            Message(path is null ? "" : $"Replace {Path.GetFileName(path)}? The existing save will be lost.");
            if (path is null)
            {
                name.Focus();
            }
            else
            {
                back.Focus();
            }
        }
        void Close()
        {
            if (!saveLayer.IsVisible)
            {
                return;
            }

            saveLayer.IsVisible = false;
            saveLayer.Child = null;
            saveControls.Clear();
            saveMessage = "";
            playLayer.IsEnabled = true;
            (owner as HotseatDesktopGame)?.TurnClock.Resume();
            Refresh();
            if (oldFocus?.Focus() != true)
            {
                map.Focus();
            }
        }
        static string Extension(string path) => Path.GetExtension(path).ToLowerInvariant();
        void Suggest()
        {
            if (format.SelectedIndex < 0)
            {
                return;
            }

            dependency.IsVisible = !formats[format.SelectedIndex].Native && HasScenarioArt;
            var path = formats[format.SelectedIndex].Path;
            string stem = new((details?.FileStem ?? "game").Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
            name.Text = Path.Combine(Path.GetDirectoryName(path)!, (Extension(path) == ".oc2save" ? owner is HotseatDesktopGame ? "Hotseat-" : "Single-" : "") + stem + Extension(path));
        }
        void Write(bool confirmed)
        {
            if (!Current() || format.SelectedIndex < 0)
            {
                return;
            }

            try
            {
                var choice = formats[format.SelectedIndex];
                if (choice.Native ? !owner.CanSaveNative : !owner.CanSave)
                {
                    throw new InvalidOperationException("This game cannot be saved at this decision.");
                }

                string input = name.Text?.Trim() ?? "";
                if (input.Length == 0 || Path.GetFileName(input).Length == 0 || input.Contains('\\'))
                {
                    throw new ArgumentException("Enter a file name.");
                }

                string path = Path.GetFullPath(input, Path.GetDirectoryName(choice.Path)!);
                if (Extension(path) == "")
                {
                    path += Extension(choice.Path);
                }

                if (Extension(path) != Extension(choice.Path))
                {
                    throw new ArgumentException("Use the " + Path.GetExtension(choice.Path) + " extension for this format.");
                }

                name.Text = path;
                if (exists(path) && (!confirmed || proposed != path))
                { Confirm(path); return; }
                if (target.Write(path, choice.Native ? owner.SaveNative : owner.Save) != CoreSaveStatus.Success)
                {
                    throw new IOException("Choose a writable file and try again.");
                }

                LastManualSave = path;
                feedback = "Saved to " + path;
                Close();
            }
            catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
            {
                Confirm(null);
                Message("Could not save the game. " + error.Message);
            }
        }
        format.SelectionChanged += (_, _) => Suggest();
        cancel.Click += (_, _) => Close();
        back.Click += (_, _) => Confirm(null);
        save.Click += (_, _) => Write(false);
        replace.Click += (_, _) => Write(true);
        browse.Click += async (_, _) =>
        {
            if (window is null || !Current())
            {
                return;
            }

            box.IsEnabled = false;
            try
            {
                var folders = await window.StorageProvider.OpenFolderPickerAsync(new() { Title = "Choose save folder", AllowMultiple = false });
                if (Current() && folders.FirstOrDefault()?.TryGetLocalPath() is { } folder)
                {
                    name.Text = Path.Combine(folder, Path.GetFileName(name.Text ?? ""));
                }

                foreach (var item in folders)
                {
                    item.Dispose();
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                if (Current())
                {
                    Message(error.Message);
                }
            }
            finally
            {
                box.IsEnabled = true;
                if (Current())
                {
                    name.Focus();
                }
            }
        };
        box.KeyDown += (_, e) =>
        {
            if (e.Handled)
            {
                return;
            }

            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (proposed is null)
                {
                    Close();
                }
                else
                {
                    Confirm(null);
                }
            }
            else if (e.Key == Key.Enter && name.IsKeyboardFocusWithin)
            { e.Handled = true; Write(false); }
        };
        Suggest();
        var frame = DesktopTheme.Frame(box);
        frame.Width = 640;
        frame.VerticalAlignment = VerticalAlignment.Center;
        frame.HorizontalAlignment = HorizontalAlignment.Center;
        (owner as HotseatDesktopGame)?.TurnClock.Pause();
        playLayer.IsEnabled = false;
        saveLayer.Child = frame;
        saveLayer.IsVisible = true;
        Dispatcher.UIThread.Post(() => { if (Current()) { name.Focus(); name.SelectAll(); } });
    }
}
