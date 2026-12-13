using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum WorldSource { Generated, PremadeCylindrical, PremadeFlat }
public abstract record WorldSizeChoice
{
    private protected WorldSizeChoice() { }

    public sealed record Preset(int Row) : WorldSizeChoice;

    public sealed record Custom : WorldSizeChoice;
}
public enum CustomSizeStatus { Accepted, Cancelled, Unavailable }
public sealed record CustomSizeResponse(CustomSizeStatus Status, string Width, string Height);
public interface IWorldSizeInteraction
{
    // 0=small, 2=large, other nonnegative=normal; negative cancels.
    WorldSizeChoice ChoosePreset(WorldSize rememberedPreset);

    CustomSizeResponse ChooseCustom(string widthDefault, string heightDefault);
}
public abstract record WorldParameterChoice
{
    private protected WorldParameterChoice() { }

    public sealed record Selected(int Row) : WorldParameterChoice;

    public sealed record Random : WorldParameterChoice;
}
public abstract record SetupNumericChoice
{
    private protected SetupNumericChoice() { }

    public sealed record Selected(int Row) : SetupNumericChoice;

    public sealed record Random : SetupNumericChoice;
}
// Setup choices carry logical Unicode text; file encodings belong to the adapters.
public sealed record SetupTribeOption(int Tribe, string Plural, short PreferredColor, string Leader = "");
public sealed record SetupTribeChoice(int Tribe = -1, bool Custom = false);
public sealed record SetupAdvancedChoices(bool SimplifiedCombat = false, bool FlatWorld = false,
    bool PickOpponents = false, bool AcceleratedStartup = false, bool Bloodlust = false, bool NoRestart = false);
// F05 deliberately ignores the modal result, including cancellation.
public sealed record SetupAdvancedResponse(int ModalResult, SetupAdvancedChoices Checks);
public enum SetupNameAction { Accept, Cancel, Unavailable, Titles, Portrait }
public sealed record SetupNames(string Leader, string Plural, string Adjective);
public sealed record SetupNameResponse(SetupNameAction Action, SetupNames Names);
public sealed record GovernmentTitles
{
    public OwnedList<string> Values { get; }

    public GovernmentTitles(IEnumerable<string> values)
    {
        Values = new(values);
        if (Values.Count != 7)
        {
            throw new ArgumentException("Seven government titles are required.", nameof(values));
        }
    }
}
public enum SetupTitleStatus { Accept, Cancel, Unavailable }
public sealed record SetupTitleResponse(SetupTitleStatus Status, GovernmentTitles Titles);
public readonly record struct AccelerationYears(uint First, uint Second, uint Third);
public interface IGameOptionsInteraction
{
    int ChooseDifficulty(Difficulty remembered);

    int ChooseRules(RuleSelection remembered);

    SetupNumericChoice ChooseOpponents(short remembered);

    SetupNumericChoice ChooseBarbarians(short remembered);

    SetupAdvancedResponse ChooseAdvanced(SetupAdvancedChoices defaults);

    int ChooseAcceleration(AccelerationYears years, short remembered);
}
public interface IPlayerSetupInteraction : IGameOptionsInteraction
{
    int ChooseGender(Gender remembered);

    SetupTribeChoice ChooseTribe(OwnedList<SetupTribeOption> options, short remembered);

    SetupNameResponse ChooseNames(bool custom, SetupNames current);

    SetupTitleResponse ChooseTitles(GovernmentTitles current);

    void ChoosePortrait(CivilizationSlot civilization);

    int ChooseCityStyle(short tribeStyle, short currentOverride);

    SetupNumericChoice ChooseOpponentTribe(CivilizationSlot civilization, OwnedList<SetupTribeOption> options);
}
public sealed record PlayerSetupResult(bool Accepted = false, bool PickOpponents = false, int Acceleration = 0);

public sealed record SetupMultiplayerChoices(bool OpenGame = false, bool KillOnRetirement = false,
    bool ShowHumanStarts = false, bool ChatFromStart = false, bool DoubleProduction = false,
    bool DoubleMovement = false, bool Simultaneous = false);
public sealed record SetupMultiplayerResponse(int ModalResult, SetupMultiplayerChoices Checks);
public sealed record SetupTimerTextResponse(int ModalResult, string? Text, bool Available = true);
public interface ISetupTimerInteraction
{
    int ChooseTimer(short remembered);
    SetupTimerTextResponse ChooseCustomTimer(string rememberedText);
}
public interface IHotseatOptionsInteraction : IGameOptionsInteraction, ISetupTimerInteraction
{
    // Chat and simultaneous movement are disabled in hotseat. Remembered defaults
    // remain visible; the caller separately forces their live values off.
    SetupMultiplayerResponse ChooseMultiplayer(SetupMultiplayerChoices defaults, bool simultaneousAvailable);
}

public sealed record SetupPlayerCountOption(int Choice, int Players, bool Enabled);
public sealed record SetupAvailableTribe(int Tribe, string Plural, short PreferredColor, bool Enabled, string Leader = "");
public sealed record SetupPasswordResponse(bool Accepted, string? Password = null);
public interface IHotseatRosterInteraction
{
    int ChoosePlayerCount(OwnedList<SetupPlayerCountOption> options, short remembered);
    int ChooseGender(Gender remembered);
    // Null denotes unavailable tribe content; a negative choice returns to Gender.
    int? ChooseTribe(int player, OwnedList<SetupAvailableTribe> options, int selected);
    // Read after password checking, since it is the current selected naming mode.
    bool CustomNamesRequested { get; }
    bool SessionLost => false;
    SetupPasswordResponse CheckPassword(CivilizationSlot civilization, string leader, bool incorrect);
    SetupNameResponse ChooseNames(bool custom, SetupNames current);
    SetupTitleResponse ChooseTitles(GovernmentTitles current);
    int ChooseCityStyle(short tribeStyle, short currentOverride);
    // 21 is Random. Negative ends this void child; previous selections survive.
    int ChooseOpponentTribe(CivilizationSlot civilization, int opponent, OwnedList<SetupTribeOption> options);
}
