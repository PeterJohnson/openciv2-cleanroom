using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public enum HotseatJoinPhase { Civilization, Name, Password, Gender, Notice }
public sealed record HotseatJoin(HotseatJoinPhase Phase, string Message,
    OwnedList<ScenarioLocalCivilizationOption>? Options = null, string? Name = null, bool Female = false);

public sealed partial class HotseatGame
{
    public HotseatJoin? PendingJoin { get; private set; }
    public bool CanJoin => CanSave && runtime.World.Multiplayer.Saved.OpenGame && normalSeat is not null;
    private CivilizationSet previousHumans;
    private int previousLocal;
    private sbyte previousPlayer;

    // N04 §6. Keep the active player's phase suspended through retries. Neither
    // the picker nor the incoming participant receives a gameplay controller.
    public void BeginJoin()
    {
        RequireRunning();
        if (!CanJoin)
        { throw new InvalidOperationException("Joining requires an open game at human input."); }
        runtime.SinglePlayerRecorder?.Invalidate();
        advancing = true;
        try
        {
            var world = runtime.World;
            previousLocal = world.Multiplayer.LocalHuman;
            previousPlayer = world.Globals.PlayerCiv;
            previousHumans = world.Globals.HumanPlayers;
            world.Globals.HumanPlayers = world.Multiplayer.HotseatParticipants;
            effects.StopHumanTimer();
            Conceal();
            OfferCivilizations();
        }
        catch { FailClosed("hotseat_join_failed"); throw; }
        finally { advancing = false; }
    }

    private void OfferCivilizations()
    {
        var world = runtime.World;
        var rules = runtime.Process.Rules;
        var choices = new OwnedList<ScenarioLocalCivilizationOption>(Enumerable.Range(1, EntityLimits.PlayerCivilizations)
            .Where(c => world.Globals.CivsAlive.Contains(c))
            .Select(c => new ScenarioLocalCivilizationOption(c, CivilizationText.Plural(world, rules, c),
                CivilizationText.Leader(world, rules, c), world.Civilizations[c].CityCount,
                world.Civilizations[c].MilitaryCount, !world.Globals.HumanPlayers.Contains(c))));
        int count = choices.Count(c => !c.Enabled);
        PendingJoin = count == EntityLimits.PlayerCivilizations
            ? new(HotseatJoinPhase.Notice, $"The game already has {count} players.")
            : choices.Any(c => c.Enabled)
                ? new(HotseatJoinPhase.Civilization, "Choose an available civilization.", choices)
                : new(HotseatJoinPhase.Notice, "No computer civilizations remain.");
    }

    public void AnswerJoin(HotseatJoin expected, bool accepted, int choice = 0, string? text = null)
    {
        RequireRunning();
        ArgumentNullException.ThrowIfNull(expected);
        if (!ReferenceEquals(expected, PendingJoin))
        { throw new InvalidOperationException("Stale join prompt."); }
        var world = runtime.World;
        var rules = runtime.Process.Rules;
        int selected = world.Multiplayer.LocalHuman;
        switch (expected.Phase)
        {
            case HotseatJoinPhase.Civilization when accepted:
                if (!expected.Options!.Any(c => c.Civilization == choice && c.Enabled))
                { throw new ArgumentException("Choose an available civilization."); }
                world.Multiplayer.LocalHuman = choice;
                world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(choice);
                PendingJoin = new(HotseatJoinPhase.Name, "Enter the new leader’s name.", Name: CivilizationText.Leader(world, rules, choice));
                return;
            case HotseatJoinPhase.Name when accepted:
                if (text is null || text.Contains('\0') || text.EnumerateRunes().Count() > 23)
                { throw new ArgumentException("Enter up to 23 characters."); }
                world.Names[selected].Leader = text;
                rules.Leaders[world.Civilizations[selected].Tribe].LeaderName = new(text, Custom: true);
                if (world.Multiplayer.Passwords.Pending[selected])
                {
                    PendingJoin = new(HotseatJoinPhase.Password, "Enter this player’s password.");
                    return;
                }
                OfferGender();
                return;
            case HotseatJoinPhase.Password:
                var result = LocalPasswordCheck.Reply(world, selected, accepted, text);
                if (result == LocalPasswordResult.Incorrect)
                { PendingJoin = expected with { Message = "Incorrect password. Try again." }; return; }
                if (result == LocalPasswordResult.Accepted)
                { OfferGender(); return; }
                break;
            case HotseatJoinPhase.Gender when accepted:
                if (choice is not (0 or 1))
                { throw new ArgumentOutOfRangeException(nameof(choice)); }
                // N04 deliberately addresses two different tribes here.
                var leader = rules.Leaders[world.Civilizations[previousPlayer].Tribe];
                leader.Female = choice != 0;
                world.Civilizations[selected].Flags.FemaleLeader = choice != 0;
                for (int g = 0; g < RuleLimits.Governments; ++g)
                {
                    var defaults = rules.Definitions.Governments[g].Titles;
                    leader.Titles[g][0] = new(RuleText.Display(defaults.Male));
                    leader.Titles[g][1] = new(RuleText.Display(defaults.Female));
                }
                if (!seats.ContainsKey(selected))
                { seats.Add(selected, runtime.AddParticipant(new((byte)selected))); }
                PendingJoin = new(HotseatJoinPhase.Notice, $"The {CivilizationText.Plural(world, rules, selected)} have joined the game.");
                return;
            case HotseatJoinPhase.Civilization:
            case HotseatJoinPhase.Notice:
                world.Multiplayer.LocalHuman = previousLocal;
                world.Globals.PlayerCiv = previousPlayer;
                world.Multiplayer.HotseatParticipants = world.Globals.HumanPlayers;
                world.Globals.HumanPlayers = previousHumans;
                PendingJoin = null;
                runtime.Publish();
                world.Multiplayer.Passwords.Pending[previousLocal] = world.Multiplayer.Passwords.Present[previousLocal];
                Access(normalSeat!.Value, null, true);
                effects.StartHumanTimer();
                return;
        }
        world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(selected, false);
        OfferCivilizations();

        void OfferGender() => PendingJoin = new(HotseatJoinPhase.Gender, "Choose the leader’s gender.",
            Female: rules.Leaders[world.Civilizations[previousPlayer].Tribe].Female);
    }
}
