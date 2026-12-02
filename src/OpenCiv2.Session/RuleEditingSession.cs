namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal SessionActivity BeginRuleEditing()
    {
        if (EditorStatus is not { Available: true, Enabled: true })
        { throw new InvalidOperationException("Rule editor is unavailable"); }
        var pin = new SessionActivity(state);
        state.RuleEditing = true;
        return pin;
    }
    internal void EndRuleEditing() => state.RuleEditing = false;
}
