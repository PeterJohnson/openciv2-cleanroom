using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using OpenCiv2.Core;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private async Task ChangeNetworkPassword(INetworkSetup network)
    {
        if (TopLevel.GetTopLevel(this) is not Window parent || !owner.CanSave)
        {
            return;
        }
        var operation = network.BeginPasswordChange();
        var prompt = new TextBlock();
        var input = new TextBox { PasswordChar = '●', IsUndoEnabled = false, MaxLength = 31 };
        var ok = new Button { Content = "OK", IsDefault = true };
        var cancel = new Button { Content = "Cancel" };
        var window = new Window
        {
            Title = "Change civilization password",
            Width = 400,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(16),
                Spacing = 10,
                Children = { prompt, input, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { ok, cancel } } }
            }
        };
        void Update()
        {
            prompt.Text = operation.Phase switch
            {
                LocalPasswordChangePhase.OldPassword => "Enter the current password.",
                LocalPasswordChangePhase.NewPassword => "Enter a new password or leave blank to clear it.",
                LocalPasswordChangePhase.IncorrectPassword => "Incorrect password.",
                _ => "Password changed."
            };
            input.IsVisible = cancel.IsVisible = operation.Phase is LocalPasswordChangePhase.OldPassword or LocalPasswordChangePhase.NewPassword;
            input.Focus();
        }
        ok.Click += (_, _) =>
        {
            if (input.Text?.Any(c => c > 255 || c == '\0') == true)
            {
                prompt.Text = "Use classic single-byte characters.";
                return;
            }
            operation.Reply(true, input.Text ?? "");
            input.Clear();
            if (operation.Phase == LocalPasswordChangePhase.Completed)
            {
                window.Close();
            }
            else
            {
                Update();
            }
        };
        cancel.Click += (_, _) => window.Close();
        window.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                window.Close();
            }
        };
        window.Opened += (_, _) => Update();
        try
        {
            await window.ShowDialog(parent);
        }
        finally
        {
            input.Clear();
            if (operation.Phase != LocalPasswordChangePhase.Completed)
            {
                operation.Reply(false);
            }
        }
    }
}
