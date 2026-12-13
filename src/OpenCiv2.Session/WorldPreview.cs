using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public enum WorldPreview { Defeat, Conquest, RivalArrival, Arrival }

public abstract partial class LocalGameplaySession
{
    public const string PreviewEnding = "presentation.preview-ending";

    // P05 §7 dispatches only the presentation child. There is no V08 result,
    // score or turn tail, and the subject is determined here, never by a caller.
    private void RegisterPreview()
    {
        string? Reject(CommandActor actor, CommandRequest request) => PlayerAdmission(actor)
            ?? (runtime.World.Globals.Multiplayer != GameMode.SinglePlayer || !runtime.World.Globals.GameOptions.CheatMode
                ? "editor_disabled" : !Enum.IsDefined((WorldPreview)Number(request, "ending")) ? "invalid_ending" : null);

        runtime.RegisterCommand(new(new(1, PreviewEnding, "Preview a single-player ending in cheat mode.", AccessClass.Player,
            new([new("ending")]), OwnedList<ValueSchema>.Empty),
            (actor, request, _) => new(Reject(actor, request)), request => new Scoped(this,
                context => Reject(context.Actor, request), context =>
                {
                    int local = context.Actor.Civilization.Value;
                    var preview = (WorldPreview)Number(request, "ending");
                    int selector = preview == WorldPreview.RivalArrival ? -((local + 1) & 7) : local;
                    var reason = preview switch
                    {
                        WorldPreview.Defeat => EndReason.Defeat,
                        WorldPreview.Conquest => EndReason.Conquest,
                        _ => selector < 0 ? EndReason.OtherSpace : EndReason.LocalSpace
                    };
                    // A preview can be requested before the first discovery or conquest.
                    // Do not supply classic caption templates without their P10 inputs.
                    var world = context.World;
                    bool supported = preview switch
                    {
                        WorldPreview.Conquest => Enumerable.Range(0, EliminationHistory.Capacity).Any(i => world.Eliminations.Killers[i] == local),
                        WorldPreview.Defeat => Enumerable.Range(0, RuleLimits.Advances).Any(i => world.Civilizations[local].Advances.Contains(i)),
                        _ => true
                    };
                    return new OutcomePresentationOperation(reason, Math.Abs(selector), selector < 0, Reports.Calendar,
                        supported ? Reports.EndingText : null, Reports.NativeEndingText, Reports.FormatCalendar);
                }, true, consumesInput: false)));
    }
}

public sealed partial class SinglePlayerGame
{
    public OwnedList<string> PreviewWonderNames()
    {
        CheckAlive();
        if (runtime.EditorStatus is not { Enabled: true, Available: true })
        {
            return OwnedList<string>.Empty;
        }

        return new(Enumerable.Range(0, RuleLimits.Wonders).Select(w =>
            RuleText.Display(runtime.Process.Rules.Definitions.Improvements[w + 39].Identity.Name)));
    }
}
