using OpenCiv2.Core.City;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerCombatPresentation
{
    public void Notice(CaptureNotice notice) => Tell(notice.Viewer, CaptureText(Current, notice), capture: notice);

    internal static string CaptureText(OperationContext context, CaptureNotice notice) =>
        notice.Kind switch
        {
            CaptureNoticeKind.Incited => MovementText.Read(context, MovementTextKind.CaptureIncited, $"{notice.CityName} has revolted against the {notice.LoserName} and joined the {notice.WinnerName} civilization.", new(City: notice.CityName, Loser: notice.LoserName, Winner: notice.WinnerName)),
            CaptureNoticeKind.PalaceEscape => MovementText.Read(context, MovementTextKind.CapturePalaceEscape, $"The {notice.LoserName} government has escaped to {notice.CityName}, spending {notice.NumericArgument} gold to establish its new capital.", new(Loser: notice.LoserName, City: notice.CityName, Number: MovementText.Number(notice.NumericArgument))),
            CaptureNoticeKind.AbandonedWonder => MovementText.Read(context, MovementTextKind.CaptureAbandonedWonder, $"The {notice.LoserName} have abandoned work on {notice.ImprovementName} after losing {notice.CityName}.", new(Loser: notice.LoserName, Wonder: notice.ImprovementName, City: notice.CityName)),
            CaptureNoticeKind.StillOneWonder => MovementText.Read(context, MovementTextKind.CaptureStillOneWonder, $"The {notice.LoserName} continue building {notice.ImprovementName} in one other city after losing {notice.CityName}.", new(Loser: notice.LoserName, Wonder: notice.ImprovementName, City: notice.CityName)),
            CaptureNoticeKind.StillWonders => MovementText.Read(context, MovementTextKind.CaptureStillWonders, $"The {notice.LoserName} continue building {notice.ImprovementName} in {notice.NumericArgument} other cities after losing {notice.CityName}.", new(Loser: notice.LoserName, Wonder: notice.ImprovementName, Number: MovementText.Number(notice.NumericArgument), City: notice.CityName)),
            CaptureNoticeKind.CapturedWonder => MovementText.Read(context, MovementTextKind.CaptureCapturedWonder, $"You captured {notice.ImprovementName} in {notice.CityName}.", new(Wonder: notice.ImprovementName, City: notice.CityName)),
            CaptureNoticeKind.LostWonder => MovementText.Read(context, MovementTextKind.CaptureLostWonder, $"You lost {notice.ImprovementName} in {notice.CityName} to the {notice.WinnerName}.", new(Wonder: notice.ImprovementName, City: notice.CityName, Winner: notice.WinnerName)),
            CaptureNoticeKind.Capture => notice.Restored ? MovementText.Read(context, MovementTextKind.RecaptureCapture, $"The {notice.WinnerName} have recaptured {notice.CityName} from the {notice.LoserName} civilization. Plunder: {notice.NumericArgument} gold.", new(Winner: notice.WinnerName, City: notice.CityName, Loser: notice.LoserName, Number: MovementText.Number(notice.NumericArgument))) : MovementText.Read(context, MovementTextKind.CaptureCapture, $"The {notice.WinnerName} have captured {notice.CityName} from the {notice.LoserName} civilization. Plunder: {notice.NumericArgument} gold.", new(Winner: notice.WinnerName, City: notice.CityName, Loser: notice.LoserName, Number: MovementText.Number(notice.NumericArgument))),
            CaptureNoticeKind.WinnerAlly => notice.Restored ? MovementText.Read(context, MovementTextKind.RecaptureWinnerAlly, $"Your allies, the {notice.WinnerName}, have recaptured {notice.CityName} from the {notice.LoserName} civilization.", new(Winner: notice.WinnerName, City: notice.CityName, Loser: notice.LoserName)) : MovementText.Read(context, MovementTextKind.CaptureWinnerAlly, $"Your allies, the {notice.WinnerName}, have captured {notice.CityName} from the {notice.LoserName} civilization.", new(Winner: notice.WinnerName, City: notice.CityName, Loser: notice.LoserName)),
            CaptureNoticeKind.LoserAlly => MovementText.Read(context, MovementTextKind.CaptureLoserAlly, $"Your allies, the {notice.LoserName}, have lost {notice.CityName} to the {notice.WinnerName}.", new(Loser: notice.LoserName, City: notice.CityName, Winner: notice.WinnerName)),
            CaptureNoticeKind.General => notice.Restored ? MovementText.Read(context, MovementTextKind.RecaptureGeneral, $"The {notice.WinnerName} have recaptured {notice.CityName} from the {notice.LoserName} civilization.", new(Winner: notice.WinnerName, City: notice.CityName, Loser: notice.LoserName)) : MovementText.Read(context, MovementTextKind.CaptureGeneral, $"The {notice.WinnerName} have captured {notice.CityName} from the {notice.LoserName} civilization.", new(Winner: notice.WinnerName, City: notice.CityName, Loser: notice.LoserName)),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        };

    public void Opening(CombatOpeningPresentation presentation)
    {
        Focus(presentation.Target, presentation.Recipient);
        if (PlayCue is not null && presentation.Recipient == viewer() && presentation.Sound is { } cue &&
            Disclosed(presentation.Attacker.Slot, presentation.Origin, presentation.Recipient) &&
            Disclosed(presentation.Defender.Slot, presentation.Target, presentation.Recipient))
        {
            Sound(cue.Sound, cue.Argument);
        }

        foreach (var notice in presentation.Notices)
        {
            Tell(presentation.Recipient, OpeningText(Current, notice.Kind, notice.Arguments));
        }
    }

    internal static string OpeningText(OperationContext context, CombatOpeningNoticeKind kind,
        IReadOnlyList<string> arguments) => kind switch
        {
            CombatOpeningNoticeKind.MissileAttack => MovementText.Read(context, MovementTextKind.OpeningMissileAttack, $"A missile attack is approaching {arguments[0]}.", new(Argument0: arguments[0])),
            CombatOpeningNoticeKind.PearlHarbor => MovementText.Read(context, MovementTextKind.OpeningPearlHarbor, $"A {arguments[0]} {arguments[1]} is attacking {arguments[2]} ships.", new(Argument0: arguments[0], Argument1: arguments[1], Argument2: arguments[2])),
            CombatOpeningNoticeKind.Battery => MovementText.Read(context, MovementTextKind.OpeningBattery, $"{arguments[1]} defends {arguments[2]} against this attack.", new(Argument1: arguments[1], Argument2: arguments[2])),
            CombatOpeningNoticeKind.BatteryWithSdi => MovementText.Read(context, MovementTextKind.OpeningBatteryWithSdi, $"{arguments[1]} and {arguments[3]} defend {arguments[2]} against this attack.", new(Argument1: arguments[1], Argument3: arguments[3], Argument2: arguments[2])),
            CombatOpeningNoticeKind.Scramble => MovementText.Read(context, MovementTextKind.OpeningScramble, $"A {arguments[0]} {arguments[1]} scrambles to defend {arguments[2]}.", new(Argument0: arguments[0], Argument1: arguments[1], Argument2: arguments[2])),
            CombatOpeningNoticeKind.AmphibiousAttack => MovementText.Read(context, MovementTextKind.OpeningAmphibiousAttack, $"A {arguments[1]} {arguments[2]} is making an amphibious attack.", new(Argument1: arguments[1], Argument2: arguments[2])),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
}
