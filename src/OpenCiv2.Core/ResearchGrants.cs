using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum ResearchUnlockKind { Improvement, Unit }
public sealed record ResearchUnlock(ResearchUnlockKind Kind, int Identity, string Name);
public sealed record AdvanceAcquisitionNotice(int Civilization, int Advance, int Source, string CivilizationName,
    string AdvanceName, string? SourceName, bool IncludeImage, OwnedList<ResearchUnlock> Unlocks);
public sealed record BarracksSaleNotice(int Civilization, int Advance, int Count, int Value, bool IncludeImages);
public sealed record GoldenAgeNotice(int Civilization, CityTarget City, string Adjective, string CityName);
public sealed record WonderExpiryNotice(int Advance, int Wonder, CitySlot City, int Owner, bool IncludeImages);

/// <summary>V03 semantic notices and required emissary decision. Diplomacy reset is an owning child,
/// not a fabricated audience; the grant does not implement full V04/V05 negotiations.</summary>
public interface IResearchGrantEffects
{
    bool DiplomacyActive { get; }
    void Acquired(AdvanceAcquisitionNotice notice);
    bool ReceiveEmissary(int civilization);
    void EmissaryKnowledge(int civilization, int advance);
    void ResetDiplomacy();
    void Encyclopedia(int advance);
    void BarracksSold(BarracksSaleNotice notice);
    void GoldenAge(GoldenAgeNotice notice);
    void WonderExpired(WonderExpiryNotice notice);
    void RefreshStatus();
}

public abstract record ResearchGrantDecision : LifecycleDecision
{
    public sealed record Government(ResearchGovernmentChoice Choice) : ResearchGrantDecision;
    public sealed record Emissary(EmissaryDecision Decision) : ResearchGrantDecision;
}

public enum ResearchGrantPhase { Initial, Emissary, GovernmentEntry, Government, Effects, Library, Completed }
/// <summary>Owned local continuation. Restore with the matching world, rules and RNG image;
/// this value does not include session authority, queued replies or a save-file envelope.</summary>
public sealed record ResearchGrantState(int Civilization, int Advance, int Source, bool SkipPedia, string Call,
    bool Retained, ResearchGrantPhase Phase, bool FirstDiscovery, EmissaryReceptionState? Emissary,
    ResearchGovernmentState? Government, ResearchGrantState? Library, OwnedList<string> PresentationFailures);

/// <summary>V03 §10 locally authorized grants and first-discovery effects. Composes actual C08
/// Leonardo/ownership/storage and recursively completes Great Library grants. Government/tutorial
/// prompts remain an explicit owning child; network authority and publication are not supplied here.</summary>
public sealed class ResearchGrants(GameState world, RuleState ruleState, GameplayRandom random, WonderEffects wonders,
    Action<int, int> governmentPrompts, IResearchGrantEffects effects)
{
    public const int MaximumCheckpointDepth = 64;
    private RuleTables rules => ruleState.Definitions;
    private readonly ResearchGovernmentPrompts? retainedGovernments;
    private readonly EmissaryReception? retainedEmissary;
    private GameState World => world;
    private IResearchGrantEffects Effects => effects;
    private void LegacyGovernment(int civilization, int advance) => governmentPrompts(civilization, advance);

    /// <summary>Production retained composition. Use Begin so real government and emissary choices
    /// can suspend without repeating the stored advance or its earlier effects.</summary>
    public ResearchGrants(GameState world, RuleState rules, GameplayRandom random, WonderEffects wonders,
        ResearchGovernmentPrompts governments, EmissaryReception emissary, IResearchGrantEffects effects)
        : this(world, rules, random, wonders, governments.Run, effects)
    { retainedGovernments = governments; retainedEmissary = emissary; }

    public Operation Begin(int civilization, int advance, int source, bool skipPedia, string call)
    {
        // Existing callers explicitly supplying synchronous adapters can use the same parent
        // continuation. Production composition supplies the retained children instead.
        return new(this, civilization, advance, source, skipPedia, call, retainedGovernments is not null);
    }
    public Operation Restore(ResearchGrantState saved)
    {
        ValidateState(saved);
        if (saved.Retained != (retainedGovernments is not null))
        { throw new ArgumentException("Research grant decision services changed"); }
        return new(this, saved.Civilization, saved.Advance, saved.Source, saved.SkipPedia, saved.Call, saved.Retained, saved);
    }
    public static void ValidateState(ResearchGrantState saved) => Validate(saved, 0);
    private static void Validate(ResearchGrantState saved, int depth)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (depth >= MaximumCheckpointDepth || saved.Civilization is < 0 or >= EntityLimits.Civilizations || saved.Advance < 0
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || saved.Phase is ResearchGrantPhase.GovernmentEntry or ResearchGrantPhase.Effects
            || saved.Phase == ResearchGrantPhase.Emissary && !saved.FirstDiscovery
            || saved.Phase == ResearchGrantPhase.Government && saved.Source == 0
            || (saved.Phase == ResearchGrantPhase.Emissary) != (saved.Emissary is not null)
            || (saved.Phase == ResearchGrantPhase.Government) != (saved.Government is not null)
            || (saved.Phase == ResearchGrantPhase.Library) != (saved.Library is not null)
            || !saved.Retained && saved.Phase is not (ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            || saved.Phase == ResearchGrantPhase.Initial && (saved.FirstDiscovery || saved.PresentationFailures?.Count != 0)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(value => value is null))
        { throw new ArgumentException("Invalid research grant continuation"); }
        if (saved.Emissary is { } emissary)
        {
            EmissaryReception.ValidateState(emissary);
            if (emissary.Accepted is not null || emissary.Pending is null || emissary.Counterpart != saved.Civilization
                || emissary.Call != saved.Call + "/emissary" || emissary.Focus is not null)
            { throw new ArgumentException("Invalid retained grant emissary"); }
        }
        if (saved.Government is { } government)
        {
            ResearchGovernmentPrompts.ValidateState(government);
            if (government.Completed || government.Pending is null || government.Civilization != saved.Civilization || government.Advance != saved.Advance)
            { throw new ArgumentException("Invalid retained grant government choice"); }
        }
        if (saved.Library is { } library)
        {
            Validate(library, depth + 1);
            if (library.Civilization == 0 || library.Advance != saved.Advance || library.Source != -2 || library.SkipPedia || library.Retained != saved.Retained
                || library.Call != saved.Call + "/library/" + library.Civilization || library.Phase is ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            { throw new ArgumentException("Invalid recursive Library grant"); }
        }
    }
    public sealed class Operation : IDisposable
    {
        private readonly ResearchGrants parent;
        private readonly int civilization, advance, source;
        private readonly bool skipPedia;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private ResearchGrantPhase phase;
        private bool first, faulted, disposed, advancing, forwarded;
        private EmissaryReception.Operation? reception;
        private ResearchGovernmentPrompts.Operation? government;
        private Operation? library;
        internal bool Retained { get; }
        public bool Completed => phase == ResearchGrantPhase.Completed;
        public ResearchGrantDecision? Pending { get; private set; }
        public bool CanCapture => !faulted && !disposed && !advancing && (reception?.CanCapture ?? true)
            && (government?.CanCapture ?? true) && (library?.CanCapture ?? true);
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(ResearchGrants parent, int civilization, int advance, int source, bool skipPedia, string call, bool retained,
            ResearchGrantState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.civilization = civilization;
            this.advance = advance;
            this.source = source;
            this.skipPedia = skipPedia;
            this.call = call;
            Retained = retained;
            if (saved is null)
            { return; }
            phase = saved.Phase;
            first = saved.FirstDiscovery;
            failures.AddRange(saved.PresentationFailures.Select(value => new InvalidOperationException(value)));
            if (saved.Emissary is { } emissary)
            { reception = parent.retainedEmissary!.Restore(emissary); Pending = new ResearchGrantDecision.Emissary(reception.Pending!); }
            if (saved.Government is { } governments)
            { government = parent.retainedGovernments!.Restore(governments); Pending = new ResearchGrantDecision.Government(government.Pending!); }
            if (saved.Library is { } child)
            { library = parent.Restore(child); Pending = library.Pending; }
        }
        public ResearchGrantState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Research grant is not at a checkpoint boundary"); }
            var saved = Capture(0);
            ValidateState(saved);
            return saved;
        }
        private ResearchGrantState Capture(int depth)
        {
            if (depth >= MaximumCheckpointDepth)
            { throw new InvalidOperationException("Research grant checkpoint nesting budget exceeded"); }
            return new(civilization, advance, source, skipPedia, call, Retained, phase, first, reception?.Capture(), government?.Capture(),
                library?.Capture(depth + 1), new(failures.Select(error => error.Message)));
        }
        public ResearchGrantDecision? Resume(int? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing research grant cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                advancing = true;
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                { return Pending; }
                if (Pending is null)
                { answer = null; }
                Pending = null;
                var result = Pending = Advance(answer);
                if (Completed && !forwarded)
                { parent.World.NetworkMovement?.Synchronize(); }
                return result;
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private ResearchGrantDecision? Advance(int? answer)
        {
            while (true)
            {
                switch (phase)
                {
                    case ResearchGrantPhase.Initial:
                        var world = parent.World;
                        if (world.NetworkDecisions is { } remote && world.Globals.CivsAlive.Contains(civilization) &&
                            parent.Human(civilization) && civilization != world.Multiplayer.LocalHuman)
                        {
                            forwarded = true;
                            remote.Advance(civilization, advance, source, skipPedia);
                            phase = ResearchGrantPhase.Completed;
                            return null;
                        }
                        first = Research.StoreAdvance(parent.World, civilization, advance, source);
                        if (parent.World.Globals.Turn == 0)
                        { phase = ResearchGrantPhase.Completed; return null; }
                        parent.World.Civilizations[civilization].NumAdvances = unchecked((byte)(parent.World.Civilizations[civilization].NumAdvances + 1));
                        if (parent.ShouldAnnounce(civilization, source))
                        { parent.Announce(civilization, advance, source); }
                        else if (parent.ShouldReceive(civilization, first, call))
                        {
                            if (Retained)
                            {
                                reception = parent.retainedEmissary!.Begin(parent.World.Multiplayer.LocalHuman, civilization, null, call + "/emissary");
                                phase = ResearchGrantPhase.Emissary;
                                continue;
                            }
                            if (parent.Effects.ReceiveEmissary(civilization))
                            { parent.Effects.EmissaryKnowledge(civilization, advance); }
                            parent.Effects.ResetDiplomacy();
                        }
                        phase = ResearchGrantPhase.GovernmentEntry;
                        continue;
                    case ResearchGrantPhase.Emissary:
                        if (reception!.Resume(answer) is { } offer)
                        { return new ResearchGrantDecision.Emissary(offer); }
                        answer = null;
                        failures.AddRange(reception.PresentationFailures);
                        if (reception.Accepted == true)
                        { parent.Effects.EmissaryKnowledge(civilization, advance); }
                        var reset = parent.retainedEmissary!.Reset();
                        if (reset is not null)
                        { failures.Add(reset); }
                        reception.Dispose();
                        reception = null;
                        phase = ResearchGrantPhase.GovernmentEntry;
                        continue;
                    case ResearchGrantPhase.GovernmentEntry:
                        if (parent.Human(civilization) && civilization == parent.World.Multiplayer.LocalHuman && source != 0 && !parent.World.Multiplayer.Saved.AutoplayActive)
                        {
                            if (!parent.Effects.DiplomacyActive && parent.World.Globals.GameOptions.AdvanceCivilopedia && !skipPedia)
                            { parent.Effects.Encyclopedia(advance); }
                            if (Retained)
                            {
                                government = parent.retainedGovernments!.Begin(civilization, advance);
                                phase = ResearchGrantPhase.Government;
                                continue;
                            }
                            parent.LegacyGovernment(civilization, advance);
                        }
                        phase = ResearchGrantPhase.Effects;
                        continue;
                    case ResearchGrantPhase.Government:
                        if (government!.Resume(answer) is { } choice)
                        { return new ResearchGrantDecision.Government(choice); }
                        answer = null;
                        government.Dispose();
                        government = null;
                        phase = ResearchGrantPhase.Effects;
                        continue;
                    case ResearchGrantPhase.Effects:
                        parent.AfterGovernment(civilization, advance, first, source, call);
                        if (parent.LibraryRecipient(advance) is { } recipient)
                        {
                            library = new(parent, recipient, advance, -2, false, call + "/library/" + recipient, Retained);
                            phase = ResearchGrantPhase.Library;
                            continue;
                        }
                        phase = ResearchGrantPhase.Completed;
                        return null;
                    case ResearchGrantPhase.Library:
                        var pending = library!.Resume(answer);
                        answer = null;
                        if (!library.Completed)
                        { return pending; }
                        failures.AddRange(library.PresentationFailures);
                        library.Dispose();
                        library = null;
                        phase = ResearchGrantPhase.Completed;
                        return null;
                    default:
                        throw new InvalidOperationException("Unsupported research grant phase");
                }
            }
        }
        private void DisposeChildren() { reception?.Dispose(); government?.Dispose(); library?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }

    private bool Human(int c) => world.Globals.HumanPlayers.Contains(c & 31);
    private bool Knows(int c, int a) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, c, a);
    private bool Wonder(int c, int w) => BuildingQueries.HasWonder(world, rules, c, w);

    /// <summary>Synchronous compatibility entry for callers supplying synchronous decision adapters.
    /// Retained service graphs must use Begin; they cannot silently answer a human prompt.</summary>
    public void Grant(int civilization, int advance, int source, bool skipPedia, string call)
    {
        if (retainedGovernments is not null)
        { throw new InvalidOperationException("Use Begin for retained research grants"); }
        using var operation = new Operation(this, civilization, advance, source, skipPedia, call, false);
        while (!operation.Completed)
        {
            if (operation.Resume() is not null)
            { throw new InvalidOperationException("A synchronous grant cannot suspend for a decision"); }
        }
    }
    private bool ShouldReceive(int civilization, bool first, string call) =>
        !world.Multiplayer.Saved.AutoplayActive && !Human(civilization) && first
        && random.SecondaryRange(new ChoiceKey("V03.emissary", call), 0, 2) == 0
        && world.Multiplayer.LocalHuman is >= 0 and < EntityLimits.Civilizations
        && world.Civilizations[civilization].Treaties[world.Multiplayer.LocalHuman].Contact
        && !world.Civilizations[civilization].Treaties[world.Multiplayer.LocalHuman].Alliance
        && !world.Civilizations[world.Multiplayer.LocalHuman].Treaties[civilization].Embassy
        && !Wonder(world.Multiplayer.LocalHuman, WonderIds.UnitedNations)
        && !Wonder(world.Multiplayer.LocalHuman, WonderIds.MarcoPolo);
    private void AfterGovernment(int civilization, int advance, bool first, int source, string call)
    {
        int mobile = (int)RuleNormalization.FollowDisabled((AdvanceReference)AdvanceIds.MobileWarfare, rules.Advances);
        if (advance == AdvanceIds.Gunpowder || advance == mobile)
        {
            SellBarracks(civilization, advance);
        }

        if (first)
        {
            if (advance == AdvanceIds.Philosophy)
            {
                world.Civilizations[civilization].Flags.PendingFreeAdvance = true;
                if (!world.Multiplayer.Saved.AutoplayActive && (world.Multiplayer.LocalHuman != civilization || source != 0))
                {
                    ShowGoldenAge(civilization, call + "/philosophy");
                }
            }
            world.Globals.FirstDiscoverer[advance] = unchecked((byte)(world.Globals.FirstDiscoverer[advance] | (byte)civilization));
            if (!world.Multiplayer.Saved.AutoplayActive)
            {
                for (int w = 0; w < RuleLimits.Wonders; ++w)
                {
                    if ((int)rules.WonderObsolescence[w] == advance && world.Globals.WonderCity[w] >= 0)
                    {
                        var slot = new CitySlot((ushort)world.Globals.WonderCity[w]);
                        int owner = unchecked((sbyte)world.Entities.Cities.At(slot).Owner.Value);
                        if (Human(owner))
                        {
                            var notice = new WonderExpiryNotice(advance, w, slot, owner, !effects.DiplomacyActive);
                            world.NetworkDecisions?.WonderExpired(notice, rules.Advances[advance].Identity.Name,
                                rules.Improvements[39 + w].Identity.Name);
                            effects.WonderExpired(notice);
                        }
                    }
                }
            }
        }
        wonders.UpgradeForLeonardo(civilization);
    }
    private int? LibraryRecipient(int advance)
    {
        if (BuildingQueries.ActiveOwner(world, rules, WonderIds.GreatLibrary) is > 0 and var library && !Knows(library, advance))
        {
            int count = 0;
            for (int c = 1; c < EntityLimits.Civilizations; ++c)
            { if (Knows(c, advance)) { ++count; } }
            if (count > 1)
            { return library; }
        }
        return null;
    }

    private bool ShouldAnnounce(int c, int source)
    {
        if (world.Multiplayer.Saved.AutoplayActive)
        {
            return false;
        }

        int local = world.Multiplayer.LocalHuman;
        // V03 absent-observer repair: N04 publishes -1 during the AI segment.
        if (local is < 0 or >= EntityLimits.Civilizations)
        { return false; }
        if (local == c)
        {
            return source < 0 || source == c && !world.Globals.GameOptions.AdvanceCivilopedia;
        }

        bool observed = world.Civilizations[local].Treaties[c].Embassy || Wonder(local, WonderIds.UnitedNations)
            || Wonder(local, WonderIds.MarcoPolo) || world.Civilizations[local].Treaties[c].Alliance || world.Globals.RevealMap != 0;
        return observed && world.Globals.CivsAlive.Contains(c & 31);
    }

    private void Announce(int c, int advance, int source)
    {
        var unlocks = new List<ResearchUnlock>();
        if (c != world.Multiplayer.LocalHuman || !Human(world.Multiplayer.LocalHuman))
        {
            for (int i = 0; i < RuleLimits.Improvements; ++i)
            {
                if ((int)rules.Improvements[i].Prerequisite == advance)
                {
                    unlocks.Add(new(ResearchUnlockKind.Improvement, i, rules.Improvements[i].Identity.Name));
                }
            }

            for (int i = 0; i < RuleLimits.UnitTypes; ++i)
            {
                if ((int)rules.Units[i].Prerequisite == advance)
                {
                    unlocks.Add(new(ResearchUnlockKind.Unit, i, rules.Units[i].Identity.Name));
                }
            }
        }
        string? from = source == 0 || source == c ? null : source < 0
            ? rules.Improvements[39 + WonderIds.GreatLibrary].Identity.Name : CivilizationText.Plural(world, ruleState, source);
        effects.Acquired(new(c, advance, source, CivilizationText.Plural(world, ruleState, c), rules.Advances[advance].Identity.Name, from,
            !effects.DiplomacyActive, new(unlocks)));
    }

    private void SellBarracks(int c, int advance)
    {
        int count = 0;
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            ref var city = ref world.Entities.Cities.Storage[i];
            if (!city.Token.Occupied || unchecked((sbyte)city.Owner.Value) != unchecked((byte)c))
            {
                continue;
            }

            var slot = new CitySlot((ushort)i);
            if (BuildingQueries.HasBuilding(world, slot, BuildingIds.Barracks))
            {
                ++count;
            }

            BuildingQueries.SetBuilding(world, slot, BuildingIds.Barracks, false);
        }
        if (count == 0)
        {
            return;
        }

        int value = unchecked(rules.Improvements[BuildingIds.Barracks].CostRows * rules.Cosmic.ShieldBoxRows * count);
        if (Human(c))
        {
            effects.BarracksSold(new(c, advance, count, value, !effects.DiplomacyActive));
        }

        world.Civilizations[c].Gold = unchecked(world.Civilizations[c].Gold + value);
        if (c == world.Multiplayer.LocalHuman)
        {
            effects.RefreshStatus();
        }
    }

    /// <summary>V03 first-discovery/completion notice selection; this does not change city happiness.</summary>
    public void ShowGoldenAge(int c, string call)
    {
        MapKnowledge.RequireLocal(world);
        string adjective = CivilizationText.Adjective(world, ruleState, c);
        CitySlot? selected = null;
        int best = 0;
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            ref var city = ref world.Entities.Cities.Storage[i];
            if (!city.Token.Occupied || unchecked((sbyte)city.Owner.Value) != c)
            {
                continue;
            }

            var slot = new CitySlot((ushort)i);
            int weight = city.Size;
            if (BuildingQueries.HasBuilding(world, slot, BuildingIds.Palace))
            {
                weight *= 2;
            }

            int score = weight <= 1 ? 1 : random.PrimaryModulo(new ChoiceKey("V03.golden-age", call, i), weight) + 1;
            if (score >= best)
            { best = score; selected = slot; }
        }
        if (selected is { } chosen)
        {
            ref var city = ref world.Entities.Cities.At(chosen);
            var notice = new GoldenAgeNotice(c, new(chosen, city.Token), adjective, city.Name);
            world.NetworkDecisions?.GoldenAge(notice);
            effects.GoldenAge(notice);
        }
    }
}
