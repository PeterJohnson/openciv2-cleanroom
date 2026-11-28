using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed record EmissarySpeaker(int Civilization, string Leader, string Title, string Plural, string Adjective, bool Female);
public sealed record EmissaryOffer(EmissarySpeaker Actor, EmissarySpeaker Counterpart, int AttitudeCategory, bool AllowIntelligence);
public sealed record EmissaryIntelligence(int Observer, int Counterpart);
public enum EmissaryNoticeKind { ForcedReception, Greeting, YourNuclearWeapons }
public sealed record EmissaryNotice(EmissaryNoticeKind Kind, EmissarySpeaker Actor, EmissarySpeaker Counterpart,
    int AttitudeCategory, int Variant, bool Vendetta, bool NuclearWeapons);
public abstract record EmissaryDecision
{
    public sealed record Receive(EmissaryOffer Offer) : EmissaryDecision;
    public sealed record Intelligence(EmissaryIntelligence Visit) : EmissaryDecision;
}
public enum EmissaryPhase { Initial, Receive, Intelligence, Completed }
/// <summary>Owned reception choice, retry cursor and diagnostic messages. The matching
/// world image separately retains the shared diplomacy workspace and live rule inputs.</summary>
public sealed record EmissaryReceptionState(int Actor, int Counterpart, MapPoint? Focus, string Call,
    EmissaryPhase Phase, int Attempt, bool Forced, bool? Accepted, EmissaryDecision? Pending, OwnedList<string> PresentationFailures);
/// <summary>Semantic presentation; an intelligence report has a separate resumable decision.</summary>
public interface IEmissaryEffects
{
    void Notice(EmissaryNotice notice);
    void OpenLeader(int counterpart);
    void CloseLeader();
    void EnsureVisible(MapPoint point, int observer);
}

/// <summary>V05 §2 local emissary admission, real A08 evaluation/C08 intelligence gates,
/// greeting and shared meeting reset. No full audience controller or technology exchange.</summary>
public sealed class EmissaryReception(GameState world, RuleState rules, GameplayRandom random,
    DiplomaticStance stance, IEmissaryEffects effects)
{
    private GameState World => world;
    private DiplomaticStance Stance => stance;
    private RuleState Rules => rules;
    private IEmissaryEffects Effects => effects;
    private DiplomacyWorkspace Meeting => world.Diplomacy;
    private bool Nuclear(int owner) => world.Civilizations[owner].UnitsActive[UnitTypeIds.NuclearMissile] != 0;
    private EmissarySpeaker Speaker(int owner) => new(owner, CivilizationText.Leader(world, rules, owner),
        CivilizationText.Title(world, rules, owner), CivilizationText.Plural(world, rules, owner),
        CivilizationText.Adjective(world, rules, owner), world.Civilizations[owner].Flags.FemaleLeader);
    private void Notice(EmissaryNoticeKind kind, int actor, int counterpart, int variant = 0, bool nuclear = false) =>
        effects.Notice(new(kind, Speaker(actor), Speaker(counterpart), DiplomaticAttitudes.Category(Meeting.Attitude),
            variant, world.Civilizations[counterpart].Treaties[actor].Vendetta, nuclear));
    public Operation Begin(int actor, int counterpart, MapPoint? focus, string call) => new(this, actor, counterpart, focus, call);

    /// <summary>Publishes required greeting information; returns a cosmetic leader-window failure, if any.</summary>
    public Exception? Greet(int actor, int counterpart, string call)
    {
        MapKnowledge.RequireLocal(world);
        ArgumentException.ThrowIfNullOrEmpty(call);
        Meeting.MeetingActive = true;
        Exception? presentationFailure = null;
        if (world.Globals.GameOptions.Diplomacy)
        { try { effects.OpenLeader(counterpart); } catch (Exception error) { presentationFailure = error; } }
        int variant = random.SecondaryRange(new ChoiceKey("V05.emissary-greeting", call), 0, 3);
        Notice(EmissaryNoticeKind.Greeting, actor, counterpart, variant, Nuclear(counterpart));
        var relation = world.Civilizations[actor].Treaties[counterpart];
        if (Nuclear(actor) && (relation.Peace || !relation.NuclearThreat))
        {
            Notice(EmissaryNoticeKind.YourNuclearWeapons, actor, counterpart, Nuclear(counterpart) ? 2 : 1);
            world.Civilizations[actor].Treaties[counterpart].NuclearThreat = true;
        }
        return presentationFailure;
    }
    /// <summary>Clears owned meeting state even if closing the cosmetic leader window fails.</summary>
    public Exception? Reset()
    {
        MapKnowledge.RequireLocal(world);
        Meeting.MeetingActive = Meeting.AskedEmissary = Meeting.InitialEvaluationDone = false;
        Meeting.EmissaryResponse = 0;
        try
        { effects.CloseLeader(); return null; }
        catch (Exception error) { return error; }
    }

    public Operation Restore(EmissaryReceptionState saved)
    {
        ValidateState(saved);
        return new(this, saved.Actor, saved.Counterpart, saved.Focus, saved.Call, saved);
    }
    public static void ValidateState(EmissaryReceptionState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Counterpart is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase) || saved.Attempt < 0
            || saved.Phase is EmissaryPhase.Initial or EmissaryPhase.Completed && saved.Pending is not null
            || (saved.Phase == EmissaryPhase.Completed) != saved.Accepted.HasValue
            || (saved.Phase == EmissaryPhase.Receive) != (saved.Pending is EmissaryDecision.Receive)
            || (saved.Phase == EmissaryPhase.Intelligence) != (saved.Pending is EmissaryDecision.Intelligence)
            || saved.Phase == EmissaryPhase.Initial && (saved.Attempt != 0 || saved.Forced || saved.PresentationFailures?.Count != 0)
            || saved.Phase is EmissaryPhase.Receive or EmissaryPhase.Intelligence && (saved.Attempt == 0 || saved.Forced)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(value => value is null))
        { throw new ArgumentException("Invalid emissary continuation"); }
        if (saved.Pending is EmissaryDecision.Receive receive && (receive.Offer is null || receive.Offer.Actor is null || receive.Offer.Counterpart is null
            || receive.Offer.Actor.Civilization != saved.Actor || receive.Offer.Counterpart.Civilization != saved.Counterpart)
            || saved.Pending is EmissaryDecision.Intelligence report && (report.Visit is null || report.Visit.Observer != saved.Actor || report.Visit.Counterpart != saved.Counterpart))
        { throw new ArgumentException("Emissary decision identities changed"); }
        if (saved.Pending is EmissaryDecision.Receive offer)
        {
            foreach (var speaker in new[] { offer.Offer.Actor, offer.Offer.Counterpart })
            {
                if (speaker.Leader is null || speaker.Title is null || speaker.Plural is null || speaker.Adjective is null)
                { throw new ArgumentException("Invalid retained emissary speaker"); }
            }
        }
    }
    public sealed class Operation : IDisposable
    {
        private readonly EmissaryReception parent;
        private readonly int actor, counterpart;
        private readonly MapPoint? focus;
        private readonly string call;
        private EmissaryPhase phase;
        private int attempt;
        private bool forced, faulted, disposed, advancing;
        private readonly List<Exception> presentationFailures = [];
        public bool? Accepted { get; private set; }
        public EmissaryDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => presentationFailures.AsReadOnly();
        public bool CanCapture => !faulted && !disposed && !advancing;
        internal Operation(EmissaryReception parent, int actor, int counterpart, MapPoint? focus, string call, EmissaryReceptionState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.actor = actor;
            this.counterpart = counterpart;
            this.focus = focus;
            this.call = call;
            if (saved is null)
            { return; }
            phase = saved.Phase;
            attempt = saved.Attempt;
            forced = saved.Forced;
            Accepted = saved.Accepted;
            Pending = saved.Pending;
            presentationFailures.AddRange(saved.PresentationFailures.Select(value => new InvalidOperationException(value)));
        }
        public EmissaryReceptionState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Emissary continuation is not at a checkpoint boundary"); }
            var saved = new EmissaryReceptionState(actor, counterpart, focus, call, phase, attempt, forced, Accepted, Pending, new(presentationFailures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        private void Report(Exception? error) { if (error is not null) { presentationFailures.Add(error); } }
        private void Present(Action action) { try { action(); } catch (Exception error) { Report(error); } }
        public EmissaryDecision? Resume(int? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing emissary reception cannot resume"); }
            if (Accepted is not null)
            { return null; }
            try
            {
                advancing = true;
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                { return Pending; }
                Pending = null;
                var meeting = parent.Meeting;
                if (phase == EmissaryPhase.Initial)
                {
                    if (parent.World.Multiplayer.Saved.AutoplayActive)
                    { meeting.EmissaryResponse = -1; return Finish(false); }
                    if (meeting.AskedEmissary)
                    { return Finish(meeting.EmissaryResponse != -1); }
                    meeting.AskedEmissary = true;
                }
                else if (phase == EmissaryPhase.Receive)
                {
                    meeting.EmissaryResponse = unchecked(-answer!.Value);
                    if (meeting.EmissaryResponse == -2)
                    {
                        phase = EmissaryPhase.Intelligence;
                        return Pending = new EmissaryDecision.Intelligence(new(actor, counterpart));
                    }
                    return GreetAndFinish();
                }
                else if (phase == EmissaryPhase.Intelligence)
                { meeting.EmissaryResponse = 0; }
                if (meeting.EmissaryResponse == 0)
                {
                    if (parent.Nuclear(counterpart) && !parent.World.Civilizations[counterpart].Treaties[actor].NuclearThreat)
                    { forced = true; }
                    parent.Stance.Evaluate(actor, counterpart, call + "/stance/" + attempt++);
                    if (focus is { } point && parent.World.Map.Geometry.InBounds(point))
                    { Present(() => parent.Effects.EnsureVisible(point, actor)); }
                    if (forced)
                    { parent.Notice(EmissaryNoticeKind.ForcedReception, actor, counterpart); return GreetAndFinish(); }
                    int local = parent.World.Multiplayer.LocalHuman;
                    bool intelligence = parent.World.Civilizations[local].Treaties[counterpart].Embassy
                        || BuildingQueries.HasWonder(parent.World, parent.Rules.Definitions, local, WonderIds.UnitedNations)
                        || BuildingQueries.HasWonder(parent.World, parent.Rules.Definitions, local, WonderIds.MarcoPolo);
                    phase = EmissaryPhase.Receive;
                    return Pending = new EmissaryDecision.Receive(new(parent.Speaker(actor), parent.Speaker(counterpart),
                        DiplomaticAttitudes.Category(meeting.Attitude), intelligence));
                }
                return GreetAndFinish();
            }
            catch { faulted = true; throw; }
            finally { advancing = false; }
        }
        private EmissaryDecision? GreetAndFinish()
        {
            if (parent.Meeting.EmissaryResponse != -1)
            { Report(parent.Greet(actor, counterpart, call + "/greet")); }
            return Finish(parent.Meeting.EmissaryResponse != -1);
        }
        private EmissaryDecision? Finish(bool accepted)
        { Accepted = accepted; phase = EmissaryPhase.Completed; return Pending = null; }
        public void Dispose() => disposed = true;
    }
}
