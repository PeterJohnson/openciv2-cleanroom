using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace OpenCiv2.App;

public sealed partial class SeamApp
{
    private static void EnableWindowsFullscreen(Window window)
    {
        if (!OperatingSystem.IsWindows())
        { return; }

        var previous = WindowState.Normal;
        bool pressed = false;
        window.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.Alt)
            { return; }
            e.Handled = true;
            if (pressed)
            { return; }
            pressed = true;
            if (window.WindowState == WindowState.FullScreen)
            { window.WindowState = previous; }
            else
            {
                previous = window.WindowState;
                window.WindowState = WindowState.FullScreen;
            }
        }, RoutingStrategies.Tunnel);
        window.AddHandler(InputElement.KeyUpEvent, (_, e) =>
        {
            if (e.Key == Key.Enter && pressed)
            {
                pressed = false;
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        window.Deactivated += (_, _) => pressed = false;
    }
}
