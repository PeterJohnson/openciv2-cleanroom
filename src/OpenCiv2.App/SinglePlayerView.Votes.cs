using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private Window? timerDialog, voteDialog, serverTimeoutDialog;
    private NetworkQuestion? displayedQuestion;
    private string? displayedNotice;

    private static Window VoteWindow(string title, StackPanel body) => new()
    {
        Title = title,
        Width = 390,
        CanResize = false,
        SizeToContent = SizeToContent.Height,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
        Content = body
    };

    private void EditNetworkSettings(INetworkSetup network, bool changeTime)
    {
        bool host = network.CanPropose;
        bool Editable() => changeTime ? network.CanPropose : network.CanEditOptions && network.CanPropose == host;
        if (!Editable() || TopLevel.GetTopLevel(this) is not Window parent)
        { return; }
        var body = new StackPanel { Spacing = 10, Margin = new Thickness(18) };
        var options = network.CurrentOptions;
        var seconds = new TextBox { Text = network.TimerSeconds.ToString(), MaxLength = 11 };
        var fresh = new CheckBox { Content = "Clear chat for a new game", IsChecked = options.ClearChatOnNewGame };
        var restart = new CheckBox { Content = "Clear chat when starting the application", IsChecked = options.ClearChatOnBoot };
        var movement = new CheckBox { Content = "Double land movement", IsChecked = options.DoubleMovement };
        var production = new CheckBox { Content = "Double production", IsChecked = options.DoubleProduction };
        var message = new TextBlock { TextWrapping = TextWrapping.Wrap };
        if (changeTime)
        {
            body.Children.Add(new TextBlock { Text = "Seconds per turn (10–3600, or 0 for no limit)" });
            body.Children.Add(seconds);
        }
        else
        {
            body.Children.Add(fresh);
            body.Children.Add(restart);
            if (host)
            {
                body.Children.Add(movement);
                body.Children.Add(production);
            }
        }
        body.Children.Add(message);
        var submit = new Button { Content = host ? "Propose" : "Save", IsDefault = true };
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { submit, cancel } });
        var dialog = VoteWindow(changeTime ? "Turn timer" : "Multiplayer options", body);
        if (changeTime)
        {
            if (!network.BeginTimerChange())
            { return; }
            timerDialog = dialog;
            dialog.Closed += (_, _) =>
            {
                timerDialog = null;
                network.CancelTimerChange();
            };
            dialog.Opened += (_, _) => { seconds.Focus(); seconds.SelectAll(); };
        }
        cancel.Click += (_, _) => dialog.Close();
        submit.Click += (_, _) =>
        {
            if (owner.Stopped || !changeTime && !Editable())
            { dialog.Close(); return; }
            if (changeTime)
            {
                if (!network.SubmitTimer(seconds.Text ?? ""))
                {
                    message.Text = "Enter 0 or a whole number from 10 to 3600.";
                    seconds.Focus();
                    seconds.SelectAll();
                    return;
                }
            }
            else
            {
                network.ProposeOptions(options with
                {
                    ClearChatOnNewGame = fresh.IsChecked == true,
                    ClearChatOnBoot = restart.IsChecked == true,
                    DoubleMovement = movement.IsChecked == true,
                    DoubleProduction = production.IsChecked == true
                });
            }
            dialog.Close();
        };
        _ = dialog.ShowDialog(parent);
    }

    private void RefreshVote()
    {
        if (owner is not INetworkSetup network || TopLevel.GetTopLevel(this) is not Window parent)
        { return; }
        if (owner.Stopped)
        {
            timerDialog?.Close();
            serverTimeoutDialog?.Close();
        }
        else if (serverTimeoutDialog == null && network.DismissServerTimeout is { } dismiss)
        {
            var ok = new Button { Content = "OK", IsDefault = true, HorizontalAlignment = HorizontalAlignment.Center };
            var notice = VoteWindow("Server connection", new StackPanel
            {
                Margin = new Thickness(16),
                Spacing = 12,
                Children = { new TextBlock { Text = "Timed out waiting for the server." }, ok }
            });
            serverTimeoutDialog = notice;
            ok.Click += (_, _) => notice.Close();
            notice.Closed += (_, _) =>
            {
                serverTimeoutDialog = null;
                dismiss();
            };
            _ = notice.ShowDialog(parent);
        }
        if (displayedNotice != network.VoteNotice)
        {
            displayedNotice = network.VoteNotice;
            if (displayedNotice != null)
            { feedback = displayedNotice; }
        }
        var question = network.Question;
        if (voteDialog != null && (!ReferenceEquals(question, displayedQuestion) || question == null && !network.Voting || owner.Stopped))
        {
            voteDialog.Close();
        }
        if (owner.Stopped || voteDialog != null || question == null && !network.Voting)
        { return; }
        displayedQuestion = question;
        string text = question == null ? "Waiting for the other players to vote…" :
            $"{question.Sender} proposes a change to {(question.Kind == 64 ? "the turn timer" : "multiplayer options")}.\n\n{question.Description}";
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var body = new StackPanel
        {
            Margin = new Thickness(18),
            Spacing = 14,
            Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, buttons }
        };
        var dialog = voteDialog = VoteWindow("Multiplayer vote", body);
        bool accepted = false;
        if (question != null)
        {
            var yes = new Button { Content = "Accept", IsDefault = true };
            yes.Click += (_, _) => { accepted = true; dialog.Close(); };
            buttons.Children.Add(yes);
        }
        var cancel = new Button { Content = question == null ? "Cancel" : "Reject", IsCancel = true };
        cancel.Click += (_, _) => dialog.Close();
        buttons.Children.Add(cancel);
        dialog.Closed += (_, _) =>
        {
            voteDialog = null;
            if (owner.Stopped)
            { return; }
            if (question != null && ReferenceEquals(question, network.Question))
            { network.ReplyVote(question, accepted); }
            else if (question == null && network.Voting)
            { network.CancelVote(); }
        };
        _ = dialog.ShowDialog(parent);
    }
}
