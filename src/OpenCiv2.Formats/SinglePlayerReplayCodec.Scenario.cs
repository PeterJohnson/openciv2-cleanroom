using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    private static bool WriteScenarioInput(Writer w, SinglePlayerReplayInput input)
    {
        switch (input)
        {
            case SinglePlayerReplayInput.ScenarioBind b:
                w.U8(6);
                w.Id(b.Controller.Value);
                w.Hash(b.ScriptSha256);
                if (b.ApiVersion != 1)
                { throw new ArgumentException("Unsupported scenario replay API"); }
                w.U32(b.ApiVersion);
                WriteGrant(w, b.Grant);
                w.Bool(b.TaskId is not null);
                if (b.TaskId is { } task)
                { w.Text(Name(task)); }
                return true;
            case SinglePlayerReplayInput.ScenarioSubmit s:
                w.U8(7);
                w.Id(s.Controller.Value);
                w.Text(s.Request.Name);
                w.Count(s.Request.Arguments.Count, 256);
                foreach (var argument in s.Request.Arguments)
                { WriteValue(w, argument); }
                w.Id(s.Id.Value);
                w.Enum(s.Status);
                w.Text(s.Code);
                return true;
            case SinglePlayerReplayInput.ScenarioCancel c:
                w.U8(8);
                w.Id(c.Controller.Value);
                w.U64(c.Id.Value);
                WriteReceipt(w, c.Receipt);
                return true;
            case SinglePlayerReplayInput.ScenarioRevoke r:
                w.U8(9);
                w.Id(r.Controller.Value);
                return true;
            default:
                return false;
        }
    }
    private static SinglePlayerReplayInput ReadScenarioInput(ref Reader r, byte tag)
    {
        switch (tag)
        {
            case 6:
                var controller = new ControllerId(r.Id());
                string script = r.Hash();
                uint api = r.U32();
                if (api != 1)
                { throw new ArgumentException("Unsupported scenario replay API"); }
                var grant = ReadGrant(ref r);
                string? task = r.Bool() ? Name(r.Text()) : null;
                return new SinglePlayerReplayInput.ScenarioBind(controller, script, api, grant) { TaskId = task };
            case 7:
                var issuer = new ControllerId(r.Id());
                string name = r.Text();
                var arguments = new NamedValue[r.Count(256)];
                for (int i = 0; i < arguments.Length; ++i)
                { arguments[i] = ReadValue(ref r); }
                return new SinglePlayerReplayInput.ScenarioSubmit(issuer, new(name, new(arguments)), new(r.Id()), r.Enum<CommandStatus>(), r.Text());
            case 8:
                return new SinglePlayerReplayInput.ScenarioCancel(new(r.Id()), new(r.U64()), ReadReceipt(ref r));
            case 9:
                return new SinglePlayerReplayInput.ScenarioRevoke(new(r.Id()));
            default:
                throw new ArgumentException("Unknown scenario replay input");
        }
    }
    private static void ValidateGrant(ScenarioGrant g)
    {
        if ((g.Read & ~ScenarioReadScope.All) != 0 || g.Operations.Count > 64 || g.Recipients.Count > 7
            || g.Operations.Distinct(StringComparer.Ordinal).Count() != g.Operations.Count
            || g.Recipients.Select(r => r.Participant).Distinct().Count() != g.Recipients.Count
            || g.Recipients.Any(r => r.Participant.Value == 0 || r.Civilization.Value is < 1 or > 7))
        { throw new ArgumentException("Invalid scenario replay grant"); }
        foreach (string operation in g.Operations)
        { Name(operation); }
    }
    private static void WriteGrant(Writer w, ScenarioGrant g)
    {
        ValidateGrant(g);
        w.I32((int)g.Read);
        w.Count(g.Operations.Count, 64);
        foreach (string operation in g.Operations)
        { w.Text(operation); }
        w.Count(g.Recipients.Count, 7);
        foreach (var recipient in g.Recipients)
        { w.Id(recipient.Participant.Value); w.U8(recipient.Civilization.Value); }
    }
    private static ScenarioGrant ReadGrant(ref Reader r)
    {
        var scope = (ScenarioReadScope)r.I32();
        var operations = new string[r.Count(64)];
        for (int i = 0; i < operations.Length; ++i)
        { operations[i] = r.Text(); }
        var recipients = new ScenarioRecipient[r.Count(7)];
        for (int i = 0; i < recipients.Length; ++i)
        { recipients[i] = new(new(r.Id()), new(r.U8())); }
        var grant = new ScenarioGrant(scope, new(operations), new(recipients));
        ValidateGrant(grant);
        return grant;
    }
    /// <summary>Additional retained-object cost for scenario inputs, shared by the live journal and codec.</summary>
    public static long ScenarioInputCost(SinglePlayerReplayInput input)
    {
        long bytes = 0;
        void Text(string value)
        {
            if (value is null || value.Length > MaximumText)
            { throw new ArgumentException("Replay text budget exceeded"); }
            bytes += 32L + Encoding.UTF8.GetByteCount(value) * 2L;
        }
        switch (input)
        {
            case SinglePlayerReplayInput.ScenarioBind b:
                ValidateGrant(b.Grant);
                Text(b.ScriptSha256);
                if (b.TaskId is { } task)
                { Text(Name(task)); }
                foreach (string operation in b.Grant.Operations)
                { Text(operation); }
                bytes += 128L * b.Grant.Recipients.Count;
                break;
            case SinglePlayerReplayInput.ScenarioSubmit s:
                if (s.Request.Arguments.Count > 256)
                { throw new ArgumentException("Replay argument budget exceeded"); }
                Text(s.Request.Name);
                Text(s.Code);
                foreach (var a in s.Request.Arguments)
                { bytes += 128; Text(a.Name); if (a.Value is CommandValue.Text text) { Text(text.Value); } }
                break;
            case SinglePlayerReplayInput.ScenarioCancel c:
                Text(c.Receipt.Code);
                break;
        }
        return bytes;
    }
}
