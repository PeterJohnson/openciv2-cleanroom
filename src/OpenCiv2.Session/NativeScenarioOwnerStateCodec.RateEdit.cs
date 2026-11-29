using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    private static void WriteRateEditExtension(ByteWriter output, SinglePlayerOwnerState owner)
    {
        WriteHolds(output, owner.RateHolds);
        WriteRateEditCommand(output, owner.RateEdit!);
    }
    private static SinglePlayerOwnerState ReadRateEditExtension(ref ByteReader input, SinglePlayerOwnerState owner)
        => owner with { RateHolds = ReadHolds(ref input), RateEdit = ReadRateEditCommand(ref input) };

    private static void WriteRateEditCommand(ByteWriter output, PendingRateEditCommand command)
    {
        Write(output, command.Actor);
        Write(output, command.Request);
        Write(output, command.Descriptor);
        Write(output, command.Update);
        Write(output, command.Input);
        Flag(output, command.Rates is not null);
        if (command.Rates is { } rates)
        { WriteRateDecision(output, rates); }
    }
    private static PendingRateEditCommand ReadRateEditCommand(ref ByteReader input) => new(
        Required(ReadCommandActor(ref input)), Required(ReadCommandRequest(ref input)), Required(ReadCommandDescriptor(ref input)),
        Required(ReadCommandUpdate(ref input)), ReadOperationInput(ref input), Flag(ref input) ? ReadRateDecision(ref input) : null);

    internal static void ValidateRateEditCommand(PendingRateEditCommand command)
    {
        Require(command.Descriptor == LocalGameplaySession.RateEditDescriptor && command.Request.Name == LocalGameplaySession.EditRates
            && command.Request.Arguments.Count == 0 && command.Update.Code.Length == 0 && command.Update.Result.Count == 0,
            "invalid rate edit command");
        var input = command.Input;
        var update = command.Update;
        if (command.Rates is not { } rates)
        {
            Require(update.Status == CommandStatus.Pending && update.Interaction is null && update.Committed.Count == 0
                && (input == new OperationInput() || input is { Kind: OperationInputKind.Cancel, Choice: null, Text: null }), "invalid queued rate edit");
            return;
        }
        CivilizationRateDecision.ValidateState(rates);
        Require(!rates.DuringTurn && rates.Civilization is null && rates.Recipient is null && rates.Draft is not null && rates.Prepared is not null,
            "invalid player rate continuation");
        var prepared = rates.Prepared!;
        Require(prepared.Deadline is null, "unexpected rate deadline");
        if (input is null)
        {
            Require(update.Status == CommandStatus.AwaitingInteraction && update.Interaction is { } interaction && interaction.Spec == prepared,
                "rate prompt differs from retained decision");
            return;
        }
        Require(update.Status == CommandStatus.Pending && update.Interaction is null && input.Text is null
            && (input.Kind == OperationInputKind.Choice && input.Source is not null && input.Choice is { } choice && prepared.Choices.Contains(choice)
                || input.Kind == OperationInputKind.Cancel && input.Choice is null && prepared.Cancellable), "invalid accepted rate reply");
    }
    private static void ValidateRateEditOwner(SinglePlayerOwnerState owner, RateHolds holds, PendingRateEditCommand command,
        OwnedList<ScenarioAuthorization> authorizations)
    {
        ValidateRateEditCommand(command);
        var front = owner.Frontend;
        Require(command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
            && command.Actor.Access == AccessClass.Player && command.Actor.Source is null
            && (command.Actor.Controller == front.Controller || owner.Automations.Any(a => a.Identity.Controller == command.Actor.Controller)),
            "foreign rate command owner");
        ulong cursor = command.Actor.Controller == front.Controller ? owner.FrontendSubmissionCursor
            : owner.Automations.Single(a => a.Identity.Controller == command.Actor.Controller).SubmissionCursor;
        Require(cursor >= command.Update.Correlation.Command.Value, "cursor predates rate command");
        if (command.Rates is { } rates)
        { Require(rates.PreferenceHolds == holds, "rate continuation holds differ from owner"); }
        if (command.Input?.Source is { } source)
        {
            Require(source.Participant == front.Participant && source.Civilization == front.Observer && source.Source is null
                && source.Controller is { Value: > 0 } controller && controller.Value < owner.Counters.Controller
                && authorizations.All(a => a.Identity.Controller != controller) && Enum.IsDefined(source.Access)
                && (controller != front.Controller || source.Access == front.Access)
                && owner.Automations.All(a => a.Identity.Controller != controller || a.Identity.Access == source.Access),
                "foreign rate reply authority");
        }
    }
}
