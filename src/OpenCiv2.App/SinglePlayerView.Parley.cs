using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Formats.Content;
using OpenCiv2.Network;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private Window? parleyWindow, parleyIntelligence;
    private Meeting shownMeeting;
    private ParleyOffer? shownOffer;
    private string? parleyMessage;
    private int shownDisclosure;
    private Action? refreshDisclosure;

    private void RefreshParley()
    {
        if (owner is not INetworkSetup { Parley: { } meeting } || owner.Stopped || !meeting.Active)
        {
            if (owner is INetworkSetup { Parley.Notice: { } notice } && parleyWindow != null)
            { feedback = notice; }
            parleyIntelligence?.Close();
            parleyWindow?.Close();
            return;
        }
        if (meeting.Intelligence == null)
        { parleyIntelligence?.Close(); }
        if (TopLevel.GetTopLevel(this) is not Window parent)
        { return; }
        if (parleyWindow != null && shownMeeting == meeting.Stage && parleyMessage == meeting.Notice &&
            ReferenceEquals(shownOffer, meeting.Reviewing))
        {
            if (shownDisclosure == meeting.DisclosureRevision)
            { return; }
            if (meeting.InDialogue)
            {
                shownDisclosure = meeting.DisclosureRevision;
                refreshDisclosure?.Invoke();
                return;
            }
        }
        shownDisclosure = meeting.DisclosureRevision;
        refreshDisclosure = null;
        var body = new StackPanel { Margin = new Thickness(16), Spacing = 10 };
        void Label(string text) => body.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
        var actions = new WrapPanel();
        Button Choice(string name, Action action)
        {
            var button = new Button { Content = name, Margin = new Thickness(2) };
            button.Click += (_, _) => action();
            actions.Children.Add(button);
            return button;
        }
        var requests = new WrapPanel();
        body.Children.Add(requests);
        var refreshers = new List<Action>();
        void UpdateRequests()
        {
            requests.Children.Clear();
            requests.IsVisible = meeting.DisclosureQuestion != null;
            if (meeting.DisclosureQuestion is not { } kind)
            { return; }
            requests.Children.Add(new TextBlock { Text = kind == OfferKind.Units ? "Share unit home cities?" : "Share city garrison counts?" });
            var yes = new Button { Content = "Share" };
            var no = new Button { Content = "Keep private" };
            yes.Click += (_, _) => meeting.AnswerDisclosure(true);
            no.Click += (_, _) => meeting.AnswerDisclosure(false);
            requests.Children.Add(yes);
            requests.Children.Add(no);
        }
        UpdateRequests();
        refreshDisclosure = () =>
        {
            UpdateRequests();
            foreach (var refresh in refreshers)
            { refresh(); }
        };
        parleyHistory = parleyInput = null;
        if (meeting.InDialogue && owner is INetworkSetup { Chat: { } chat })
        {
            parleyHistory = new TextBox { Height = 74, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
            body.Children.Add(parleyHistory);
            var input = parleyInput = MessageInput($"Message {meeting.Name}");
            var send = new Button { Content = "Send chat" };
            var intelligence = new Button { Content = "Intelligence" };
            intelligence.Click += (_, _) => ShowPeerIntelligence(meeting);
            DockPanel.SetDock(intelligence, Dock.Right);
            DockPanel.SetDock(send, Dock.Right);
            body.Children.Add(new DockPanel { Children = { intelligence, send, input } });
            void Send()
            {
                if (chat.SendParley(input.Text ?? ""))
                {
                    input.Text = "";
                    RefreshChat();
                }
                input.Focus();
            }
            send.Click += (_, _) => Send();
            input.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                { e.Handled = true; Send(); }
            };
            RefreshChat();
        }
        shownMeeting = meeting.Stage;
        shownOffer = meeting.Reviewing;
        var noticeLabel = new TextBlock { TextWrapping = TextWrapping.Wrap };
        void UpdateNotice()
        {
            noticeLabel.Text = parleyMessage = meeting.Notice;
            noticeLabel.IsVisible = parleyMessage != null;
        }
        UpdateNotice();
        body.Children.Add(noticeLabel);
        switch (meeting.Stage)
        {
            case Meeting.Requesting:
                Label($"Waiting for {meeting.Name} of the {meeting.Peer} to reply…");
                break;
            case Meeting.Invited:
                Label(meeting.Invitation);
                Choice("Meet", () => meeting.Answer(true));
                Choice("Decline", () => meeting.Answer(false));
                break;
            case Meeting.Accepted:
                Label("Your audience has been granted.");
                Choice("Make an offer", meeting.Compose);
                break;
            case Meeting.Compose:
                Label($"Your treasury holds {meeting.Balance} gold.");
                var mode = new ComboBox { ItemsSource = new[] { "Gift", "Demand", "Barter", "Exchange maps", "Joint war", "Treaty" }, SelectedIndex = 0 };
                body.Children.Add(mode);
                var panes = new StackPanel { Spacing = 6 };
                body.Children.Add(panes);
                var error = new TextBlock();
                body.Children.Add(error);
                Func<OfferItem?>? left = null, right = null;
                Button? sendOffer = null;
                void UpdateSend()
                {
                    if (sendOffer != null)
                    { sendOffer.IsEnabled = right?.Invoke() != null && (left == null || left() != null); }
                }
                void Rebuild()
                {
                    error.Text = "";
                    panes.Children.Clear();
                    refreshers.Clear();
                    var giving = mode.SelectedIndex == 2 ? ItemPane(meeting, panes, false, null, false, refreshers, UpdateSend) : null;
                    var requested = ItemPane(meeting, panes, mode.SelectedIndex is 1 or 2,
                        mode.SelectedIndex switch { 3 => OfferKind.Maps, 4 => OfferKind.War, 5 => OfferKind.Treaty, _ => null }, mode.SelectedIndex == 0, refreshers, UpdateSend);
                    left = giving?.Read;
                    right = requested.Read;
                    if (giving != null)
                    {
                        giving.Selector.SelectionChanged += (_, _) => requested.Exclude(giving.Selected);
                        requested.Selector.SelectionChanged += (_, _) => giving.Exclude(requested.Selected);
                        requested.Exclude(giving.Selected);
                    }
                    UpdateSend();
                }
                mode.SelectionChanged += (_, _) => Rebuild();
                sendOffer = Choice("Send", () =>
                {
                    var first = right?.Invoke();
                    var second = left?.Invoke();
                    if (first == null || left != null && second == null)
                    { error.Text = "Choose each item before sending."; return; }
                    var action = mode.SelectedIndex switch
                    {
                        1 => OfferMode.Demand,
                        2 => OfferMode.Barter,
                        3 => OfferMode.ExchangeMaps,
                        4 => OfferMode.JointWar,
                        5 => OfferMode.Treaty,
                        _ => first.Kind switch { OfferKind.Gold => OfferMode.Gold, OfferKind.Maps => OfferMode.Maps, OfferKind.Cities => OfferMode.Cities, OfferKind.Units => OfferMode.Units, _ => OfferMode.Technology }
                    };
                    bool sent = meeting.Offer(action, first, second);
                    if (action == OfferMode.Treaty && first.Value == 3)
                    {
                        UpdateNotice();
                        Rebuild();
                    }
                    if (!sent)
                    { error.Text = "Could not send this offer."; }
                });
                Rebuild();
                break;
            case Meeting.AwaitOffer:
                Label("Waiting for an offer…");
                break;
            case Meeting.AwaitResponse:
                Label("Waiting for a decision…");
                break;
            case Meeting.Review when meeting.Reviewing is { } offer:
                if (offer.Left != null)
                { Label("You receive " + meeting.Describe(offer.Left)); }
                Label((offer.Mode switch
                {
                    OfferMode.Demand or OfferMode.Barter => "You give ",
                    OfferMode.ExchangeMaps => "Both exchange ",
                    OfferMode.Treaty => "Proposed treaty • ",
                    OfferMode.JointWar => "Both declare ",
                    _ => "You receive "
                }) + meeting.Describe(offer.Right));
                // N02 can replace an offer while the window is open. Never
                // apply a click on the preceding offer to its replacement.
                void Reply(Action reply)
                {
                    if (ReferenceEquals(offer, meeting.Reviewing))
                    { reply(); }
                }
                Choice("Accept", () => Reply(meeting.Accept));
                Choice("Counteroffer", () => Reply(meeting.Counter));
                Choice("Decline", () => Reply(meeting.Decline));
                break;
        }
        Choice("Leave", meeting.Close);
        if (meeting.Stage == Meeting.AwaitOffer)
        {
            bool Private() => !meeting.Disclosed(OfferKind.Cities, false) && !meeting.Disclosed(OfferKind.Units, false);
            var toggle = Choice("", () => meeting.ShareAll(Private()));
            void UpdateToggle() => toggle.Content = Private() ? "Share all details" : "Hide all details";
            UpdateToggle();
            refreshers.Add(UpdateToggle);
        }
        body.Children.Add(actions);
        string title = $"Negotiations with the {meeting.Peer} ({meeting.Attitude})";
        if (parleyWindow != null)
        { parleyWindow.Title = title; parleyWindow.Content = body; return; }
        parleyWindow = VoteWindow(title, body);
        parleyWindow.Closed += (_, _) =>
        {
            parleyHistory = parleyInput = null;
            parleyWindow = null;
            shownOffer = null;
            refreshDisclosure = null;
            if (meeting.Active && !owner.Stopped)
            { meeting.Close(); }
        };
        parleyWindow.Show(parent);
    }

    private void ShowPeerIntelligence(NetworkParley meeting)
    {
        if (parleyWindow == null || parleyIntelligence != null || meeting.OpenIntelligence() is not { } report)
        { return; }
        var window = parleyIntelligence = new Window
        {
            Title = $"Intelligence · {meeting.Peer}",
            Width = 660,
            Height = report.Embassy == null ? 180 : 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        void Return()
        {
            if (meeting.ReturnToIntelligence() is { } refreshed)
            { Show(refreshed); }
            else
            { window.Close(); }
        }

        void Display(StackPanel body, Action done, Button? cities = null)
        {
            var close = new Button { Content = "Close", IsCancel = true };
            close.Click += (_, _) => done();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { close } };
            if (cities != null)
            { buttons.Children.Add(cities); }
            DockPanel.SetDock(buttons, Dock.Bottom);
            window.Content = new DockPanel
            {
                Margin = new Thickness(16),
                Children = { buttons, new ScrollViewer { Content = body } }
            };
        }

        void Show(NetworkParley.PeerReport current)
        {
            var body = new StackPanel { Spacing = 10 };
            body.Children.Add(new TextBlock { Text = current.Text, TextWrapping = TextWrapping.Wrap });
            if (current.Embassy is not { } embassy)
            { Display(body, () => window.Close()); return; }

            var cities = new Button { Content = "Cities" };
            cities.Click += (_, _) =>
            {
                if (meeting.BrowseCities() is not { } names)
                { return; }
                var list = new StackPanel { Spacing = 6 };
                list.Children.Add(new TextBlock { Text = $"Cities of the {meeting.Peer}" });
                foreach (var name in names)
                {
                    var row = new Button { Content = name };
                    row.Click += (_, _) => Return();
                    list.Children.Add(row);
                }
                Display(list, Return);
            };
            var topics = new WrapPanel();
            foreach (var advance in embassy.Advances)
            {
                var topic = new Button { Content = advance.Name, Margin = new Thickness(2) };
                topic.Click += (_, _) =>
                {
                    if (owner.PrepareEncyclopediaPages() is not { } pages || !meeting.BrowseIntelligence())
                    { return; }
                    void Open(EncyclopediaPages index)
                    {
                        var book = new EncyclopediaView(() =>
                        {
                            if (owner.PrepareEncyclopediaPages() is { } updated)
                            { Open(updated); }
                        }, Return, icons);
                        window.Content = book;
                        book.Open(index, index.Link(EncyclopediaKind.Advance, advance.Advance).TopicId);
                    }
                    Open(pages);
                };
                topics.Children.Add(topic);
            }
            body.Children.Add(topics);
            Display(body, () => window.Close(), cities);
        }

        Show(report);
        window.Closed += (_, _) =>
        {
            parleyIntelligence = null;
            meeting.CloseIntelligence();
        };
        _ = window.ShowDialog(parleyWindow);
    }

    private sealed record OfferPane(ComboBox Selector, OfferKind[] Kinds, ComboBoxItem[] Rows, Func<OfferItem?> Read)
    {
        public OfferKind Selected => Kinds[Selector.SelectedIndex];

        public void Exclude(OfferKind opposite)
        {
            for (int i = 0; i < Rows.Length; ++i)
            {
                Rows[i].IsEnabled = Kinds[i] != opposite || opposite is not (OfferKind.Gold or OfferKind.Treaty);
            }
            if (!Rows[Selector.SelectedIndex].IsEnabled)
            { Selector.SelectedIndex = Array.IndexOf(Kinds, opposite == OfferKind.Gold ? OfferKind.Advances : OfferKind.Gold); }
        }
    }

    private static OfferPane ItemPane(NetworkParley meeting, StackPanel panes, bool receiving, OfferKind? only, bool gift, List<Action> refreshers, Action updateSend)
    {
        if (only == null)
        { panes.Children.Add(new TextBlock { Text = receiving ? "You request" : "You offer" }); }
        OfferKind[] kinds = only is { } kind ? [kind] : gift
            ? [OfferKind.Advances, OfferKind.Gold, OfferKind.Units, OfferKind.Cities, OfferKind.Maps]
            : [OfferKind.Gold, OfferKind.Advances, OfferKind.Units, OfferKind.Cities, OfferKind.Maps, OfferKind.War, OfferKind.Treaty];
        var rows = kinds.Select(k => new ComboBoxItem { Content = k == OfferKind.War ? "War targets" : k.ToString() }).ToArray();
        var selector = new ComboBox { ItemsSource = rows, SelectedIndex = gift ? 1 : 0, IsVisible = only == null };
        panes.Children.Add(selector);
        var host = new ContentControl();
        panes.Children.Add(host);
        Func<OfferItem?> read = () => null;
        bool byHome = false;
        Func<HashSet<int>> selection = () => [];
        void Select(bool preserve = false)
        {
            var selectedIds = preserve ? selection() : [];
            selection = () => [];
            OfferKind selected = kinds[selector.SelectedIndex];
            if (selected == OfferKind.Gold)
            {
                var entry = new TextBox { PlaceholderText = "Gold amount", MaxLength = ParleyGoldEdit.Limit };
                host.Content = entry;
                var edit = new ParleyGoldEdit("", 0, 0);
                entry.TextChanged += (_, _) =>
                {
                    var text = entry.Text ?? "";
                    if (text == edit.Text)
                    { return; }
                    edit = ParleyGoldEdit.Apply(text, entry.SelectionEnd, receiving ? null : meeting.Balance) ?? edit;
                    if (text != edit.Text)
                    {
                        entry.Text = edit.Text;
                        entry.SelectionStart = entry.SelectionEnd = entry.CaretIndex = edit.Caret;
                    }
                    updateSend();
                };
                read = () => edit.Amount > 0 ? new(selected, edit.Amount) : null;
            }
            else if (selected is OfferKind.Maps or OfferKind.Treaty)
            {
                var choice = new ComboBox();
                if (selected == OfferKind.Maps)
                {
                    choice.ItemsSource = new[] { "Full maps", "Cities and terrain", "Terrain" };
                    choice.SelectedIndex = 0;
                }
                else
                {
                    bool standalone = only == OfferKind.Treaty;
                    var options = meeting.TreatyOptions(standalone);
                    string[] labels = ["Ceasefire", "Peace", "Alliance", "Cancel treaty"];
                    choice.ItemsSource = labels.Take(standalone ? 4 : 3).Select((label, index) =>
                        new ComboBoxItem { Content = label, IsEnabled = options.Enabled[index] }).ToArray();
                    choice.SelectedIndex = options.Selected;
                }
                host.Content = choice;
                read = () => new(selected, choice.SelectedIndex);
            }
            else
            {
                var list = new StackPanel();
                bool details = gift || meeting.Disclosed(selected, receiving);
                byHome &= details && preserve;
                if (selected is OfferKind.Units or OfferKind.Cities)
                {
                    var buttons = new WrapPanel();
                    if (!gift && (!receiving || !details))
                    {
                        var button = new Button { Content = receiving ? "Ask for details" : details ? "Hide details" : "Share details" };
                        button.Click += (_, _) =>
                        {
                            if (receiving)
                            { meeting.Ask(selected); }
                            else
                            { meeting.Share(selected, !details); }
                        };
                        buttons.Children.Add(button);
                    }
                    if (selected == OfferKind.Units && details)
                    {
                        var sort = new Button { Content = byHome ? "Sort by type" : "Sort by home" };
                        sort.Click += (_, _) => { byHome = !byHome; Select(true); };
                        buttons.Children.Add(sort);
                    }
                    list.Children.Add(buttons);
                }
                var choices = meeting.Choices(selected, receiving, gift, byHome).Select(row =>
                    (row.Id, row.Count, Box: new CheckBox { Content = row.Name, IsChecked = selectedIds.Contains(row.Id) })).ToList();
                selection = () => choices.Where(row => row.Box.IsChecked == true).Select(row => row.Id).ToHashSet();
                foreach (var row in choices)
                {
                    row.Box.IsCheckedChanged += (_, _) => updateSend();
                    list.Children.Add(row.Box);
                }
                if (choices.Count == 0)
                { list.Children.Add(new TextBlock { Text = "No available choices" }); }
                host.Content = new ScrollViewer { Content = list, MaxHeight = 110 };
                read = () =>
                {
                    var ids = choices.Where(row => row.Box.IsChecked == true).ToArray();
                    return ids.Length == 0 ? null : new(selected, ids.Length, new(ids.SelectMany(row => selected == OfferKind.Cities ? new[] { row.Id, row.Count } : new[] { row.Id })));
                };
            }
            updateSend();
        }
        refreshers.Add(() =>
        {
            if (kinds[selector.SelectedIndex] is OfferKind.Cities or OfferKind.Units)
            { Select(true); }
        });
        selector.SelectionChanged += (_, _) => Select();
        Select();
        return new(selector, kinds, rows, () => read());
    }
}
