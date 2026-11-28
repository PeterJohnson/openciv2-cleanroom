using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

internal static partial class ReplayAudit
{
    internal static string Scenario(RuntimeState state, OpenCiv2.Base.OwnedList<string> tasks)
    {
        var w = new ByteWriter();
        void Text(string? text)
        {
            w.I32(text?.Length ?? -1);
            if (text is not null)
            { foreach (char c in text) { w.U16(c); } }
        }
        w.Append("OC2SCA01"u8);
        w.U8(state.ScenarioAuthorityUsed ? (byte)1 : (byte)0);
        var scenarios = state.ScenarioLeases.Values.Concat(state.Commands.Values.Where(c => c.Scenario is not null).Select(c => c.Scenario!))
            .DistinctBy(s => s.Identity.Controller).OrderBy(s => s.Identity.Controller.Value).ToArray();
        w.I32(scenarios.Length);
        foreach (var s in scenarios)
        {
            w.U64(s.Identity.Controller.Value);
            Text(s.Identity.ScenarioId);
            Text(s.Identity.ScriptSha256);
            w.U32(s.Identity.ApiVersion);
            w.U8(s.Active ? (byte)1 : (byte)0);
            w.U64(s.SubmissionCursor);
            w.I32((int)s.Grant.Read);
            w.I32(s.Grant.Operations.Count);
            foreach (string operation in s.Grant.Operations)
            { Text(operation); }
            w.I32(s.Grant.Recipients.Count);
            foreach (var r in s.Grant.Recipients)
            { w.U64(r.Participant.Value); w.U8(r.Civilization.Value); }
        }
        w.I32(state.Leases.Count);
        foreach (var lease in state.Leases.Values.OrderBy(l => l.Identity.Controller.Value))
        {
            var id = lease.Identity;
            w.U64(id.Controller.Value);
            w.U64(id.Participant.Value);
            w.U8(id.Observer.Value);
            w.I32((int)id.Kind);
            w.I32((int)id.Access);
            w.U8(lease.Active ? (byte)1 : (byte)0);
        }
        w.I32(tasks.Count);
        foreach (string task in tasks)
        { Text(task); }
        w.I32(state.Ready.Count);
        foreach (var ready in state.Ready)
        {
            w.U64(ready.Command.Value);
            w.I32((int)ready.Input.Kind);
            w.U8(ready.Input.Choice is null ? (byte)0 : (byte)1);
            if (ready.Input.Choice is { } choice)
            { w.I32(choice); }
            Text(ready.Input.Text);
            w.U8(ready.Input.Source is null ? (byte)0 : (byte)1);
            if (ready.Input.Source is { } source)
            {
                w.U64(source.Participant.Value);
                w.U8(source.Civilization.Value);
                w.U64(source.Controller?.Value ?? 0);
                w.I32((int)source.Access);
                w.U64(source.Source?.Value ?? 0);
            }
        }
        if (state.World.ScenarioVariables.Capture() is { } variables)
        { w.Append(OpenCiv2.Formats.NativeScenarioVariableCodec.Encode(variables)); }
        return Convert.ToHexStringLower(SHA256.HashData(w.ToArray()));
    }
}
