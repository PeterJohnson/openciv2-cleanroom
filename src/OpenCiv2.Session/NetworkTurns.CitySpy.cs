using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    public event Action? MediumExplosion;

    void INetworkDecisions.CitySpy(CityMissionContext mission, CitySpyAction action, int item, string? name)
    {
        int victim = mission.Victim, actor = mission.Actor;
        if (victim == Local || !World.Globals.HumanPlayers.Contains(victim) || World.Multiplayer.Saved.AutoplayActive)
        { return; }
        var rules = runtime.Process.Rules;
        ref var city = ref World.Entities.Cities.At(mission.City);
        string plural = CivilizationText.Plural(World, rules, actor);
        string adjective = CivilizationText.Adjective(World, rules, actor);
        switch (action)
        {
            case CitySpyAction.Embassy:
                SendText(victim, 85, mission.InitialType.Value, 0, [plural]);
                break;
            case CitySpyAction.Investigation:
                SendText(victim, 86, mission.InitialType.Value, 0, [plural, city.Name]);
                break;
            case CitySpyAction.Theft:
                SendText(victim, 87, actor, 0, [plural, rules.Definitions.Advances[item].Identity.Name]);
                break;
            case CitySpyAction.Detected:
                SendText(victim, 88, 0, 0, [rules.Definitions.Units[item].Identity.Name, adjective]);
                break;
            case CitySpyAction.Building:
                Synchronize();
                CombatPacket(victim, 114, [city.Position.X, city.Position.Y, 0, 0, 0, 0]);
                CombatPacket(victim, 136, [mission.City.Value, 0, 0, 0, 0, 0]);
                SendText(victim, 89, item, actor, [city.Name, adjective, name!]);
                break;
            case CitySpyAction.Production:
                SendText(victim, 90, actor, 0, [city.Name, adjective, name!]);
                break;
            case CitySpyAction.Water:
                SendText(victim, 91, 0, 0, [city.Name, adjective]);
                break;
        }
    }

    private void CitySpyReport(ArgumentMessage message)
    {
        int kind = message.Arguments[0];
        int count = kind switch { 85 => 1, 89 or 90 => 3, _ => 2 };
        if (!ReadText(message, count, false, out var text, out _))
        { return; }
        string line = kind switch
        {
            85 => $"The {text[0]} established an embassy with your civilization.",
            86 => $"The {text[0]} investigated {text[1]}.",
            87 => $"The {text[0]} stole {text[1]} from you.",
            88 => $"Your {text[0]} caught a {text[1]} agent trying to steal technology.",
            89 => $"A {text[1]} agent destroyed {text[2]} in {text[0]}.",
            90 => $"A {text[1]} agent sabotaged production of {text[2]} in {text[0]}.",
            91 => $"A {text[1]} agent poisoned the water supply in {text[0]}.",
            _ => throw new ArgumentOutOfRangeException(nameof(message))
        };
        int actor = message.Arguments[kind == 89 ? 4 : 3];
        decisions.Enqueue(() =>
        {
            if (kind is 87 or 89 or 90 && actor is >= 1 and <= 7 &&
                CivilizationKnowledge.KnowsAdvance(World.Civilizations, actor, AdvanceIds.Gunpowder))
            { MediumExplosion?.Invoke(); }
            else
            { SpySound?.Invoke(); }
            return new EventText(new(Local, new([line])), recipient);
        });
    }
}
