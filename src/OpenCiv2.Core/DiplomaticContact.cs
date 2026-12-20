using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum ContactNoticeKind { UNForce, WallForce, AllyMakesPeace, SignPeace, CancelAllied, SignNato, SignAllied, AllyMakesWar, DeclareWar, CancelPeace }
public sealed record ContactNotice(ContactNoticeKind Kind, DiplomaticParty First, DiplomaticParty Second,
    DiplomaticParty? Target = null, CitySlot? City = null, string? CityName = null);
public abstract record DiplomaticContactDecision
{
    public sealed record Scenario(LifecycleDecision Value) : DiplomaticContactDecision;
    public sealed record Audience(DiplomaticAudienceDecision Value) : DiplomaticContactDecision;
    public sealed record Grant(ResearchGrantDecision Value) : DiplomaticContactDecision;
    public sealed record Ally(AllyHelpDecision Value) : DiplomaticContactDecision;
}

public enum DiplomaticContactPhase { Initial, Permission, Completed, Audience, Exchange, AllyHelp }
/// <summary>Local contact checkpoints compose actual permission, audience, exchange and ally-help
/// children. Restore requires the matching world, rules and random state.</summary>
public sealed record DiplomaticContactState(int First, int Second, MapPoint Focus, string Call,
    DiplomaticContactPhase Phase, ScenarioPermissionState? Permission, OwnedList<string> PresentationFailures)
{
    public DiplomaticAudienceState? Audience { get; init; }
    public bool SecondAudience { get; init; }
    public AiAdvanceExchangeState? Exchange { get; init; }
    public AllyHelpState? Help { get; init; }
}

/// <summary>V04 §10 local contact dispatch and AI peace/alliance/war transitions, composed
/// with actual V05 audiences/ally help, A08 security/exchange and V04 obligations.
/// Network forwarding and two-human network parley belong to the network session.</summary>
public sealed class DiplomaticContact(GameState world, RuleState rules, DiplomaticStance stance,
    DiplomaticAudience audiences, AiAdvanceExchange exchange, DiplomaticWar war, AllyHelp help,
    Action<Event> executeEvent, Action<ContactNotice> notice)
{
    private readonly ScenarioPermissionActions? retainedEvents;
    public DiplomaticContact(GameState world, RuleState rules, DiplomaticStance stance,
        DiplomaticAudience audiences, AiAdvanceExchange exchange, DiplomaticWar war, AllyHelp help,
        ScenarioPermissionActions events, Action<ContactNotice> notice)
        : this(world, rules, stance, audiences, exchange, war, help,
            _ => throw new InvalidOperationException("Retained scenario events require their continuation"), notice)
    { retainedEvents = events; }
    private GameState World => world;
    private DiplomaticAudience Audiences => audiences;
    private AiAdvanceExchange Exchange => exchange;
    private AllyHelp Help => help;
    private DiplomaticStance Stance => stance;
    private bool AllowNegotiation(int a, int b) => ScenarioPermissions.AllowNegotiation(world, a, b, executeEvent);
    private bool Human(int c) => world.Globals.HumanPlayers.Contains(c);
    private Relationship Relation(int a, int b) => world.Civilizations[a].Treaties[b];
    private int Rank(int c) => world.Globals.PowerRank[c];
    private bool Wonder(int c, int w) => BuildingQueries.HasWonder(world, rules.Definitions, c, w);
    private DiplomaticParty Party(int c) => new(c, CivilizationText.Plural(world, rules, c), CivilizationText.Adjective(world, rules, c));
    private bool Historical => world.Globals.Status.Scenario && world.Scenario.Flags.HistoricalAi;
    private bool Observed(int a, int b)
    {
        int local = world.Multiplayer.LocalHuman;
        return Relation(local, a).Embassy || Wonder(local, WonderIds.UnitedNations) || Wonder(local, WonderIds.MarcoPolo)
            || Relation(local, b).Embassy || Wonder(local, WonderIds.UnitedNations) || Wonder(local, WonderIds.MarcoPolo)
            || world.Globals.RevealMap != 0;
    }
    private void Show(ContactNoticeKind kind, int a, int b, int? target = null, CitySlot? city = null) =>
        notice(new(kind, Party(a), Party(b), target is { } t ? Party(t) : null, city,
            city is { } c ? world.Entities.Cities.At(c).Name : null));
    public bool NeedsAudience(int a, int b) => !Relation(a, b).Contact || Relation(a, b).Incident
        || world.Civilizations[a].LastContactTurn[b] < 0 || world.Globals.Turn - world.Civilizations[a].LastContactTurn[b] > 15;
    private bool Peaceful(int a, int b) => !stance.FeelsSecure(a, b) || Wonder(b, WonderIds.GreatWall)
        || Wonder(b, WonderIds.UnitedNations) || world.Civilizations[a].Government > Government.Fundamentalism && !Relation(a, b).Aggressor;
    public Operation Begin(int first, int second, MapPoint focus, string call) => new(this, first, second, focus, call);

    public Operation Restore(DiplomaticContactState saved)
    {
        ValidateState(saved);
        if (saved.Permission is not null && retainedEvents is null)
        { throw new ArgumentException("Contact restoration requires retained scenario actions"); }
        return new(this, saved.First, saved.Second, saved.Focus, saved.Call, saved);
    }
    public static void ValidateState(DiplomaticContactState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.First is < 0 or >= EntityLimits.Civilizations || saved.Second is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || (saved.Phase == DiplomaticContactPhase.Permission) != (saved.Permission is not null)
            || (saved.Phase == DiplomaticContactPhase.Audience) != (saved.Audience is not null)
            || (saved.Phase == DiplomaticContactPhase.Exchange) != (saved.Exchange is not null)
            || (saved.Phase == DiplomaticContactPhase.AllyHelp) != (saved.Help is not null)
            || saved.Phase != DiplomaticContactPhase.Audience && saved.SecondAudience
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase is DiplomaticContactPhase.Initial or DiplomaticContactPhase.Permission && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid diplomatic contact state"); }
        if (saved.Permission is { } permission)
        {
            ScenarioPermissionActions.ValidateState(permission);
            if (saved.First == 0 || saved.Second == 0 || permission.Schism || permission.First != saved.First || permission.Second != saved.Second
                || permission.Call != saved.Call + "/permission" || permission.Allowed is not null || permission.Dispatch is null)
            { throw new ArgumentException("Invalid contact permission child"); }
        }
        if (saved.Audience is { } audience)
        {
            DiplomaticAudience.ValidateState(audience);
            if (saved.First == 0 || saved.Second == 0 || audience.Actor != (saved.SecondAudience ? saved.Second : saved.First)
                || audience.Other != (saved.SecondAudience ? saved.First : saved.Second) || audience.PlayerInitiated
                || audience.Focus != saved.Focus || audience.Call != saved.Call + (saved.SecondAudience ? "/second-audience" : "/first-audience")
                || audience.Phase is AudiencePhase.Initial or AudiencePhase.Completed)
            {
                throw new ArgumentException("Invalid contact audience child");
            }
        }
        if (saved.Exchange is { } exchange)
        {
            AiAdvanceExchange.ValidateState(exchange);
            if (saved.First == 0 || saved.Second == 0 || exchange.First != saved.First || exchange.Second != saved.Second
                || exchange.Call != saved.Call + "/exchange" || exchange.Phase != AiAdvanceExchangePhase.Grant)
            { throw new ArgumentException("Invalid contact AI exchange child"); }
        }
        if (saved.Help is { } help)
        {
            AllyHelp.ValidateState(help);
            if (saved.First == 0 || saved.Second == 0
                || !((help.Ally == saved.First && help.Enemy == saved.Second) || (help.Ally == saved.Second && help.Enemy == saved.First))
                || help.Call != saved.Call + "/ally-help" || help.Phase is AllyHelpPhase.Initial or AllyHelpPhase.Completed)
            { throw new ArgumentException("Invalid contact ally-help child"); }
        }
    }

    /// <summary>Ordered contact stages retain their real child, without replaying permission,
    /// audience, exchange or war prefixes when a private reply arrives.</summary>
    public sealed class Operation : IDisposable
    {
        private enum Stage { Initial, Permission, FirstAudience, SecondAudience, Relations, Exchange, War, AllyHelp, WarFinish, Completed }
        private readonly DiplomaticContact parent;
        private readonly int first, second;
        private readonly MapPoint focus;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private ScenarioPermissionActions.Operation? permission;
        private DiplomaticAudience.Operation? audience;
        private AiAdvanceExchange.Operation? exchange;
        private AllyHelp.Operation? demand;
        private Stage stage;
        private int warAlly, warEnemy;
        private bool disposed, faulted, advancing;
        public bool Completed => stage == Stage.Completed;
        public DiplomaticContactDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        public bool CanCapture => !disposed && !faulted && !advancing
            && first is >= 0 and < EntityLimits.Civilizations && second is >= 0 and < EntityLimits.Civilizations
            && (stage is Stage.Initial or Stage.Completed || stage == Stage.Permission && permission is { CanCapture: true }
                || stage is Stage.FirstAudience or Stage.SecondAudience && audience is { CanCapture: true }
                || stage == Stage.Exchange && exchange is { CanCapture: true } || stage == Stage.AllyHelp && demand is { CanCapture: true });
        internal Operation(DiplomaticContact parent, int a, int b, MapPoint focus, string call, DiplomaticContactState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            first = a;
            second = b;
            this.focus = focus;
            this.call = call;
            if (saved is null)
            { return; }
            stage = saved.Phase switch
            {
                DiplomaticContactPhase.Initial => Stage.Initial,
                DiplomaticContactPhase.Permission => Stage.Permission,
                DiplomaticContactPhase.Audience => saved.SecondAudience ? Stage.SecondAudience : Stage.FirstAudience,
                DiplomaticContactPhase.Exchange => Stage.Exchange,
                DiplomaticContactPhase.AllyHelp => Stage.AllyHelp,
                _ => Stage.Completed
            };
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Permission is { } retained)
            {
                permission = parent.retainedEvents!.Restore(retained);
                Pending = permission.Pending is { } pending ? new DiplomaticContactDecision.Scenario(pending) : null;
            }
            if (saved.Audience is { } retainedAudience)
            {
                audience = parent.Audiences.Restore(retainedAudience);
                Pending = audience.Pending is { } pending ? new DiplomaticContactDecision.Audience(pending) : null;
            }
            if (saved.Exchange is { } retainedExchange)
            {
                exchange = parent.Exchange.Restore(retainedExchange);
                Pending = exchange.Pending is { } pending ? new DiplomaticContactDecision.Grant(pending) : null;
            }
            if (saved.Help is { } retainedHelp)
            {
                warAlly = retainedHelp.Ally;
                warEnemy = retainedHelp.Enemy;
                demand = parent.Help.Restore(retainedHelp);
                Pending = demand.Pending is { } pending ? new DiplomaticContactDecision.Ally(pending) : null;
            }
        }
        public DiplomaticContactState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Contact has no supported checkpoint boundary"); }
            var saved = new DiplomaticContactState(first, second, focus, call, stage switch
            {
                Stage.Initial => DiplomaticContactPhase.Initial,
                Stage.Permission => DiplomaticContactPhase.Permission,
                Stage.FirstAudience or Stage.SecondAudience => DiplomaticContactPhase.Audience,
                Stage.Exchange => DiplomaticContactPhase.Exchange,
                Stage.AllyHelp => DiplomaticContactPhase.AllyHelp,
                _ => DiplomaticContactPhase.Completed
            }, permission?.Capture(), new(failures.Select(error => error.Message)))
            { Audience = audience?.Capture(), SecondAudience = stage == Stage.SecondAudience, Exchange = exchange?.Capture(), Help = demand?.Capture() };
            ValidateState(saved);
            return saved;
        }
        public DiplomaticContactDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or advancing contact cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                { return Pending; }
                if (Pending is null)
                { answer = null; }
                Pending = null;
                advancing = true;
                return Pending = Advance(answer);
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private DiplomaticContactDecision? Advance(ResearchReply? answer)
        {
            var world = parent.World;
            while (!Completed)
            {
                switch (stage)
                {
                    case Stage.Initial:
                        if (first == 0 || second == 0 || world.Globals.Turn == 0)
                        { stage = Stage.Completed; break; }
                        stage = Stage.FirstAudience;
                        if (world.Events.Loaded)
                        {
                            if (parent.retainedEvents is not null)
                            {
                                permission = parent.retainedEvents.BeginNegotiation(first, second, call + "/permission");
                                stage = Stage.Permission;
                            }
                            else if (!parent.AllowNegotiation(first, second))
                            { stage = Stage.Completed; }
                        }
                        break;
                    case Stage.Permission:
                        var permitted = permission!.Resume(answer);
                        answer = null;
                        if (permission.Allowed is null)
                        { return permitted is null ? null : new DiplomaticContactDecision.Scenario(permitted); }
                        failures.AddRange(permission.PresentationFailures);
                        stage = permission.Allowed.Value ? Stage.FirstAudience : Stage.Completed;
                        permission.Dispose();
                        permission = null;
                        break;
                    case Stage.FirstAudience:
                    case Stage.SecondAudience:
                        if (stage == Stage.FirstAudience && world.NetworkDecisions is { } remote && (!parent.Human(first) || !parent.Human(second)))
                        {
                            int human = parent.Human(first) ? first : second;
                            int ai = human == first ? second : first;
                            if (parent.Human(human) && human != world.Multiplayer.LocalHuman && parent.NeedsAudience(human, ai))
                            {
                                remote.Audience(human, ai, focus);
                                stage = Stage.Completed;
                                break;
                            }
                        }
                        if (world.NetworkDecisions is { } network && parent.Human(first) && parent.Human(second))
                        {
                            stage = Stage.Relations;
                            int last = world.Civilizations[first].LastContactTurn[second];
                            if ((!parent.Relation(first, second).Contact || last < 0 || world.Globals.Turn - last > 15)
                                && network.Meet(first, second))
                            { return null; }
                            break;
                        }
                        bool forward = stage == Stage.FirstAudience;
                        int actor = forward ? first : second, other = forward ? second : first;
                        if (audience is null)
                        {
                            // The second admission reads state after the first audience finishes.
                            if (!parent.Human(actor) || actor != world.Multiplayer.LocalHuman || !parent.NeedsAudience(actor, other))
                            { stage = forward ? Stage.SecondAudience : Stage.Relations; break; }
                            audience = parent.Audiences.Begin(actor, other, false, focus, call + (forward ? "/first-audience" : "/second-audience"));
                        }
                        var received = audience.Resume(answer);
                        answer = null;
                        if (!audience.Completed)
                        { return received is null ? null : new DiplomaticContactDecision.Audience(received); }
                        failures.AddRange(audience.PresentationFailures);
                        audience.Dispose();
                        audience = null;
                        stage = forward ? Stage.SecondAudience : Stage.Relations;
                        break;
                    case Stage.Relations:
                        if (!parent.Relation(first, second).Contact)
                        { DiplomaticRelations.Set(world, first, second, new() { ChangedThisTurn = true }); }
                        bool firstContact = !parent.Relation(first, second).Contact;
                        DiplomaticRelations.Set(world, first, second, new() { Contact = true, RecentContact = true });
                        stage = Stage.Completed;
                        if (parent.Human(first) || parent.Human(second)
                            || (unchecked(world.Globals.Turn + first + second) & 3) != 0 && !firstContact)
                        { break; }
                        if (parent.Historical && (first == 1 && second == 3 || first == 3 && second == 1) && world.Globals.Turn <= 4)
                        { break; }
                        if (parent.Peaceful(first, second) && parent.Peaceful(second, first))
                        {
                            exchange = parent.Exchange.Begin(first, second, call + "/exchange");
                            stage = Stage.Exchange;
                        }
                        else if (!parent.Relation(first, second).War || firstContact)
                        { stage = Stage.War; }
                        break;
                    case Stage.Exchange:
                        var traded = exchange!.Resume(answer?.Selected);
                        answer = null;
                        if (!exchange.Completed)
                        { return traded is null ? null : new DiplomaticContactDecision.Grant(traded); }
                        failures.AddRange(exchange.PresentationFailures);
                        exchange.Dispose();
                        exchange = null;
                        if (!parent.Relation(first, second).Peace)
                        { parent.Peace(first, second); }
                        else
                        { parent.Alliance(first, second, focus, call); }
                        stage = Stage.Completed;
                        break;
                    case Stage.War:
                        stage = Stage.WarFinish;
                        if (world.Multiplayer.Saved.AutoplayActive)
                        { break; }
                        int local = world.Multiplayer.LocalHuman;
                        int? ally = parent.Relation(local, first).Alliance ? first : parent.Relation(local, second).Alliance ? second : null;
                        if (ally is { } side)
                        {
                            warAlly = side;
                            warEnemy = side == first ? second : first;
                            if (!parent.Stance.FeelsSecure(warAlly, warEnemy))
                            {
                                demand = parent.Help.Begin(warAlly, warEnemy, call + "/ally-help");
                                stage = Stage.AllyHelp;
                            }
                            else
                            { parent.Show(ContactNoticeKind.AllyMakesWar, warAlly, warEnemy); }
                        }
                        else if (parent.Observed(first, second))
                        {
                            parent.Show(parent.Relation(first, second).Peace && !parent.Relation(first, second).Alliance
                            ? ContactNoticeKind.CancelPeace : ContactNoticeKind.DeclareWar, first, second);
                        }
                        break;
                    case Stage.AllyHelp:
                        var requested = demand!.Resume(answer?.Selected);
                        answer = null;
                        if (!demand.Completed)
                        { return requested is null ? null : new DiplomaticContactDecision.Ally(requested); }
                        failures.AddRange(demand.PresentationFailures);
                        demand.Dispose();
                        demand = null;
                        parent.Show(ContactNoticeKind.AllyMakesWar, warAlly, warEnemy);
                        stage = Stage.WarFinish;
                        break;
                    case Stage.WarFinish:
                        DiplomaticRelations.Clear(world, first, second, new() { Peace = true });
                        DiplomaticRelations.Set(world, first, second, new() { War = true });
                        if (parent.Relation(first, second).Vendetta)
                        {
                            DiplomaticRelations.Clear(world, first, second, new() { Vendetta = true });
                            world.Civilizations[first].Treaties[second].Aggressor = true;
                        }
                        stage = Stage.Completed;
                        break;
                }
            }
            return null;
        }
        private void DisposeChildren()
        { permission?.Dispose(); audience?.Dispose(); exchange?.Dispose(); demand?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
    private void Peace(int a, int b)
    {
        if (!world.Multiplayer.Saved.AutoplayActive)
        {
            if (Relation(a, b).Aggressor)
            {
                if (Wonder(b, WonderIds.UnitedNations))
                { Show(ContactNoticeKind.UNForce, a, b); }
                else if (Wonder(b, WonderIds.GreatWall))
                { Show(ContactNoticeKind.WallForce, a, b); }
            }
            if (Relation(b, a).Aggressor)
            {
                if (Wonder(a, WonderIds.UnitedNations))
                { Show(ContactNoticeKind.UNForce, b, a); }
                else if (Wonder(a, WonderIds.GreatWall))
                { Show(ContactNoticeKind.WallForce, b, a); }
            }
            int local = world.Multiplayer.LocalHuman;
            if (Relation(local, a).Alliance)
            { Show(ContactNoticeKind.AllyMakesPeace, a, b); }
            else if (Relation(local, b).Alliance)
            { Show(ContactNoticeKind.AllyMakesPeace, b, a); }
            else if (Observed(a, b))
            { Show(ContactNoticeKind.SignPeace, a, b); }
        }
        DiplomaticRelations.Set(world, a, b, new() { Peace = true });
    }
    private void Alliance(int a, int b, MapPoint focus, string call)
    {
        bool wasAllied = Relation(a, b).Alliance, useExisting = wasAllied, leaderGap = false;
        if (Rank(a) == 7 && Rank(b) > 3)
        { useExisting = false; leaderGap = true; }
        if (Rank(b) == 7 && Rank(a) > 3)
        { useExisting = false; leaderGap = true; }
        int alliedThirds = 0;
        int? target = null;
        bool targetLeader = false;
        for (int c = 1; c < EntityLimits.Civilizations; ++c)
        {
            if (c == a || c == b)
            { continue; }
            if (Relation(a, c).Alliance || Relation(b, c).Alliance)
            { ++alliedThirds; }
            else
            {
                targetLeader = Human(c) && Rank(c) == 7 && world.Globals.Difficulty != Difficulty.Chieftain
                    && world.Civilizations[c].CityCount >= 5 && world.Globals.Turn >= 201;
                if (targetLeader)
                { target = c; break; }
                if (world.Globals.Difficulty != Difficulty.Chieftain && (useExisting
                    ? !Relation(a, c).Peace && !Relation(b, c).Peace
                    : !leaderGap && DiplomaticAttitudes.Hostile(world, a, c) && Rank(a) <= Rank(c)
                        && DiplomaticAttitudes.Hostile(world, b, c) && Rank(b) <= Rank(c)))
                { target = c; break; }
            }
        }
        if (Historical && (a == 6 && b == 7 || a == 7 && b == 6) && world.Globals.Turn > 1)
        { target = 0; }
        if (target is null or < 1 || alliedThirds != 0 && !useExisting
            && (!targetLeader || world.Civilizations[world.Globals.PlayerCiv].Reputation < alliedThirds))
        {
            if (wasAllied && !world.Multiplayer.Saved.AutoplayActive && Observed(a, b))
            { Show(ContactNoticeKind.CancelAllied, a, b); }
            DiplomaticRelations.Clear(world, a, b, new() { Alliance = true });
            return;
        }
        int t = target.Value;
        if (!wasAllied)
        {
            bool joined = false;
            if (Observed(a, b) || Human(t) && (Relation(world.Multiplayer.LocalHuman, a).Contact || Relation(world.Multiplayer.LocalHuman, b).Contact))
            {
                if (!world.Multiplayer.Saved.AutoplayActive)
                {
                    if (targetLeader)
                    { Show(ContactNoticeKind.SignNato, a, b, t, CityQueries.Nearest(world, focus, a, b).Slot); }
                    else
                    { Show(ContactNoticeKind.SignAllied, a, b, t); }
                }
                joined = war.JoinAllyWar(a, t, b, call + "/first-ally");
                joined |= war.JoinAllyWar(b, t, a, call + "/second-ally");
            }
            if (Human(t) && !world.Civilizations[t].SpaceshipFlags.Launched && !joined)
            {
                if (!Relation(a, t).War)
                { DiplomaticRelations.Set(world, a, t, new() { Incident = true }); }
                if (!Relation(a, t).War)
                { DiplomaticRelations.Set(world, b, t, new() { Incident = true }); }
            }
        }
        DiplomaticRelations.Set(world, a, b, new() { Alliance = true });
    }
}
