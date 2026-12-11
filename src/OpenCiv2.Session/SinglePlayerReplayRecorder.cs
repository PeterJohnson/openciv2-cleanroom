using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Bounded, owner-only input journal. Exhaustion invalidates export while play
/// continues. Ordinary capture requires a settled owner; the native profile also admits pending decisions.</summary>
public sealed class SinglePlayerReplayRecorder
{
    private readonly Func<SinglePlayerReplayBoundary> captureBoundary;
    private readonly Func<bool> busy;
    private readonly Func<GameRuleIdentity> rules;
    internal bool Hotseat { get; }
    private int ownerDepth;
    private readonly string initialization, script;
    private readonly int maximumFrames;
    private long remaining;
    private readonly List<SinglePlayerReplayFrame> frames = [];
    private bool invalid;
    private string? failure;
    private readonly bool compactAdvances;
    private int advances;
    private readonly Func<SinglePlayerReplayView>? captureView;
    private readonly HotseatReplayHost? host;
    public SinglePlayerReplayBoundary Initial { get; }
    internal bool NativeScenario { get; }
    internal int Count => frames.Count;
    internal SinglePlayerReplayFrame Last => frames[^1];

    internal SinglePlayerReplayRecorder(RuntimeState state, SinglePlayerGame game, string initialization, string script,
        int maximumFrames, int maximumBytes, Func<SinglePlayerReplayView>? captureView, bool compactAdvances, bool nativeScenario = false)
        : this(() => new(state.Session.Value, game.Player.Identity.Observer.Value,
            state.Revision, state.NextCommand, state.NextInteraction, state.NextController,
            ReplayAudit.Random(state.Gameplay!), ReplayAudit.Random(state.Presentation!), ReplayAudit.Commands(state),
            game.Ready, game.NeedsInput, game.Stopped, game.CompletedRounds)
        { ScenarioSha256 = nativeScenario ? ReplayAudit.Scenario(state, game.ActivatedScenarioScripts) : null },
            () => game.Busy, () => game.RuleIdentity, initialization, script, maximumFrames, maximumBytes,
            captureView, compactAdvances, nativeScenario, false)
    { }

    internal SinglePlayerReplayRecorder(Func<SinglePlayerReplayBoundary> captureBoundary,
        Func<bool> busy, Func<GameRuleIdentity> rules, string initialization, string script,
        int maximumFrames, int maximumBytes, Func<SinglePlayerReplayView>? captureView,
        bool compactAdvances, bool nativeScenario, bool hotseat, HotseatReplayHost? host = null)
    {
        static bool Hash(string value) => value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
        if (!Hash(initialization) || !Hash(script) || maximumFrames is < 1 or > 65536 || maximumBytes is < 1024 or > 67108864)
        {
            throw new ArgumentException("Invalid full-session replay identity or bounds.");
        }

        NativeScenario = nativeScenario;
        this.captureView = captureView;
        this.compactAdvances = compactAdvances;
        this.captureBoundary = captureBoundary;
        this.busy = busy;
        this.rules = rules;
        Hotseat = hotseat;
        this.host = host;
        this.initialization = initialization;
        this.script = script;
        this.maximumFrames = maximumFrames;
        remaining = maximumBytes;
        Initial = Boundary();
    }

    public SinglePlayerReplayTape Capture()
    {
        if (invalid)
        {
            throw new InvalidOperationException("Full-session replay recording is invalid or exceeded its limits: " + failure);
        }

        var current = Boundary();
        var expected = frames.Count == 0 ? Initial : Last.After;
        if ((!NativeScenario && busy()) || current != expected)
        {
            throw new InvalidOperationException($"Replay capture requires an unchanged execution boundary supported by its profile after {frames.Count} inputs. Expected {expected}; observed {current}.");
        }

        return new(initialization, script, Initial, new(frames))
        { RulesSha256 = GameRuleIdentityContent.Fingerprint(rules()) };
    }

    internal void Invalidate() { invalid = true; failure = "A recorded operation failed."; }
    // Capture before dispatch: a presentation callback can change the view during execution.
    // A broken observer invalidates export, without changing ordinary play or its failure prefix.
    internal SinglePlayerReplayView? CaptureView()
    {
        if (invalid || ownerDepth != 0)
        {
            return null;
        }

        try
        {
            host?.BeforeInput();
            return captureView is null ? null : captureView() ?? throw new InvalidOperationException("Replay view is unavailable.");
        }
        catch (Exception error) when (error is not OutOfMemoryException) { invalid = true; failure = error.Message; return null; }
    }
    internal void Record(SinglePlayerReplayInput input, SinglePlayerReplayView? view = null)
    {
        if (invalid || ownerDepth != 0)
        {
            return;
        }

        if ((captureView is null) != (view is null))
        {
            invalid = true;
            failure = "Missing host view context.";
            return;
        }

        try
        {
            if (Hotseat && !HotseatReplay.Supports(input))
            { throw new InvalidOperationException("Unsupported hotseat replay input"); }
            var after = Boundary();
            host?.AfterInput();
            if (compactAdvances && input is SinglePlayerReplayInput.Command { Controller: null, Step: LocalReplayStep.Advance step })
            {
                if (++advances > SinglePlayerReplayCodec.MaximumAdvanceSteps)
                { throw new InvalidOperationException("Advance-step limit exceeded."); }
                var previous = frames.Count > 0 && Last.View == view ? Last.Input as SinglePlayerReplayInput.AdvanceRun : null;
                bool extend = previous is { Count: < SinglePlayerReplayCodec.MaximumFrames };
                var run = new SinglePlayerReplayInput.AdvanceRun(extend ? previous!.Count + 1 : 1,
                    SinglePlayerReplayCodec.AdvanceAudit(extend ? previous!.AuditSha256 : null, view, step, after));
                if (extend)
                {
                    frames[^1] = new(run, after) { View = view };
                    return;
                }
                input = run;
            }
            long bytes = 1024 + SinglePlayerReplayCodec.ScenarioInputCost(input) + SinglePlayerReplayCodec.EventEditorInputCost(input)
                + SinglePlayerReplayCodec.AdvanceRuleInputCost(input) + SinglePlayerReplayCodec.ImprovementRuleInputCost(input) + SinglePlayerReplayCodec.UnitRuleInputCost(input) + SinglePlayerReplayCodec.TerrainRuleInputCost(input) + SinglePlayerReplayCodec.TribeRuleInputCost(input) + SinglePlayerReplayCodec.CosmicRuleInputCost(input) + SinglePlayerReplayCodec.UnitSoundInputCost(input) + SinglePlayerReplayCodec.UnitAssetInputCost(input) + SinglePlayerReplayCodec.RuleAssetInputCost(input) + SinglePlayerReplayCodec.RuleAssetExportInputCost(input) + SinglePlayerReplayCodec.PixelAssetInputCost(input);
            void Text(string value)
            {
                if (value is null || value.Length > 65536)
                {
                    throw new ArgumentException("Replay text budget");
                }

                bytes += 32L + Encoding.UTF8.GetByteCount(value) * 2L;
            }
            void Values(OwnedList<NamedValue> values)
            {
                if (values.Count > 256)
                {
                    throw new ArgumentException("Replay argument budget");
                }

                foreach (var value in values)
                {
                    Text(value.Name);
                    bytes += 128;
                    if (value.Value is CommandValue.Text text)
                    {
                        Text(text.Value);
                    }
                }
            }
            switch (input)
            {
                case SinglePlayerReplayInput.ScenarioSubmit submit:
                    Text(submit.Request.Name);
                    Text(submit.Code);
                    Values(submit.Request.Arguments);
                    break;
                case SinglePlayerReplayInput.ScenarioCancel cancel:
                    Text(cancel.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.ScenarioBind bind:
                    if (bind.TaskId is { } task)
                    { Text(task); }
                    foreach (string operation in bind.Grant.Operations)
                    { Text(operation); }
                    bytes += bind.Grant.Recipients.Count * 32L;
                    break;
                case SinglePlayerReplayInput.GovernmentSelectionEditor government:
                    Text(government.Code);
                    break;
                case SinglePlayerReplayInput.ResearchCompletionEditor research:
                    Text(research.Code);
                    break;
                case SinglePlayerReplayInput.ResearchChoiceEditor research:
                    Text(research.Code);
                    break;
                case SinglePlayerReplayInput.UnitCreationEditor creation:
                    Text(creation.Code);
                    break;
                case SinglePlayerReplayInput.ControlEditor control:
                    Text(control.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.DestructionEditor destruction:
                    Text(destruction.Code);
                    break;
                case SinglePlayerReplayInput.TechnologyEditor technology:
                    Text(technology.Code);
                    break;
                case SinglePlayerReplayInput.TerrainEditor terrain:
                    Text(terrain.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.ScenarioMode mode:
                    Text(mode.Result.Receipt.Code);
                    if (mode.Edit.Folder is { } folder)
                    {
                        Text(folder);
                    }

                    break;
                case SinglePlayerReplayInput.ScenarioEditor scenario:
                    Text(scenario.Receipt.Code);
                    if (scenario.Edit.Text is { } name)
                    {
                        Text(name);
                    }

                    break;
                case SinglePlayerReplayInput.CivilizationEditor civilization:
                    Text(civilization.Receipt.Code);
                    if (civilization.Edit.Names is { } names)
                    { Text(names.Leader); Text(names.Plural); Text(names.Adjective); }
                    break;
                case SinglePlayerReplayInput.Editor edit:
                    Text(edit.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Submit submit }:
                    Text(submit.Request.Name);
                    Text(submit.Code);
                    Values(submit.Request.Arguments);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.TextReply reply }:
                    Text(reply.Text);
                    Text(reply.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Reply reply }:
                    Text(reply.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Cancel cancel }:
                    Text(cancel.Receipt.Code);
                    break;
                case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Advance advance }:
                    Text(advance.Code);
                    break;
                case SinglePlayerReplayInput.Save save:
                    Text(save.Path);
                    break;
            }
            if (frames.Count == maximumFrames || bytes > remaining)
            { throw new InvalidOperationException($"Retained frame budget exceeded at {frames.Count} frames with {remaining} bytes remaining."); }
            frames.Add(new(input, after) { View = view });
            remaining -= bytes;
        }
        catch (Exception error) when (error is not OutOfMemoryException) { invalid = true; failure = error.Message; }
    }

    internal T OwnerInput<T>(Func<T> action, Func<T, SinglePlayerReplayInput> input)
    {
        var view = CaptureView();
        ++ownerDepth;
        T result;
        try
        { result = action(); }
        catch { Invalidate(); throw; }
        finally { --ownerDepth; }
        Record(input(result), view);
        return result;
    }

    internal SinglePlayerReplayBoundary Boundary() => captureBoundary();
}
