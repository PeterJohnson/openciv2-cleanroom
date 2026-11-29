using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    private static void WriteHotseatAuthority(ByteWriter output, NativeHotseatAuthorityState authority)
    {
        Count(output, authority.Activated.Count);
        foreach (var task in authority.Activated)
        {
            Write(output, task.Key);
            var identity = task.Value;
            output.U64(identity.Runtime.Value);
            output.U64(identity.Session.Value);
            output.U64(identity.Controller.Value);
            Write(output, identity.ScenarioId);
            Write(output, identity.ScriptSha256);
            output.U32(identity.ApiVersion);
        }
        Write(output, authority.NormalSeat);
        Flag(output, authority.TemporaryAccess);
    }

    private static NativeHotseatAuthorityState ReadHotseatAuthority(ref ByteReader input, OwnedList<byte> commands)
    {
        int count = Count(ref input);
        Require(count is >= 0 and <= ScenarioScripts.MaximumTasks, "invalid activated hotseat task count");
        var tasks = new KeyValuePair<string, ScenarioIdentity>[count];
        for (int i = 0; i < count; ++i)
        {
            string task = Required(ReadString(ref input));
            tasks[i] = new(task, new(new(input.U64()), new(input.U64()), new(input.U64()),
                Required(ReadString(ref input)), Required(ReadString(ref input)), input.U32()));
        }
        return new(new(tasks), commands, ReadParticipantId(ref input), Flag(ref input));
    }

    private static ScenarioCommandState? ValidateHotseatAuthority(NativeHotseatOwnerState saved)
    {
        if (saved.NativeScenario?.Authority is not { } authority)
        { return null; }
        var owner = saved.Owner;
        var front = owner.Frontend;
        var counters = owner.Counters;
        var pack = saved.ReadScenarioContent()!.Load();
        var definitions = pack.Scenarios.Single(s => s.Id == saved.NativeScenario.Id).Scripts;
        Require(authority.Activated.Count <= ScenarioScripts.MaximumTasks
            && authority.Activated.Select(p => p.Key).SequenceEqual(authority.Activated.Select(p => p.Key).Order(StringComparer.Ordinal)),
            "invalid hotseat task order");
        Unique(authority.Activated.Select(p => p.Key));
        Unique(authority.Activated.Select(p => p.Value.Controller));
        foreach (var task in authority.Activated)
        {
            var definition = definitions.FirstOrDefault(d => d.Id == task.Key);
            var identity = task.Value;
            Require(definition is not null && identity.Runtime == front.Runtime && identity.Session == front.Session
                && identity.Controller.Value > 0 && identity.Controller.Value < counters.Controller
                && identity.Controller != front.Controller && owner.Automations.All(a => a.Identity.Controller != identity.Controller)
                && owner.PlayerCommands.All(c => c.Actor.Controller != identity.Controller)
                && owner.Dialog?.Actor.Controller != identity.Controller && owner.Dialog?.Input?.Source?.Controller != identity.Controller
                && identity.ScenarioId == saved.NativeScenario.Id && identity.ScriptSha256 == definition!.File.Receipt.Sha256
                && identity.ApiVersion == definition.ApiVersion, "invalid activated hotseat task identity");
        }
        if (saved.Round is { } round)
        {
            Require(authority.NormalSeat == (round.NormalSeat ?? front.Participant)
                && authority.TemporaryAccess == round.TemporaryAccess, "hotseat event authority disagrees with private access");
        }
        else
        {
            Require(owner.Participants.Any(p => p.Id == authority.NormalSeat && p.Civilization.Value == saved.Input!.AdmittedCivilization)
                && authority.TemporaryAccess == (authority.NormalSeat != front.Participant)
                && (!authority.TemporaryAccess || owner.Automations.Count == 0 && owner.Dialog is null), "invalid interrupted hotseat player");
        }
        var scenario = saved.ReadScenarioCommands();
        if (scenario is null)
        {
            Require(authority.Activated.Count == 0 && (!authority.TemporaryAccess || saved.Round is not null), "hotseat authority history is missing");
            return null;
        }
        Require(authority.Activated.Count > 0 && scenario.Runtime == front.Runtime && scenario.Session == front.Session
            && scenario.NextSession == counters.Session && scenario.NextParticipant == counters.Participant
            && scenario.NextController == counters.Controller && scenario.NextCommand == counters.Command
            && scenario.NextInteraction == counters.Interaction && scenario.Revision == counters.Revision
            && scenario.Participants.Equals(owner.Participants), "hotseat scenario state does not match its owner");
        foreach (var authorization in scenario.Authorizations)
        {
            var task = authority.Activated.FirstOrDefault(p => p.Value == authorization.Identity);
            Require(task.Key is not null, "undeclared hotseat scenario authority");
            var definition = definitions.Single(d => d.Id == task.Key);
            var recipients = new OwnedList<ScenarioRecipient>(owner.Participants.OrderBy(p => p.Civilization.Value)
                .Where(p => definition.RecipientCivilizations.Contains(p.Civilization))
                .Select(p => new ScenarioRecipient(p.Id, p.Civilization)));
            Require(authorization.Grant == new ScenarioGrant(definition.Read, definition.Operations, recipients), "hotseat scenario grants changed");
        }
        return scenario;
    }
}
