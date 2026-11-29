using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

// OC2OWN09 / OC2ONE06 preserve shared rate holds and the actual government/rate child.
public static partial class NativeScenarioOwnerStateCodec
{
    internal static bool HasGovernmentState(SinglePlayerOwnerState owner) => owner.GovernmentSelection is not null || owner.RateHolds != default;
    private static void WriteHolds(ByteWriter output, RateHolds holds)
    { output.I32(holds.Tax); output.I32(holds.Science); output.I32(holds.Luxury); }
    private static RateHolds ReadHolds(ref ByteReader input) => new(input.I32(), input.I32(), input.I32());
    private static void WriteRates(ByteWriter output, RateValues rates)
    { output.I32(rates.Tax); output.I32(rates.Science); output.I32(rates.Luxury); }
    private static RateValues ReadRates(ref ByteReader input) => new(input.I32(), input.I32(), input.I32());
    private static void WriteGovernmentExtension(ByteWriter output, SinglePlayerOwnerState owner)
    {
        WriteHolds(output, owner.RateHolds);
        Flag(output, owner.Technology is not null);
        if (owner.Technology is { } technology)
        {
            WriteTechnologyCommand(output, technology);
        }

        Flag(output, owner.ResearchChoice is not null);
        if (owner.ResearchChoice is { } research)
        {
            WriteResearchChoiceCommand(output, research);
        }

        Flag(output, owner.ResearchCompletion is not null);
        if (owner.ResearchCompletion is { } completion)
        {
            WriteResearchCompletionCommand(output, completion);
        }

        Flag(output, owner.GovernmentSelection is not null);
        if (owner.GovernmentSelection is { } government)
        {
            WriteGovernmentCommand(output, government);
        }

        Budget(output);
    }
    private static SinglePlayerOwnerState ReadGovernmentExtension(ref ByteReader input, SinglePlayerOwnerState owner)
    {
        owner = owner with { RateHolds = ReadHolds(ref input) };
        if (Flag(ref input))
        {
            owner = owner with { Technology = ReadTechnologyCommand(ref input) };
        }

        if (Flag(ref input))
        {
            owner = owner with { ResearchChoice = ReadResearchChoiceCommand(ref input) };
        }

        if (Flag(ref input))
        {
            owner = owner with { ResearchCompletion = ReadResearchCompletionCommand(ref input) };
        }

        if (Flag(ref input))
        {
            owner = owner with { GovernmentSelection = ReadGovernmentCommand(ref input) };
        }

        Require(HasGovernmentState(owner), "empty government extension");
        return owner;
    }
    private static void WriteGovernmentCommand(ByteWriter output, PendingGovernmentSelectionCommand value)
    {
        Write(output, value.Actor);
        Write(output, value.Request);
        Write(output, value.Descriptor);
        Write(output, value.Update);
        Write(output, value.Input);
        Flag(output, value.Government is not null);
        if (value.Government is not { } s)
        {
            return;
        }

        output.I32(s.Civilization);
        Write(output, s.Recipient);
        Flag(output, s.AllGovernments);
        WriteHolds(output, s.PreferenceHolds);
        Write(output, s.Prepared);
        output.I32(s.Selected);
        Flag(output, s.Rates is not null);
        if (s.Rates is not { } rates)
        {
            return;
        }

        WriteRateDecision(output, rates);
    }
    private static void WriteRateDecision(ByteWriter output, CivilizationRateDecisionState rates)
    {
        Flag(output, rates.DuringTurn);
        Write(output, rates.Civilization);
        Write(output, rates.Recipient);
        WriteHolds(output, rates.PreferenceHolds);
        Flag(output, rates.Draft is not null);
        if (rates.Draft is { } draft)
        {
            output.I32(draft.Cap);
            WriteRates(output, draft.Preferred);
            WriteRates(output, draft.Selected);
            WriteHolds(output, draft.Holds);
            Flag(output, draft.LimitWarning);
        }
        output.I32(rates.Report.Preview.Tax);
        output.I32(rates.Report.Preview.Upkeep);
        output.I32(rates.Report.Preview.Science);
        output.I32(rates.Report.DiscoveryTurns);
        output.I32(rates.Menu);
        output.I32(rates.Government);
        output.I32(rates.LiveTax);
        output.I32(rates.LiveScience);
        Write(output, rates.Prepared);
    }
    private static PendingGovernmentSelectionCommand ReadGovernmentCommand(ref ByteReader input)
    {
        var actor = Required(ReadCommandActor(ref input));
        var request = Required(ReadCommandRequest(ref input));
        var descriptor = Required(ReadCommandDescriptor(ref input));
        var update = Required(ReadCommandUpdate(ref input));
        var accepted = ReadOperationInput(ref input);
        GovernmentSelectionOperationState? government = null;
        if (Flag(ref input))
        {
            int civ = input.I32();
            var recipient = ReadParticipantId(ref input);
            bool all = Flag(ref input);
            var holds = ReadHolds(ref input);
            var prepared = ReadInteractionSpec(ref input);
            int selected = input.I32();
            CivilizationRateDecisionState? rates = null;
            if (Flag(ref input))
            {
                rates = ReadRateDecision(ref input);
            }
            government = new(civ, recipient, all, holds, prepared, selected, rates);
        }
        return new(actor, request, descriptor, update, accepted, government);
    }
    private static CivilizationRateDecisionState ReadRateDecision(ref ByteReader input)
    {
        bool duringTurn = Flag(ref input);
        int? rateCiv = ReadNullableInt32(ref input);
        var rateRecipient = ReadNullableParticipantId(ref input);
        var rateHolds = ReadHolds(ref input);
        var draft = Flag(ref input) ? new RateDraftState(input.I32(), ReadRates(ref input), ReadRates(ref input), ReadHolds(ref input), Flag(ref input)) : null;
        var report = new RateReport(new(input.I32(), input.I32(), input.I32()), input.I32());
        return new(duringTurn, rateCiv, rateRecipient, rateHolds, draft, report, input.I32(), input.I32(), input.I32(), input.I32(), ReadInteractionSpec(ref input));
    }
    internal static void ValidateGovernmentSelectionCommand(PendingGovernmentSelectionCommand command)
    {
        Require(command.Descriptor == SessionRuntime.EditorGovernmentSelectionDescriptor && command.Request.Name == SessionRuntime.EditorGovernmentSelection
            && CommandDescriptor.ValidateValues(command.Descriptor.Arguments, command.Request.Arguments) is null
            && command.Update.Code.Length == 0 && command.Update.Result.Count == 0, "invalid government editor command");
        int civilization = ((CommandValue.Civilization)CommandDescriptor.Value(command.Request.Arguments, "civilization")).Value.Value;
        Require(civilization is > 0 and < EntityLimits.Civilizations, "invalid government editor civilization");
        var input = command.Input;
        var update = command.Update;
        if (command.Government is not { } government)
        {
            Require(update.Status == CommandStatus.Pending && update.Interaction is null && update.Committed.Count == 0
                && (input == new OperationInput() || input is { Kind: OperationInputKind.Cancel, Choice: null, Text: null }),
                "invalid queued government editor");
            return;
        }
        GovernmentSelectionOperation.ValidateState(government);
        Require(government.Civilization == civilization && government.AllGovernments && government.Prepared is not null,
            "government editor continuation differs from request");
        var prepared = (government.Rates?.Prepared ?? government.Prepared)!;
        if (input is null)
        {
            Require(update.Status == CommandStatus.AwaitingInteraction && update.Interaction is { } interaction && interaction.Spec == prepared,
                "government editor prompt differs from retained decision");
            return;
        }
        Require(update.Status == CommandStatus.Pending && update.Interaction is null && input.Text is null
            && (input.Kind == OperationInputKind.Choice && input.Source is not null && input.Choice is { } choice && prepared.Choices.Contains(choice)
                || input.Kind == OperationInputKind.Cancel && input.Choice is null && prepared.Cancellable),
            "invalid government editor accepted reply");
    }
    private static void ValidateGovernmentSelectionOwner(OwnerValidation saved, PendingGovernmentSelectionCommand command)
    {
        ValidateGovernmentSelectionCommand(command);
        var owner = saved.Owner;
        var front = owner.Frontend;
        Require(saved.Input is not null && saved.RoundCommand is null && owner.Dialog is null && owner.Technology is null
            && owner.ResearchChoice is null && owner.ResearchCompletion is null
            && command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
            && command.Actor.Controller == front.Controller && command.Actor.Access == AccessClass.Player && command.Actor.Source is null
            && owner.FrontendSubmissionCursor >= command.Update.Correlation.Command.Value, "invalid government editor owner/boundary");
        if (command.Government is { } government)
        {
            Require(government.Recipient == front.Participant && government.Prepared!.Recipient == front.Participant
                && government.PreferenceHolds == owner.RateHolds, "foreign government recipient or mismatched rate holds");
        }
        if (command.Update.Interaction is { } interaction)
        { Require(interaction.Recipient == front.Participant && interaction.Observer == front.Observer, "foreign government editor interaction"); }
        if (command.Input?.Source is { } source)
        {
            Require(source.Participant == front.Participant && source.Civilization == front.Observer && source.Source is null
                && source.Controller is { Value: > 0 } controller && controller.Value < owner.Counters.Controller
                && saved.Authorizations.All(a => a.Identity.Controller != controller) && Enum.IsDefined(source.Access)
                && (controller != front.Controller || source.Access == front.Access)
                && owner.Automations.All(a => a.Identity.Controller != controller || a.Identity.Access == source.Access),
                "invalid government editor reply authority");
        }
    }
}
