using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    public event Action? LargeExplosion;

    void INetworkDecisions.ProductionChange(ProductionWonderNotice notice)
    {
        int kind = notice.Kind switch
        {
            ProductionWonderNoticeKind.Start => 18,
            ProductionWonderNoticeKind.Switch => 19,
            ProductionWonderNoticeKind.Abandon => 20,
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        };
        // C06 supplies arguments starting at 1. Never disclose the producing city.
        SendText(255, kind, 39 + notice.Wonder, 8, notice.PreviousName is { } old
            ? ["", notice.Civilization, old, notice.Name] : ["", notice.Civilization, notice.Name]);
    }

    void INetworkDecisions.AlmostWonder(AlmostWonderNotice notice)
    {
        int item = 39 + notice.Wonder;
        var rules = runtime.Process.Rules;
        SendText(255, 74, item, 0, [CivilizationText.Adjective(World, rules, notice.Owner), rules.Definitions.Improvements[item].Identity.Name]);
    }

    void INetworkDecisions.Manhattan(int viewer, CitySlot city) =>
        SendText(viewer, 70, city.Value, 0, []);

    void INetworkDecisions.CapitalMoved(string city, string adjective) =>
        SendText(255, 72, 0, 0, [city, adjective]);

    void INetworkDecisions.Built(ImprovementCompletionNotice notice) =>
        SendText(255, 71, notice.Wonder ?? -1, notice.Improvement,
            [notice.CityName, notice.ItemName, notice.Adjective, Label(notice.WordingLabel, "built")]);

    private void ReceiveProduction(ArgumentMessage message)
    {
        int kind = message.Arguments[0];
        int count = kind switch { 18 or 20 => 3, 19 or 71 => 4, 70 => 0, _ => 2 };
        if (!ReadText(message, count, false, out var names, out _))
        { return; }
        if (kind == 20 && names[0].Length != 0)
        { ReceiveCapture(message); return; }
        QueuePopup(() =>
        {
            string Text(CityNoticeTextKind id, CityNoticeTextValues values, string fallback) =>
                Current().CityNoticeText?.Invoke(id, values) ?? fallback;
            if (kind == 70)
            { LargeExplosion?.Invoke(); }
            string line = kind switch
            {
                18 => $"The {names[1]} have started building {names[2]}.",
                19 => $"The {names[1]} have switched from building {names[2]} to {names[3]}.",
                20 => $"The {names[1]} have abandoned building {names[2]}.",
                70 => ManhattanText(),
                71 => Text(CityNoticeTextKind.WonderBuilt, new(City: names[0], Item: RuleText.Display(names[1]), Adjective: names[2]),
                    $"The {names[2]} civilization completed {RuleText.Display(names[1])} in {names[0]}."),
                72 => Text(CityNoticeTextKind.CapitalMoved, new(City: names[0], Adjective: names[1]),
                    $"The {names[1]} civilization has moved its capital to {names[0]}."),
                74 => Text(CityNoticeTextKind.AlmostWonder, new(Item: RuleText.Display(names[1]), Adjective: names[0]),
                    $"The {names[0]} civilization is nearing completion of {RuleText.Display(names[1])}."),
                _ => throw new ArgumentOutOfRangeException(nameof(message))
            };
            return new EventText(new(Local, new([line])), recipient);
            string ManhattanText()
            {
                var item = RuleText.Display(runtime.Process.Rules.Definitions.Improvements[39 + WonderIds.Manhattan].Identity.Name);
                return Text(CityNoticeTextKind.Manhattan, new(Item: item), $"{item} is complete. Nuclear weapons can now be built.");
            }
        });
    }
}
