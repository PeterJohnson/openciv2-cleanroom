using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public static partial class ScenarioCommandStateCodec
{
    private static PlayerDialog Dialog(CommandRequest request)
    {
        if (request.Arguments.FirstOrDefault(v => v.Name == "spec")?.Value is not CommandValue.Text text)
        { throw new InvalidDataException("Scenario command state: missing dialog specification"); }
        try
        { return PlayerDialog.Parse(text.Value); }
        catch (ArgumentException error) { throw new InvalidDataException("Scenario command state: invalid dialog specification", error); }
    }
    private static ParticipantId Recipient(CommandRequest request)
    {
        string text = ((CommandValue.Text)CommandDescriptor.Value(request.Arguments, "recipient")).Value;
        Require(text.Length <= 20 && ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out _), "invalid recipient");
        ulong value = ulong.Parse(text, CultureInfo.InvariantCulture);
        Require(value != 0 && value.ToString(CultureInfo.InvariantCulture) == text, "noncanonical recipient");
        return new(value);
    }
    private static void TextValid(string text) => Require(text.Length <= MaximumTextUnits, "text budget exceeded");
    private static void ValuesValid(OwnedList<NamedValue> values)
    {
        Require(values.Count <= 32 && values.Select(v => v.Name).Distinct(StringComparer.Ordinal).Count() == values.Count, "invalid named values");
        foreach (var value in values)
        {
            TextValid(value.Name);
            switch (value.Value)
            {
                case CommandValue.Text text:
                    TextValid(text.Value);
                    break;
                case CommandValue.Civilization civ:
                    Require(civ.Value.Value < EntityLimits.Civilizations, "invalid civilization");
                    break;
                case CommandValue.Unit unit:
                    Require(unit.Value.Slot.Value < EntityLimits.Units, "invalid unit slot");
                    break;
                case CommandValue.City city:
                    Require(city.Value.Slot.Value < EntityLimits.Cities, "invalid city slot");
                    break;
                case CommandValue.Integer or CommandValue.Boolean:
                    break;
                default:
                    throw new InvalidDataException("Scenario command state: unsupported value");
            }
        }
    }
    private static void Ordered(IEnumerable<ulong> values, ulong next, string field)
    {
        ulong previous = 0;
        foreach (ulong value in values)
        { Require(value > previous && value < next, "invalid " + field + " identity/order"); previous = value; }
    }
    internal static void Validate(ScenarioCommandState saved)
    {
        Require(saved.Runtime.Value != 0 && saved.Session.Value != 0 && saved.Session.Value < saved.NextSession
            && saved.NextParticipant != 0 && saved.NextController != 0 && saved.NextCommand != 0 && saved.NextInteraction != 0, "invalid identity counters");
        Require(saved.Participants.Count <= MaximumParticipants && saved.Bindings.Count <= MaximumBindings
            && saved.Commands.Count <= MaximumCommands && saved.Ready.Count <= MaximumCommands, "collection budget exceeded");
        Ordered(saved.Participants.Select(p => p.Id.Value), saved.NextParticipant, "participant");
        Ordered(saved.Bindings.Select(b => b.Authorization.Identity.Controller.Value), saved.NextController, "controller");
        Ordered(saved.Commands.Select(c => c.Update.Correlation.Command.Value), saved.NextCommand, "command");
        foreach (var participant in saved.Participants)
        { Require(participant.Connection is null && participant.Civilization.Value < EntityLimits.Civilizations, "invalid local participant"); }
        var participants = saved.Participants.ToDictionary(p => p.Id);
        var bindings = saved.Bindings.ToDictionary(b => b.Authorization.Identity.Controller);
        var commands = saved.Commands.ToDictionary(c => c.Update.Correlation.Command);
        var ready = new Dictionary<CommandId, OperationInput>();
        foreach (var work in saved.Ready)
        { Require(commands.ContainsKey(work.Command) && ready.TryAdd(work.Command, work.Input), "unknown or duplicate ready command"); }
        var cursors = new HashSet<ulong>();
        foreach (var binding in saved.Bindings)
        {
            var identity = binding.Authorization.Identity;
            var grant = binding.Authorization.Grant;
            Require(identity.Runtime == saved.Runtime && identity.Session == saved.Session && identity.ApiVersion == 1
                && identity.ScenarioId is { Length: > 0 and <= 256 } && char.IsAsciiLetterLower(identity.ScenarioId[0])
                && identity.ScenarioId.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-')
                && identity.ScriptSha256 is { Length: 64 } && identity.ScriptSha256.All(c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f'), "invalid scenario identity");
            Require((grant.Read & ~ScenarioReadScope.All) == 0 && grant.Operations.Count <= SessionRuntime.ScenarioDescriptors.Count
                && grant.Operations.Distinct(StringComparer.Ordinal).Count() == grant.Operations.Count
                && grant.Operations.All(n => SessionRuntime.ScenarioDescriptors.Any(d => d.Name == n)), "invalid operation/read grant");
            Require(grant.Recipients.Count <= MaximumParticipants && grant.Recipients.Select(r => r.Participant).Distinct().Count() == grant.Recipients.Count
                && grant.Recipients.All(r => r.Participant.Value > 0 && r.Participant.Value < saved.NextParticipant
                    && r.Civilization.Value < EntityLimits.Civilizations), "invalid recipient grant");
            var owned = saved.Commands.Where(c => c.Controller == identity.Controller).ToArray();
            Require(owned.Length <= 64 && (binding.Active || owned.Length != 0), "invalid retained lease");
            Require(binding.SubmissionCursor < saved.NextCommand && (binding.SubmissionCursor == 0 || cursors.Add(binding.SubmissionCursor))
                && owned.All(c => c.Update.Correlation.Command.Value <= binding.SubmissionCursor)
                && (!commands.TryGetValue(new(binding.SubmissionCursor), out var last) || last.Controller == identity.Controller), "invalid submission cursor");
        }
        Require(saved.Commands.Count(c => !c.Update.Status.Terminal()) <= 1, "competing pending commands");
        foreach (var command in saved.Commands)
        {
            Require(bindings.TryGetValue(command.Controller, out var binding), "missing command authority");
            var grant = binding!.Authorization.Grant;
            var update = command.Update;
            Require(update.Correlation.Runtime == saved.Runtime && update.Correlation.Session == saved.Session
                && Enum.IsDefined(update.Status) && update.Status != CommandStatus.Rejected, "invalid retained command status/identity");
            var descriptor = SessionRuntime.ScenarioDescriptors.SingleOrDefault(d => d.Name == command.Request.Name);
            Require(descriptor is not null && grant.Operations.Contains(command.Request.Name), "command outside its grant");
            ValuesValid(command.Request.Arguments);
            ValuesValid(update.Result);
            TextValid(update.Code);
            Require(CommandDescriptor.ValidateValues(descriptor!.Arguments, command.Request.Arguments) is null, "invalid request arguments");
            if (update.Status == CommandStatus.Completed)
            { Require(CommandDescriptor.ValidateValues(descriptor.Result, update.Result) is null, "invalid completed result"); }
            ready.TryGetValue(update.Correlation.Command, out var technologyInput);
            if (command.Request.Name == SessionRuntime.ScenarioTechnology)
            {
                ValidateTechnology(saved, command, binding, bindings, participants, technologyInput);
                continue;
            }
            Require(command.Technology is null, "grant attached to another operation");
            bool money = command.Request.Name == SessionRuntime.ScenarioMoney;
            bool order = command.Request.Name == SessionRuntime.ScenarioOrderUnit;
            bool aggression = command.Request.Name == SessionRuntime.ScenarioAggression;
            bool variable = command.Request.Name is SessionRuntime.ScenarioSetInteger or SessionRuntime.ScenarioSetBoolean or SessionRuntime.ScenarioSetText;
            bool creation = command.Request.Name == SessionRuntime.ScenarioCreateUnit;
            if (creation)
            {
                try
                { SessionRuntime.ParseScenarioCreation(command.Request); }
                catch (ArgumentException error) { throw new InvalidDataException("Invalid scenario creation operands", error); }
            }
            bool mutation = money || variable || order || aggression || creation;
            PlayerDialog? dialog = mutation ? null : Dialog(command.Request);
            var recipient = mutation ? default : Recipient(command.Request);
            var granted = mutation ? null : grant.Recipients.SingleOrDefault(r => r.Participant == recipient);
            Require(mutation || granted is not null, "dialog recipient outside its grant");
            if (variable)
            {
                Require(ScenarioVariableSchema.ValidId(((CommandValue.Text)CommandDescriptor.Value(command.Request.Arguments, "name")).Value), "invalid scenario variable identity");
                if (CommandDescriptor.Value(command.Request.Arguments, "value") is CommandValue.Text text)
                { Require(text.Value.Length <= ScenarioValue.MaximumTextLength, "scenario text budget"); }
            }
            Require(update.Committed.Count <= (mutation ? 1 : 0), "invalid committed effects");
            foreach (var effect in update.Committed)
            {
                ValuesValid(effect.Values);
                Require(effect.Index == 1 && effect.Name == command.Request.Name
                    && effect.Values.Equals(order || aggression || creation ? command.Request.Arguments : variable ? new OwnedList<NamedValue>([
                        new("name", CommandDescriptor.Value(command.Request.Arguments, "name")), new("value", CommandDescriptor.Value(command.Request.Arguments, "value"))])
                        : new OwnedList<NamedValue>([new("result", new CommandValue.Integer(1))])), "invalid scenario mutation effect");
            }
            if (variable && update.Status == CommandStatus.Completed)
            { Require(CommandDescriptor.Value(update.Result, "changed") == new CommandValue.Boolean(update.Committed.Count != 0), "inconsistent scenario variable result"); }
            if ((money || order) && update.Status == CommandStatus.Completed)
            { Require(CommandDescriptor.Value(update.Result, "result") == new CommandValue.Integer(update.Committed.Count), "inconsistent scenario action result"); }
            if (aggression && update.Status == CommandStatus.Completed)
            {
                Require(CommandDescriptor.Value(update.Result, "invoked") == new CommandValue.Boolean(update.Committed.Count != 0), "inconsistent scenario aggression invocation");
                int result = ((CommandValue.Integer)CommandDescriptor.Value(update.Result, "result")).Value;
                Require(result is 0 or 1 && (update.Committed.Count != 0 || result == 0), "invalid scenario aggression result");
            }
            if (creation && (update.Status == CommandStatus.Completed || update.Result.Count != 0))
            {
                Require(CommandDescriptor.ValidateValues(descriptor.Result, update.Result) is null, "invalid creation result");
                Require(CommandDescriptor.Value(update.Result, "invoked") == new CommandValue.Boolean(update.Committed.Count != 0), "inconsistent creation invocation");
                int result = ((CommandValue.Integer)CommandDescriptor.Value(update.Result, "result")).Value;
                var unit = update.Result.FirstOrDefault(v => v.Name == "unit")?.Value as CommandValue.Unit;
                Require(result is 0 or 1 && (result == 0 || update.Committed.Count == 1)
                    && (result == 1) == (unit is not null), "invalid created target");
            }
            if (dialog is not null && update.Status == CommandStatus.Completed)
            { DialogResult(dialog, update.Result); }
            ready.TryGetValue(update.Correlation.Command, out var input);
            if (update.Status.Terminal())
            {
                Require(!command.DialogStarted && update.Interaction is null, "terminal command retains a continuation");
                Require(update.Status != CommandStatus.Cancelled || update.Result.Count == 0 && update.Committed.Count == 0,
                    "unstarted cancellation carries output");
                Require(input is null || update.Status == CommandStatus.Cancelled && input == new OperationInput(), "terminal command has executable input");
                continue;
            }
            Require(update.Result.Count == 0 && update.Committed.Count == 0 && update.Code.Length == 0, "pending command has terminal output");
            Require(!command.DialogStarted || dialog is not null, "non-dialog continuation");
            if (update.Interaction is { } interaction)
            {
                Require(dialog is not null && command.DialogStarted && binding.Active && update.Status == CommandStatus.AwaitingInteraction && input is null,
                    "invalid waiting lifecycle");
                Require(interaction.Id.Value > 0 && interaction.Id.Value < saved.NextInteraction && interaction.Recipient == recipient
                    && participants.TryGetValue(recipient, out var seat) && seat.Civilization == interaction.Observer
                    && granted!.Civilization == interaction.Observer, "invalid private interaction recipient/identity");
                Require((interaction.Spec.Deadline is not null) == (dialog!.TimeoutMs is not null)
                    && interaction.Spec == AuthoredDialogOperation.Specification(dialog, recipient, interaction.Spec.Deadline), "altered authored interaction");
                Require(interaction.Spec.Deadline is not { } deadline || deadline <= saved.Clock
                    || deadline - saved.Clock <= (ulong)dialog.TimeoutMs!.Value, "invalid remaining deadline");
            }
            else
            {
                Require(update.Status == CommandStatus.Pending && input is not null, "pending command has no ready input");
                if (!command.DialogStarted)
                { Require(binding.Active && input == new OperationInput(), "invalid unstarted command input"); }
                else
                { DialogInput(saved, bindings, dialog!, recipient, granted!, input!); }
            }
        }
    }

    private static void DialogInput(ScenarioCommandState saved,
        Dictionary<ControllerId, ScenarioCommandState.Binding> bindings, PlayerDialog dialog,
        ParticipantId recipient, ScenarioRecipient granted, OperationInput input)
    {
        Require(input.Kind is OperationInputKind.Choice or OperationInputKind.Cancel or OperationInputKind.Timeout, "invalid dialog resume kind");
        if (input.Source is { } source)
        {
            Require(source.Participant == recipient && source.Civilization == granted.Civilization && source.Source is null
                && source.Controller is { } controller && controller.Value > 0 && controller.Value < saved.NextController
                && !bindings.ContainsKey(controller) && Enum.IsDefined(source.Access), "invalid accepted reply actor");
        }
        if (input.Kind == OperationInputKind.Cancel)
        { Require(input.Choice is null && input.Text is null, "cancellation carries a choice"); return; }
        if (input.Kind == OperationInputKind.Timeout)
        {
            int? expected = dialog.Default is { } id ? Array.FindIndex(dialog.Options, o => o.Id == id) : null;
            string? text = dialog.Text is { } field && field.Submit == dialog.Default ? field.Initial : null;
            Require(dialog.TimeoutMs is not null && input.Source is null && input.Choice == expected && input.Text == text, "altered timeout/default input");
            return;
        }
        Require(input.Source is not null && input.Choice is { } choice && choice >= 0 && choice < dialog.Options.Length, "invalid accepted choice");
        var selected = dialog.Options[input.Choice!.Value];
        if (dialog.Text is { } textInput && textInput.Submit == selected.Id)
        { Require(input.Text is not null && input.Text.EnumerateRunes().Count() <= textInput.MaximumLength, "invalid accepted text"); }
        else
        { Require(input.Text is null, "unexpected accepted text"); }
    }

    private static void DialogResult(PlayerDialog dialog, OwnedList<NamedValue> result)
    {
        string outcome = ((CommandValue.Text)CommandDescriptor.Value(result, "outcome")).Value;
        bool defaultUsed = ((CommandValue.Boolean)CommandDescriptor.Value(result, "default_used")).Value;
        string? choice = (result.FirstOrDefault(v => v.Name == "choice")?.Value as CommandValue.Text)?.Value;
        string? text = (result.FirstOrDefault(v => v.Name == "text")?.Value as CommandValue.Text)?.Value;
        Require(outcome is "Accepted" or "Cancelled" or "TimedOut" && (choice is null || dialog.Options.Any(o => o.Id == choice)), "invalid dialog result");
        Require(defaultUsed == (outcome == "TimedOut" && choice is not null), "invalid default marker");
        if (outcome == "Cancelled")
        { Require(choice is null && text is null, "cancelled dialog result carries input"); }
        else if (outcome == "TimedOut")
        {
            Require(dialog.TimeoutMs is not null && choice == dialog.Default
                && text == (dialog.Text is { } field && field.Submit == choice ? field.Initial : null), "invalid timeout result");
        }
        else
        {
            Require(choice is not null, "accepted dialog result has no choice");
            if (dialog.Text is { } field && field.Submit == choice)
            { Require(text is not null && text.EnumerateRunes().Count() <= field.MaximumLength, "invalid accepted result text"); }
            else
            { Require(text is null, "unexpected result text"); }
        }
    }
}
