using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Concealed N04 handoff/access prompts. No password value enters observations.</summary>
internal sealed class HotseatGate(HotseatDesktopGame owner) : Border
{
    private object? shown;
    private bool shownStopped;
    private TextBox? password;
    private TextBox? confirmation;

    private void ClearSecrets()
    {
        password?.Clear();
        confirmation?.Clear();
    }
    private string title = "";
    public Dictionary<string, Control> Controls { get; } = [];
    public string Title => title;
    public string Detail { get; private set; } = "";
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    { ClearSecrets(); base.OnDetachedFromVisualTree(e); }
    public void Refresh()
    {
        object? current = (object?)owner.PasswordChange ?? (owner.Stopped ? null : (object?)owner.Game.PendingTimer) ?? (owner.Stopped ? null : owner.Game.PendingJoin) ?? (object?)owner.Access ?? (object?)(owner.Handoff is { ReadyForReply: true } handoff ? handoff : null);
        IsVisible = owner.Player is null || owner.PasswordChange is not null || current is HotseatTimerChoice;
        if (!IsVisible)
        {
            ClearSecrets();
            confirmation = password = null;
            Child = null;
            Controls.Clear();
            shown = null;
            title = Detail = "";
            return;
        }
        if (ReferenceEquals(shown, current) && Child is not null && shownStopped == owner.Stopped)
        { return; }
        ClearSecrets();
        confirmation = password = null;
        Controls.Clear();
        shown = current;
        shownStopped = owner.Stopped;
        Background = DesktopTheme.Ink;
        var body = new StackPanel
        {
            Spacing = 12
        };
        var card = DesktopTheme.Frame(new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        card.MaxWidth = 550;
        card.Margin = new(26, 54);
        card.VerticalAlignment = VerticalAlignment.Center;
        Child = new Grid { ClipToBounds = true, Children = { new TitleLandscape { IsHitTestVisible = false }, new Border { Background = Brush.Parse("#58112235") }, card } };
        body.Children.Add(new TextBlock { Text = "OpenCiv2   ·   Hotseat", FontFamily = DesktopTheme.Display, FontWeight = FontWeight.Bold, Foreground = DesktopTheme.Cream, Background = DesktopTheme.Highlight, Padding = new(10, 6) });
        title = owner.Stopped ? "Hotseat game ended" : !owner.Ready ? "Loading hotseat game…" : "Preparing the next turn…";
        string detail = owner.Stopped ? owner.Failure : "Private views are concealed.";
        Action<bool, string?>? respond = null;
        bool secret = false, cancel = false;
        ComboBox? selection = null;
        TextBox? leader = null;
        DesktopForm? form = null;
        bool invalidForm = false;
        if (current is HotseatTimerChoice timer)
        {
            title = "Turn timer";
            cancel = true;
            int seconds = owner.TurnLimitSeconds;
            string limit = seconds == 0 ? "Unlimited" : $"{seconds} seconds";
            detail = $"Current limit: {limit}\n" + (timer.Error ?? (timer.Custom is null ? "Choose a time limit." : "Enter a duration in seconds (10–3600)."));
            if (timer.Custom is null)
            {
                selection = new ComboBox
                {
                    ItemsSource = new[] { "No limit", "30 seconds", "1 minute", "2 minutes", "3 minutes", "5 minutes", "Custom" },
                    SelectedIndex = timer.Choice is >= 0 and <= 6 ? timer.Choice : 0
                };
            }
            else
            { leader = new TextBox { Text = timer.Custom, MaxLength = 31 }; }
            respond = (accepted, _) => owner.Answer(timer, accepted, selection?.SelectedIndex ?? -1, leader?.Text);
        }
        else if (current is HotseatJoin join)
        {
            title = "Join hotseat game";
            detail = join.Message;
            cancel = join.Phase != HotseatJoinPhase.Notice;
            secret = join.Phase == HotseatJoinPhase.Password;
            if (join.Options is { } choices)
            {
                title = $"Join hotseat game  ·  Player {choices.Count(c => !c.Enabled) + 1}";
                selection = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
                foreach (var civ in choices)
                {
                    selection.Items.Add(new ComboBoxItem
                    {
                        Content = new TextBlock
                        {
                            Text = $"{civ.Plural} — {civ.Leader}  ·  Cities {civ.Cities}  ·  Military {civ.Military}",
                            TextWrapping = TextWrapping.Wrap,
                            MaxWidth = 390
                        },
                        IsEnabled = civ.Enabled
                    });
                    if (civ.Enabled && selection.SelectedIndex < 0)
                    { selection.SelectedIndex = selection.ItemCount - 1; }
                }
            }
            else if (join.Phase == HotseatJoinPhase.Gender)
            { selection = new ComboBox { ItemsSource = new[] { "Male", "Female" }, SelectedIndex = join.Female ? 1 : 0 }; }
            else if (join.Phase == HotseatJoinPhase.Name)
            {
                try
                {
                    form = owner.Game.JoinNameForm(join);
                    if (form is not null)
                    {
                        title = form.Title;
                        detail = form.Body + "\n" + form.Fields[0].Label;
                    }
                    leader = new TextBox { Text = form?.Fields[0].Text ?? join.Name };
                }
                catch (ContentException error)
                { invalidForm = true; detail = "Cancel joining and correct the leader form. " + error.Message; }
            }
            respond = (accepted, text) =>
            {
                int choice = selection?.SelectedIndex ?? -1;
                if (accepted && join.Options is { } options && choice >= 0)
                { choice = options[choice].Civilization; }
                if (accepted && form?.Fields[0].Maximum is int maximum && leader?.Text?.EnumerateRunes().Count() > maximum)
                { throw new ArgumentException($"Enter up to {maximum} characters."); }
                owner.Game.AnswerJoin(join, accepted, choice, leader?.Text ?? text);
            };
        }
        else if (current is HotseatPasswordChange change)
        {
            title = "Change password for " + change.Leader;
            detail = change.Phase switch
            {
                LocalPasswordChangePhase.OldPassword => "Enter the current password.",
                LocalPasswordChangePhase.NewPassword => "Enter a new password. Leave it empty to remove the password.",
                LocalPasswordChangePhase.IncorrectPassword => "Incorrect password. The password has not changed.",
                _ => "Password changed."
            };
            secret = change.Phase is LocalPasswordChangePhase.OldPassword or LocalPasswordChangePhase.NewPassword;
            cancel = secret;
            respond = (accepted, text) => owner.Answer(change, accepted, text);
        }
        else if (current is HotseatPrivateAccess access)
        {
            title = "Pass the computer to " + access.Leader;
            detail = access.IncorrectPassword ? "Incorrect password. Try again." : "A private decision or view is ready for this player.";
            secret = access.PasswordRequired;
            respond = (accepted, text) => owner.Answer(access, accepted, text);
        }
        else if (current is HotseatRoundHandoff turn)
        {
            title = (turn.Human ? "Pass the computer to " : "Computer turn: ") + owner.PlayerName(turn.Civilization);
            secret = turn.Decision?.Phase == HotseatHandoffPhase.Password;
            cancel = secret;
            detail = turn.Decision?.IncorrectPassword == true ? "Incorrect password. Try again."
                : turn.Decision?.Phase == HotseatHandoffPhase.Introduction ? "Your civilization is ready. Continue to your turn."
                : secret ? "Enter this player's password." : turn.Human ? "Continue when this player is ready." : "Continue to resolve this civilization's turn.";
            respond = (accepted, text) => owner.Answer(turn, accepted, text);
        }
        if (current is HotseatPrivateAccess or HotseatRoundHandoff)
        { detail = $"Turn {owner.TurnNumber}  ·  {detail}"; }
        body.Children.Add(new TextBlock { Text = title, FontSize = 24, FontFamily = DesktopTheme.Display, FontWeight = FontWeight.Bold, Foreground = DesktopTheme.Ink, TextWrapping = TextWrapping.Wrap });
        Detail = detail;
        var message = new TextBlock { Text = detail, Foreground = DesktopTheme.Ink, FontSize = 16, TextWrapping = TextWrapping.Wrap };
        body.Children.Add(message);
        if (((Control?)selection ?? leader) is Control editor)
        {
            string key = current is HotseatTimerChoice ? "timer" : "join";
            AutomationProperties.SetAutomationId(editor, "hotseat." + key);
            AutomationProperties.SetName(editor, title);
            editor.HorizontalAlignment = HorizontalAlignment.Stretch;
            Controls.Add(key, editor);
            body.Children.Add(editor);
        }
        if (secret)
        {
            password = new() { PasswordChar = '●', MaxLength = 31, IsUndoEnabled = false, PlaceholderText = "Password" };
            AutomationProperties.SetAutomationId(password, "hotseat.password");
            AutomationProperties.SetName(password, "Password");
            Controls.Add("password", password);
            body.Children.Add(password);
            if (current is HotseatPasswordChange { Phase: LocalPasswordChangePhase.NewPassword })
            {
                confirmation = new() { PasswordChar = '●', MaxLength = 31, IsUndoEnabled = false, PlaceholderText = "Confirm new password" };
                AutomationProperties.SetAutomationId(confirmation, "hotseat.confirmation");
                AutomationProperties.SetName(confirmation, "Confirm new password");
                Controls.Add("confirmation", confirmation);
                body.Children.Add(confirmation);
            }
        }
        if (respond is not null)
        {
            void Reply(bool accepted)
            {
                if (!ReferenceEquals(shown, current))
                { return; }
                string? text = secret ? password?.Text ?? "" : null;
                if (accepted && confirmation is not null && !string.Equals(text, confirmation.Text ?? "", StringComparison.Ordinal))
                {
                    ClearSecrets();
                    message.Text = Detail = "Passwords do not match. Enter the new password twice.";
                    password!.Focus();
                    return;
                }
                ClearSecrets();
                try
                { respond(accepted, text); Refresh(); }
                catch (Exception error) when (error is ArgumentException or InvalidOperationException) { message.Text = error.Message; }
            }
            var accept = new Button { Content = form?.Accept ?? "Continue", IsDefault = form?.Default == "accept", IsEnabled = !invalidForm };
            AutomationProperties.SetAutomationId(accept, "hotseat.continue");
            Controls.Add("continue", accept);
            accept.Background = DesktopTheme.Highlight;
            accept.Foreground = DesktopTheme.Cream;
            accept.Margin = new(0, 0, 8, 4);
            var actions = new WrapPanel { Children = { accept } };
            body.Children.Add(actions);
            accept.Click += (_, _) => Reply(true);
            if (password is not null)
            {
                password.KeyUp += (_, args) =>
                {
                    if (args.Key != Key.Enter || !ReferenceEquals(shown, current))
                    { return; }
                    args.Handled = true;
                    if (confirmation is null)
                    { Reply(true); }
                    else
                    { confirmation.Focus(); }
                };
            }
            if (confirmation is not null)
            { confirmation.KeyUp += (_, args) => { if (args.Key == Key.Enter) { Reply(true); args.Handled = true; } }; }
            if (cancel)
            {
                var decline = new Button { IsDefault = form?.Default == "cancel", Content = form?.Cancel ?? (current is HotseatJoin or HotseatTimerChoice ? "Cancel" : current is HotseatPasswordChange ? "Cancel password change" : "Cancel password check") };
                AutomationProperties.SetAutomationId(decline, "hotseat.cancel");
                Controls.Add("cancel", decline);
                actions.Children.Add(decline);
                decline.Click += (_, _) => Reply(false);
            }
            body.KeyDown += (_, e) =>
            {
                if (e.Handled || e.KeyModifiers != KeyModifiers.None || selection?.IsDropDownOpen == true || !ReferenceEquals(shown, current))
                {
                    return;
                }

                if (e.Key == Key.Escape && cancel)
                { e.Handled = true; Reply(false); }
            };
            Control focus = (Control?)password ?? (Control?)selection ?? (Control?)leader ?? accept;
            Dispatcher.UIThread.Post(() => { if (ReferenceEquals(shown, current) && IsVisible) { focus.Focus(); } });
        }
    }
}
