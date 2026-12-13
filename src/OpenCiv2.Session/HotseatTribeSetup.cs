using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

/// <summary>N01 §8 new-tribe chooser's local setup branch. Its preceding-player cleanup
/// is consumed by N04's roster loop; network claims and in-game joining are separate.</summary>
internal static class HotseatTribeSetup
{
    internal static void Restore(Leader leader)
    {
        leader.LeaderName = leader.LeaderName with { Custom = false };
        leader.Plural = leader.Plural with { Custom = false };
        leader.Adjective = leader.Adjective with { Custom = false };
        foreach (var titles in leader.Titles)
        { for (int gender = 0; gender < titles.Length; ++gender) { titles[gender] = titles[gender] with { Custom = false }; } }
    }
    private static string Name(string text)
    {
        if (text.EnumerateRunes().Count() > 23 || text.Contains('\0'))
        { throw new ArgumentOutOfRangeException(nameof(text), "Setup names require at most 23 characters without NUL"); }
        return text;
    }
    private static void Title(ref CivilizationNames names, int index, string value)
    {
        var titles = names.Titles.ToArray();
        titles[index] = Name(value);
        names.Titles = new(titles);
    }
    internal static bool Select(SessionRuntime runtime, int player, int?[] tribes, IHotseatRosterInteraction services)
    {
        var world = runtime.World;
        var rules = runtime.Process.Rules;
        int last = -1, selected = 0;
        bool Finish()
        {
            if (last >= 0)
            { Restore(rules.Leaders[last]); }
            if (player > 0)
            {
                int previous = tribes[player] ?? throw new InvalidOperationException("Previous setup tribe was not produced");
                Restore(rules.Leaders[previous]);
                world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(rules.Leaders[previous].Color, false);
            }
            return false;
        }
        bool Free(int color) => !world.Globals.HumanPlayers.Contains(color)
            && (unchecked((ushort)world.Multiplayer.Saved.ClaimedHumans) & (1 << color)) == 0;
        while (true)
        {
            if (last >= 0)
            { Restore(rules.Leaders[last]); }
            int gender = services.ChooseGender(runtime.Process.OrdinaryPreferences.Gender);
            if (services.SessionLost || gender < 0)
            { return Finish(); }
            if (gender >= RuleLimits.LeaderGenders)
            { throw new ArgumentOutOfRangeException(nameof(gender)); }
            runtime.Process.OrdinaryPreferences.Gender = (Gender)gender;
            var offered = new List<SetupAvailableTribe>();
            for (int i = 0; i < RuleLimits.Tribes; ++i)
            {
                var leader = rules.Leaders[i];
                int color = leader.Color;
                if (color is < 1 or >= EntityLimits.Civilizations)
                { throw new InvalidOperationException("Tribe has no supported player color"); }
                if (Free(color))
                { Restore(leader); }
                string plural = world.Globals.HumanPlayers.Contains(color) && leader.Plural.Custom ? world.Names[color].Tribe : leader.Plural.Text;
                offered.Add(new(i, plural, leader.Color, Free(color), Free(color) ? leader.Names[gender].Text : ""));
            }
            if (services.SessionLost || !offered.Any(o => o.Enabled))
            { return Finish(); }
            while (!offered[selected].Enabled)
            { selected = (selected + 1) % RuleLimits.Tribes; }
            int? choice = services.ChooseTribe(player, new(offered), selected);
            if (choice is null || services.SessionLost)
            { return Finish(); }
            if (choice < 0)
            { continue; }
            if (choice >= RuleLimits.Tribes || !offered[choice.Value].Enabled)
            { throw new ArgumentOutOfRangeException(nameof(choice), "Tribe was not available"); }
            selected = last = choice.Value;
            var chosen = rules.Leaders[selected];
            int human = chosen.Color;
            world.Globals.PlayerCiv = (sbyte)human;
            runtime.Process.OrdinaryPreferences.Tribe = (short)selected;
            world.Civilizations[human].Tribe = (short)selected;
            world.Civilizations[human].LeaderPortrait = (byte)(selected + (gender == 0 ? 0 : RuleLimits.Tribes));
            world.Multiplayer.LocalHuman = (world.Multiplayer.LocalHuman & ~255) | human;
            world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(human);
            chosen.Female = gender != 0;
            chosen.LeaderName = chosen.Names[gender];
            world.Names[human].Leader = Name(chosen.LeaderName.Text);
            chosen.LeaderName = chosen.LeaderName with { Custom = true };
            bool incorrect = false, passwordAccepted = true;
            while (true)
            {
                world.TurnLoopActive = true;
                if (!world.Multiplayer.Passwords.Pending[human])
                { break; }
                var reply = services.CheckPassword(new((byte)human), world.Names[human].Leader, incorrect);
                var result = LocalPasswordCheck.Reply(world, human, reply.Accepted, reply.Password);
                if (result == LocalPasswordResult.Incorrect)
                { incorrect = true; continue; }
                passwordAccepted = result == LocalPasswordResult.Accepted;
                break;
            }
            void ClearHuman() => world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(human, false);
            if (!passwordAccepted)
            {
                if (services.SessionLost)
                { return Finish(); }
                ClearHuman();
                continue;
            }
            bool custom = services.CustomNamesRequested;
            if (custom)
            {
                world.Names[human].Tribe = Name(chosen.Plural.Text);
                chosen.Plural = chosen.Plural with { Custom = true };
                world.Names[human].Adjective = Name(chosen.Adjective.Text);
                chosen.Adjective = chosen.Adjective with { Custom = true };
                for (int g = 0; g < RuleLimits.Governments; ++g)
                {
                    Title(ref world.Names[human], g, chosen.Titles[g][gender].Text);
                    chosen.Titles[g][gender] = chosen.Titles[g][gender] with { Custom = true };
                }
            }
            bool retry = false;
            while (true)
            {
                var names = world.Names[human];
                var response = services.ChooseNames(custom, new(names.Leader, custom ? names.Tribe : "", custom ? names.Adjective : ""));
                if (response.Action == SetupNameAction.Unavailable)
                { ClearHuman(); return Finish(); }
                if (!custom && response.Names.Leader.Length == 0)
                { continue; }
                if (services.SessionLost)
                { return Finish(); }
                if (response.Action == SetupNameAction.Cancel)
                { ClearHuman(); retry = true; break; }
                if (response.Action != SetupNameAction.Accept && !(custom && response.Action == SetupNameAction.Titles))
                { throw new ArgumentException("Unsupported hotseat name action"); }
                world.Names[human].Leader = Name(response.Names.Leader);
                if (custom)
                {
                    world.Names[human].Tribe = Name(response.Names.Plural);
                    world.Names[human].Adjective = Name(response.Names.Adjective);
                }
                if (response.Action != SetupNameAction.Titles)
                { break; }
                var titles = services.ChooseTitles(new(world.Names[human].Titles));
                if (titles.Status == SetupTitleStatus.Unavailable)
                { ClearHuman(); return Finish(); }
                if (services.SessionLost)
                { return Finish(); }
                if (titles.Status == SetupTitleStatus.Accept)
                { for (int g = 0; g < RuleLimits.Governments; ++g) { Title(ref world.Names[human], g, titles.Titles.Values[g]); } }
                else if (titles.Status != SetupTitleStatus.Cancel)
                { throw new ArgumentException("Unsupported title editor result"); }
            }
            if (retry)
            { continue; }
            int style = services.ChooseCityStyle(chosen.CityStyle, world.Names[human].CityStyle);
            if (services.SessionLost)
            { return Finish(); }
            if (style < 0)
            { ClearHuman(); continue; }
            if (style > 3)
            { throw new ArgumentOutOfRangeException(nameof(style), "City style must be 0..3"); }
            world.Names[human].CityStyle = (short)style;
            tribes[player + 1] = selected;
            return true;
        }
    }
}
