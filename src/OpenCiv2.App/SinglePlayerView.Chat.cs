using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private Window? chatWindow;
    private TextBox? chatHistory;
    private string draft = "";
    private TextBox? chatInput, parleyInput, parleyHistory;

    private TextBox MessageInput(string placeholder)
    {
        var input = new TextBox { Text = draft, MaxLength = 256, PlaceholderText = placeholder };
        input.TextChanging += (_, _) =>
        {
            draft = input.Text ?? "";
            foreach (var peer in new[] { chatInput, parleyInput })
            {
                if (peer != null && peer != input && peer.Text != draft)
                { peer.Text = draft; }
            }
        };
        return input;
    }
    private readonly HashSet<int> recipients = [];

    private void RefreshChat()
    {
        if (owner is not INetworkSetup { Chat: { } chat })
        {
            return;
        }
        if (owner.Stopped)
        {
            chatWindow?.Close();
            return;
        }
        if (chat.AutoOpen && chatWindow == null && !dialog.IsVisible && owner is not INetworkSetup { Parley.InDialogue: true })
        {
            OpenChat();
        }
        Update(chatHistory);
        Update(parleyHistory);
        void Update(TextBox? history)
        {
            if (history != null && history.Text != chat.History)
            {
                history.Text = chat.History;
                history.CaretIndex = chat.History.Length;
            }
        }
    }

    private void OpenChat()
    {
        if (owner is not INetworkSetup { Chat: { } chat } || TopLevel.GetTopLevel(this) is not Window parent)
        {
            return;
        }
        if (chatWindow != null)
        {
            chatWindow.Activate();
            return;
        }
        if (!chat.Show())
        {
            feedback = "No other human civilization is in contact.";
            return;
        }
        var layout = new DockPanel { Margin = new Thickness(12) };
        var settings = new StackPanel { Spacing = 4 };
        DockPanel.SetDock(settings, Dock.Top);
        layout.Children.Add(settings);
        var all = new CheckBox { Content = "Send to all" };
        var anonymous = new CheckBox { Content = "Anonymous", IsChecked = chat.Anonymous };
        var suppress = new CheckBox { Content = "Mute anonymous", IsChecked = chat.MuteAnonymous };
        anonymous.IsCheckedChanged += (_, _) => chat.Anonymous = anonymous.IsChecked == true;
        suppress.IsCheckedChanged += (_, _) => chat.MuteAnonymous = suppress.IsChecked == true;
        settings.Children.Add(new WrapPanel { Children = { all, anonymous, suppress } });
        List<CheckBox> targets = [];
        foreach (var (id, name) in chat.Contacts())
        {
            var target = new CheckBox { Content = name, IsChecked = recipients.Contains(id) };
            var mute = new CheckBox { Content = "Mute", IsChecked = chat.Muted(id) };
            targets.Add(target);
            mute.IsCheckedChanged += (_, _) => chat.Mute(id, mute.IsChecked == true);
            target.IsCheckedChanged += (_, _) =>
            {
                if (target.IsChecked == true)
                {
                    recipients.Add(id);
                }
                else
                {
                    all.IsChecked = false;
                    recipients.Remove(id);
                }
            };
            DockPanel.SetDock(mute, Dock.Right);
            var invite = new Button { Content = "Negotiate" };
            invite.Click += (_, _) =>
            {
                if (owner is INetworkSetup { Parley: { } parley } && parley.Invite(id))
                { chatWindow?.Close(); }
            };
            DockPanel.SetDock(invite, Dock.Right);
            settings.Children.Add(new DockPanel { Children = { invite, mute, target } });
        }
        all.IsCheckedChanged += (_, _) =>
        {
            if (all.IsChecked == true)
            {
                foreach (var target in targets)
                {
                    target.IsChecked = true;
                }
            }
        };
        var input = chatInput = MessageInput("Write a message");
        var send = new Button { Content = "Send" };
        var clear = new Button { Content = "Clear history" };
        var hint = new TextBlock();
        void InsertMacro(int command)
        {
            if (chat.Macro(command) is not { } text)
            { hint.Text = $"No text available in chatmac{command - 689}.txt."; return; }
            int start = Math.Min(input.SelectionStart, input.SelectionEnd);
            int length = Math.Abs(input.SelectionEnd - input.SelectionStart);
            string current = input.Text ?? "";
            if (current.Length - length + text.Length > input.MaxLength)
            { hint.Text = "The message would exceed 256 characters."; return; }
            input.Text = current.Remove(start, length).Insert(start, text);
            input.Focus();
            input.SelectionStart = start;
            input.SelectionEnd = start + text.Length;
            hint.Text = "";
        }
        var macros = new WrapPanel();
        foreach (string label in new[] { "F1 Adjective", "F2 Ruler", "F3 File 1", "F4 File 2", "F5 File 3" })
        {
            int command = 688 + macros.Children.Count;
            var button = new Button { Content = label };
            button.Click += (_, _) => InsertMacro(command);
            macros.Children.Add(button);
        }
        var erase = new CheckBox { Content = "Clear saved history when closing Chat", IsChecked = chat.SaveOnClose };
        erase.IsCheckedChanged += (_, _) => chat.SaveOnClose = erase.IsChecked == true;
        DockPanel.SetDock(send, Dock.Right);
        DockPanel.SetDock(clear, Dock.Right);
        var bottom = new StackPanel { Spacing = 5, Children = { erase, macros, hint, new DockPanel { Children = { send, clear, input } } } };
        DockPanel.SetDock(bottom, Dock.Bottom);
        layout.Children.Add(bottom);
        chatHistory = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        layout.Children.Add(chatHistory);
        void SendMessage()
        {
            if (!chat.Send(recipients, input.Text ?? ""))
            {
                hint.Text = "Choose a recipient and enter up to 256 classic characters.";
                return;
            }
            input.Text = hint.Text = "";
            RefreshChat();
            input.Focus();
        }
        send.Click += (_, _) => SendMessage();
        clear.Click += (_, _) => { chat.Clear(); RefreshChat(); };
        input.KeyDown += (_, e) =>
        {
            if (e.KeyModifiers == KeyModifiers.None && e.Key is >= Key.F1 and <= Key.F5)
            {
                e.Handled = true;
                InsertMacro(688 + (e.Key - Key.F1));
            }
            else if (e.Key == Key.Enter)
            {
                e.Handled = true;
                SendMessage();
            }
        };
        var window = new Window
        {
            Title = "Chat",
            Width = 540,
            Height = 540,
            MinWidth = 420,
            MinHeight = 380,
            Content = layout,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        window.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                window.Close();
            }
        };
        window.Closed += (_, _) =>
        {
            chat.Close();
            chatInput = null;
            chatWindow = null;
            chatHistory = null;
        };
        chatWindow = window;
        RefreshChat();
        window.Show(parent);
        input.Focus();
    }
}
