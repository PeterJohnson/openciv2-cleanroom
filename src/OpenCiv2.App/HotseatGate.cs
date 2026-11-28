using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using OpenCiv2.Core;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Concealed N04 handoff/access prompts. No password value enters observations.</summary>
internal sealed class HotseatGate(HotseatDesktopGame owner) : Border
{
    private object? shown;
    private bool shownStopped;
    private TextBox? password;
    private string title = "";
    public Dictionary<string, Control> Controls { get; } = [];
    public string Title => title;
    public string Detail { get; private set; } = "";
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    { password?.Clear(); base.OnDetachedFromVisualTree(e); }
    public void Refresh()
    {
        object? current = (object?)owner.PasswordChange ?? owner.Access ?? (object?)(owner.Handoff is { ReadyForReply: true } handoff ? handoff : null);
        IsVisible = owner.Player is null || owner.PasswordChange is not null;
        if (!IsVisible)
        {
            password?.Clear();
            password = null;
            Child = null;
            Controls.Clear();
            shown = null;
            title = Detail = "";
            return;
        }
        if (ReferenceEquals(shown, current) && Child is not null && shownStopped == owner.Stopped)
        { return; }
        password?.Clear();
        password = null;
        Controls.Clear();
        shown = current;
        shownStopped = owner.Stopped;
        Background = Brushes.White;
        Padding = new(30);
        var body = new StackPanel
        {
            Spacing = 16,
            MaxWidth = 650,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        Child = body;
        title = owner.Stopped ? "Hotseat game ended" : !owner.Ready ? "Loading hotseat game…" : "Preparing the next turn…";
        string detail = owner.Stopped ? owner.Failure : "Private views are concealed.";
        Action<bool, string?>? respond = null;
        bool secret = false, cancel = false;
        if (current is HotseatPasswordChange change)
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
        body.Children.Add(new TextBlock { Text = title, FontSize = 26, TextWrapping = TextWrapping.Wrap });
        Detail = detail;
        var message = new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap };
        body.Children.Add(message);
        if (secret)
        {
            password = new() { PasswordChar = '●', MaxLength = 31, IsUndoEnabled = false, PlaceholderText = "Password" };
            AutomationProperties.SetAutomationId(password, "hotseat.password");
            Controls.Add("password", password);
            body.Children.Add(password);
        }
        if (respond is not null)
        {
            void Reply(bool accepted)
            {
                if (!ReferenceEquals(shown, current))
                { return; }
                string? text = secret ? password?.Text ?? "" : null;
                password?.Clear();
                try
                { respond(accepted, text); Refresh(); }
                catch (Exception error) when (error is ArgumentException or InvalidOperationException) { message.Text = error.Message; }
            }
            var accept = new Button { Content = "Continue" };
            AutomationProperties.SetAutomationId(accept, "hotseat.continue");
            Controls.Add("continue", accept);
            body.Children.Add(accept);
            accept.Click += (_, _) => Reply(true);
            if (password is not null)
            { password.KeyUp += (_, args) => { if (args.Key == Key.Enter) { Reply(true); args.Handled = true; } }; }
            if (cancel)
            {
                var decline = new Button { Content = current is HotseatPasswordChange ? "Cancel password change" : "Cancel password check" };
                AutomationProperties.SetAutomationId(decline, "hotseat.cancel");
                Controls.Add("cancel", decline);
                body.Children.Add(decline);
                decline.Click += (_, _) => Reply(false);
            }
            Control focus = password ?? (Control)accept;
            Dispatcher.UIThread.Post(() => { if (ReferenceEquals(shown, current) && IsVisible) { focus.Focus(); } });
        }
    }
}
