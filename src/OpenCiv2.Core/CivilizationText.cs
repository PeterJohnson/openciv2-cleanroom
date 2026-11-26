using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

/// <summary>F02 logical names and F03/P04 installed versus custom markers. Resolve at the
/// owning operation's text-capture point; saved custom fields are not default display names.</summary>
public static class CivilizationText
{
    public static string Leader(GameState world, RuleState rules, int owner)
    {
        var name = rules.Leaders[world.Civilizations[owner].Tribe].LeaderName;
        return name.Custom ? world.Names[owner].Leader : name.Text;
    }
    public static string Plural(GameState world, RuleState rules, int owner)
    {
        var name = rules.Leaders[world.Civilizations[owner].Tribe].Plural;
        return name.Custom ? world.Names[owner].Tribe : name.Text;
    }
    public static string Adjective(GameState world, RuleState rules, int owner)
    {
        var name = rules.Leaders[world.Civilizations[owner].Tribe].Adjective;
        return name.Custom ? world.Names[owner].Adjective : name.Text;
    }
    public static string Title(GameState world, RuleState rules, int owner)
    {
        var civ = world.Civilizations[owner];
        var name = rules.Leaders[civ.Tribe].Titles[(int)civ.Government][civ.Flags.FemaleLeader ? 1 : 0];
        return name.Custom ? world.Names[owner].Titles[(int)civ.Government] : name.Text;
    }
}
