using System.Runtime.CompilerServices;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

/// <summary>Local consequences for the seat that owns this confirmation.</summary>
public sealed record DepartureDisplay(string Consequences)
{
    private static readonly ConditionalWeakTable<InteractionSpec, DepartureDisplay> displays = new();
    public static DepartureDisplay? Read(InteractionSpec spec) => displays.TryGetValue(spec, out var value) ? value : null;

    internal static InteractionSpec Confirm(bool retire, int? participants = null, bool network = false)
    {
        var spec = new InteractionSpec(retire ? "Retire from this game?" : "Quit this game?", null, null, new([0, 1]))
        { Options = new([new(0, "Keep playing"), new(1, retire ? "Retire" : "Quit game")]) };
        string outcome = participants switch
        {
            > 1 when network => "You will leave the game. The other players can continue.",
            > 1 => "Your civilization will leave the game. The other players can continue.",
            null => "You will return to the title screen. Unsaved changes will be lost.",
            _ when network => "You are the last player. The network game will end.",
            _ => "You are the last player. The hotseat game will end."
        };
        displays.Add(spec, new((retire ? "View the final reports first. " : "") + outcome));
        return spec;
    }
}
