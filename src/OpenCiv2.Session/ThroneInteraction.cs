using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

internal static class ThroneInteraction
{
    public const int Decline = -1;
    public static int Id(ThroneSelection choice) => choice.Kind == ThroneUpgradeKind.Overlay ? 100 + choice.Index : choice.Index;
    public static ThroneSelection? Selection(int choice) => choice == Decline ? null : new(choice >= 100 ? ThroneUpgradeKind.Overlay : ThroneUpgradeKind.Piece,
        choice >= 100 ? choice - 100 : choice);
    public static void Accepted(OperationContext context, ThroneUpgrade upgrade, ThroneSelection selected) =>
        context.Effect("throne.upgraded", new([new("civilization", new CommandValue.Integer(upgrade.Civilization)),
            new("kind", new CommandValue.Text(selected.Kind.ToString())), new("index", new CommandValue.Integer(selected.Index))]));
    public static InteractionSpec Prompt(OperationContext context, ThroneUpgrade upgrade, Func<int, ParticipantId> recipient, ThroneUpgradeText? text = null)
        => Prompt(upgrade.Capture(), recipient, text);
    public static InteractionSpec Prompt(ThroneUpgradeState upgrade, Func<int, ParticipantId> recipient, ThroneUpgradeText? text = null)
    {
        var options = ThroneUpgrade.Choices(upgrade).Select(c => new InteractionOption(Id(c),
            c.Kind == ThroneUpgradeKind.Overlay ? $"Add decoration {c.Index + 1}"
                : $"Improve feature {c.Index + 1}: level {upgrade.Room[c.Index]} → {upgrade.Room[c.Index] + 1}")).Append(new InteractionOption(Decline, "Leave room unchanged")).ToArray();
        string body = (text?.Introduction is { } intro ? intro + "\n\n" : "") + (text?.Selection ?? "Choose an upgrade.");
        return new("Throne room\n" + body, recipient(upgrade.Civilization),
            new CommandValue.Integer(upgrade.Civilization), new(options.Select(o => o.Value)))
        { Options = new(options) };
    }
}
