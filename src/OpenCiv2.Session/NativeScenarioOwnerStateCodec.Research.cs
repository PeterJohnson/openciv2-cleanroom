using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

// OC2OWN07 / OC2ONE04 retain one trusted forced-research operation and its real goal child.
public static partial class NativeScenarioOwnerStateCodec
{
    private static void WriteResearchChoiceCommand(ByteWriter output, PendingResearchChoiceCommand value)
    {
        Write(output, value.Actor);
        Write(output, value.Request);
        Write(output, value.Descriptor);
        Write(output, value.Update);
        Write(output, value.Input);
        Flag(output, value.Research is not null);
        if (value.Research is { } research)
        {
            WriteResearchSelection(output, research.Selection);
            Write(output, research.Recipient);
            Write(output, research.Prepared);
        }
        Budget(output);
    }
    private static PendingResearchChoiceCommand ReadResearchChoiceCommand(ref ByteReader input)
    {
        var actor = Required(ReadCommandActor(ref input));
        var request = Required(ReadCommandRequest(ref input));
        var descriptor = Required(ReadCommandDescriptor(ref input));
        var update = Required(ReadCommandUpdate(ref input));
        var accepted = ReadOperationInput(ref input);
        ResearchSelectionOperationState? research = null;
        if (Flag(ref input))
        {
            research = new(ReadResearchSelection(ref input), ReadParticipantId(ref input), ReadInteractionSpec(ref input));
        }
        return new(actor, request, descriptor, update, accepted, research);
    }
    private static void WriteResearchSelection(ByteWriter output, ResearchSelectionState s)
    {
        output.I32(s.Civilization);
        output.I32(s.Forced);
        Write(output, s.Call);
        Flag(output, s.Started);
        output.I32(s.Recommendation);
        Flag(output, s.Finished);
        output.I32(s.Result);
        Flag(output, s.Choice is not null);
        if (s.Choice is { } choice)
        {
            output.I32(choice.Civilization);
            output.I32(choice.Recommendation);
            Flag(output, choice.HasInvention);
            Flag(output, choice.AlternatePosition);
            WriteResearchOptions(output, choice.Options);
        }
        Flag(output, s.Goal is not null);
        if (s.Goal is { } goal)
        {
            output.I32(goal.Civilization);
            output.I32(goal.ExcludeCurrent);
            output.I32(goal.OtherCivilization);
            output.U8((byte)goal.Category);
            Flag(output, goal.Completed);
            WriteResearchGoalDecision(output, goal.Pending);
        }
        Flag(output, s.Encyclopedia is not null);
        if (s.Encyclopedia is { } page)
        { WriteResearchPage(output, page); }
    }
    private static ResearchSelectionState ReadResearchSelection(ref ByteReader input)
    {
        int civ = input.I32(), forced = input.I32();
        string call = Required(ReadString(ref input));
        bool started = Flag(ref input);
        int recommendation = input.I32();
        bool finished = Flag(ref input);
        int result = input.I32();
        ResearchChoiceNotice? choice = Flag(ref input) ? new(input.I32(), input.I32(), Flag(ref input), Flag(ref input), ReadResearchOptions(ref input)) : null;
        ResearchGoalState? goal = Flag(ref input) ? new(input.I32(), input.I32(), input.I32(), (ResearchTopic)input.U8(),
            Flag(ref input), ReadResearchGoalDecision(ref input)) : null;
        ResearchEncyclopediaNotice? page = Flag(ref input) ? ReadResearchPage(ref input) : null;
        return new(civ, forced, call, started, recommendation, finished, result, choice, goal, page);
    }
    private static void WriteResearchOptions(ByteWriter output, OwnedList<ResearchOption> options)
    {
        Require(options.Count <= RuleLimits.Advances, "too many research options");
        Count(output, options.Count);
        foreach (var option in options)
        {
            output.I32(option.Identity);
            Write(output, option.Name);
            Write(output, option.FutureNumber);
            Write(output, option.Prerequisite);
            Write(output, option.PrerequisiteName);
        }
        Budget(output);
    }
    private static OwnedList<ResearchOption> ReadResearchOptions(ref ByteReader input)
    {
        int count = Count(ref input);
        Require(count is >= 0 and <= RuleLimits.Advances, "too many research options");
        var options = new ResearchOption[count];
        for (int i = 0; i < count; ++i)
        { options[i] = new(input.I32(), Required(ReadString(ref input)), ReadNullableInt32(ref input), ReadNullableInt32(ref input), ReadString(ref input)); }
        return new(options);
    }
    private static void WriteResearchPage(ByteWriter output, ResearchEncyclopediaNotice page)
    { output.I32(page.Civilization); output.U8((byte)page.Topic); output.I32(page.Identity); }
    private static ResearchEncyclopediaNotice ReadResearchPage(ref ByteReader input) => new(input.I32(), (ResearchTopic)input.U8(), input.I32());
    private static void WriteResearchGoalDecision(ByteWriter output, ResearchGoalDecision? decision)
    {
        switch (decision)
        {
            case null:
                output.U8(0);
                break;
            case ResearchGoalNotice list:
                output.U8(1);
                output.I32(list.Civilization);
                output.U8((byte)list.Category);
                Flag(output, list.Icons);
                WriteResearchOptions(output, list.Options);
                Count(output, list.OtherCategories.Count);
                foreach (var category in list.OtherCategories)
                { output.U8((byte)category); }
                break;
            case ResearchGoalHelp help:
                output.U8(2);
                output.I32(help.Civilization);
                output.U8((byte)help.Category);
                output.I32(help.Identity);
                Write(output, help.Name);
                output.I32(help.Prerequisite);
                Write(output, help.PrerequisiteName);
                break;
            case ResearchEncyclopediaNotice page:
                output.U8(3);
                WriteResearchPage(output, page);
                break;
            case ResearchPathNotice path:
                output.U8(4);
                output.I32(path.Civilization);
                output.I32(path.Goal);
                Write(output, path.Name);
                Flag(output, path.Stealing);
                WriteResearchOptions(output, path.Path);
                break;
            default:
                throw new InvalidDataException("Unsupported research goal decision");
        }
    }
    private static ResearchGoalDecision? ReadResearchGoalDecision(ref ByteReader input)
    {
        byte kind = input.U8();
        if (kind == 1)
        {
            int civ = input.I32();
            var category = (ResearchTopic)input.U8();
            bool icons = Flag(ref input);
            var options = ReadResearchOptions(ref input);
            int count = Count(ref input);
            Require(count is >= 0 and <= 3, "too many research categories");
            var categories = new ResearchTopic[count];
            for (int i = 0; i < count; ++i)
            { categories[i] = (ResearchTopic)input.U8(); }
            return new ResearchGoalNotice(civ, category, icons, options, new(categories));
        }
        return kind switch
        {
            0 => null,
            2 => new ResearchGoalHelp(input.I32(), (ResearchTopic)input.U8(), input.I32(), Required(ReadString(ref input)), input.I32(), Required(ReadString(ref input))),
            3 => ReadResearchPage(ref input),
            4 => new ResearchPathNotice(input.I32(), input.I32(), Required(ReadString(ref input)), Flag(ref input), ReadResearchOptions(ref input)),
            _ => throw new InvalidDataException("Invalid research goal decision tag")
        };
    }

    internal static void ValidateResearchChoiceCommand(PendingResearchChoiceCommand command)
    {
        Require(command.Descriptor == SessionRuntime.EditorResearchChoiceDescriptor && command.Request.Name == SessionRuntime.EditorResearchChoice
            && CommandDescriptor.ValidateValues(command.Descriptor.Arguments, command.Request.Arguments) is null
            && command.Update.Code.Length == 0 && command.Update.Result.Count == 0, "invalid research editor command");
        int civilization = ((CommandValue.Civilization)CommandDescriptor.Value(command.Request.Arguments, "civilization")).Value.Value;
        Require(civilization is > 0 and < EntityLimits.Civilizations, "invalid research editor civilization");
        var input = command.Input;
        var update = command.Update;
        if (command.Research is not { } research)
        {
            Require(update.Status == CommandStatus.Pending && update.Interaction is null && update.Committed.Count == 0
                && (input == new OperationInput() || input is { Kind: OperationInputKind.Cancel, Choice: null, Text: null }),
                "invalid queued research editor");
            return;
        }
        ResearchSelectionOperation.ValidateState(research);
        Require(research.Selection.Civilization == civilization && research.Selection.Forced == 1 && research.Selection.Started
            && research.Selection.Call == LocalGameplaySession.ResearchChoiceCall(update.Correlation)
            && research.Prepared is not null, "research editor continuation differs from request");
        var prepared = research.Prepared!;
        if (input is null)
        {
            Require(update.Status == CommandStatus.AwaitingInteraction && update.Interaction is { } interaction && interaction.Spec == prepared,
                "research editor prompt differs from retained decision");
            return;
        }
        Require(update.Status == CommandStatus.Pending && update.Interaction is null && input.Text is null
            && (input.Kind == OperationInputKind.Choice && input.Source is not null && input.Choice is { } choice && prepared.Choices.Contains(choice)
                || input.Kind == OperationInputKind.Cancel && input.Choice is null && prepared.Cancellable),
            "invalid research editor accepted reply");
    }
    private static void ValidateResearchChoiceOwner(OwnerValidation saved, PendingResearchChoiceCommand command)
    {
        ValidateResearchChoiceCommand(command);
        var owner = saved.Owner;
        var front = owner.Frontend;
        Require(saved.Input is not null && saved.RoundCommand is null && owner.Dialog is null && owner.GovernmentSelection is null && owner.Technology is null && owner.ResearchCompletion is null
            && command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
            && command.Actor.Controller == front.Controller && command.Actor.Access == AccessClass.Player && command.Actor.Source is null
            && owner.FrontendSubmissionCursor >= command.Update.Correlation.Command.Value, "invalid research editor owner/boundary");
        if (command.Research is { } research)
        { Require(research.Recipient == front.Participant && research.Prepared!.Recipient == front.Participant, "foreign research editor recipient"); }
        if (command.Update.Interaction is { } interaction)
        { Require(interaction.Recipient == front.Participant && interaction.Observer == front.Observer, "foreign research editor interaction"); }
        if (command.Input?.Source is { } source)
        {
            Require(source.Participant == front.Participant && source.Civilization == front.Observer && source.Source is null
                && source.Controller is { Value: > 0 } controller && controller.Value < owner.Counters.Controller
                && saved.Authorizations.All(a => a.Identity.Controller != controller) && Enum.IsDefined(source.Access)
                && (controller != front.Controller || source.Access == front.Access)
                && owner.Automations.All(a => a.Identity.Controller != controller || a.Identity.Access == source.Access),
                "invalid research editor reply authority");
        }
    }
}
