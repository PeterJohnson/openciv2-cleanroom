using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class DiplomaticGifts
{
    public sealed partial class Operation : IDisposable
    {
        private readonly DiplomaticGifts parent;
        private readonly int a, b;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private GiftPhase phase;
        private int? transferring;
        private bool ownershipChanged;
        private GiftGrantPurpose purpose;
        private int benefit;
        private CitySlot? source, target;
        private ResearchGrants.Operation? grant;
        private bool disposed, faulted, advancing;
        private GameState World => parent.World;
        private DiplomacyWorkspace E => parent.E;
        public bool Completed => phase == GiftPhase.Completed;
        public DiplomaticGiftDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(DiplomaticGifts parent, int a, int b, string call, DiplomaticGiftState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.a = a;
            this.b = b;
            this.call = call;
            if (saved is not null)
            { RestoreSaved(saved); }
        }
        private void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public DiplomaticGiftDecision? Resume(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or advancing gift cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(World);
                if (Pending is not null && reply is null)
                { return Pending; }
                if (Pending is null)
                { reply = null; }
                Pending = null;
                advancing = true;
                return Pending = Advance(reply);
            }
            catch { faulted = true; grant?.Dispose(); throw; }
            finally { advancing = false; }
        }
        private DiplomaticGiftDecision? Advance(ResearchReply? reply)
        {
            while (!Completed)
            {
                switch (phase)
                {
                    case GiftPhase.Initial:
                        phase = GiftPhase.Menu;
                        return new DiplomaticGiftDecision.Menu(a, parent.Party(b));
                    case GiftPhase.Menu:
                        int menu = reply!.Value.Selected;
                        reply = null;
                        if (menu == 0)
                        { Cancel(); }
                        else if (menu == 1)
                        {
                            using var survey = parent.Technology.Begin(a, b, 0, default, call + "/survey", selectionOnly: true);
                            survey.Resume();
                            if (E.BestTechnology is not { } best)
                            { parent.Notice(DiplomaticGiftNoticeKind.KnowNo, a, b, 4); Complete(); break; }
                            phase = GiftPhase.Technology;
                            return new DiplomaticGiftDecision.Technology(a, parent.Advance(best), E.SecondTechnology is { } second ? parent.Advance(second) : null);
                        }
                        else if (menu == 2)
                        {
                            int v = World.Civilizations[a].Gold / 50;
                            List<int> amounts = [];
                            for (int i = 1; i <= 4; ++i)
                            {
                                int amount = unchecked((i * v / 4) * 50);
                                if (amount > 0 && (amounts.Count == 0 || amounts[^1] != amount))
                                { amounts.Add(amount); }
                            }
                            phase = GiftPhase.Gold;
                            return new DiplomaticGiftDecision.Gold(a, new(amounts));
                        }
                        else if (menu == 3)
                        {
                            List<GiftCityOption> cities = [];
                            for (int c = 0; c < World.Entities.Cities.End; ++c)
                            {
                                var city = World.Entities.Cities.Storage[c];
                                if (city.Token.Occupied && city.Owner.Value == a)
                                { cities.Add(new(new((ushort)c), city.Name)); }
                            }
                            if (cities.Count == 0)
                            { Cancel(); break; }
                            phase = GiftPhase.City;
                            return new DiplomaticGiftDecision.City(a, new(cities));
                        }
                        else
                        { Complete(); }
                        break;
                    case GiftPhase.Technology:
                        int selected = reply!.Value.Selected;
                        reply = null;
                        if (selected == 0)
                        { Wasting(); break; }
                        benefit = unchecked(AdvanceValuation.Value(World, parent.Rules, b, Required(E.BestTechnology)) * (selected == 1 ? 4 : 2));
                        Grant(Required(selected == 1 ? E.BestTechnology : E.SecondTechnology), GiftGrantPurpose.Technology);
                        break;
                    case GiftPhase.Gold:
                        int gold = reply!.Value.Selected;
                        reply = null;
                        if (gold == 0)
                        { Wasting(); break; }
                        World.Civilizations[a].Gold = unchecked(World.Civilizations[a].Gold - gold);
                        World.Civilizations[b].Gold = unchecked(World.Civilizations[b].Gold + gold);
                        Present(parent.Effects.RefreshStatus);
                        DiplomaticAttitudes.Adjust(World, b, a, unchecked(-(GoldValue(gold) * 3 / 2)));
                        parent.Accept(a, b);
                        Complete();
                        break;
                    case GiftPhase.City:
                        int cityId = reply!.Value.Selected;
                        reply = null;
                        if (cityId < 0)
                        { Cancel(); break; }
                        source = new(checked((ushort)cityId));
                        var origin = World.Entities.Cities.At(source.Value).Position;
                        int first = parent.Stacks.FirstAt(origin);
                        if (first < 0)
                        { parent.Notice(DiplomaticGiftNoticeKind.MilitaryNone, a, b); Cancel(); break; }
                        target = CityQueries.Nearest(World, origin, b).Slot;
                        if (target is null || DiplomaticAttitudes.Category(E.Attitude) > 4
                            || World.Civilizations[a].NumAdvances < World.Civilizations[b].NumAdvances
                            || World.Globals.PowerRank[a] < World.Globals.PowerRank[b]
                            || World.Civilizations[a].MilitaryStrength < World.Civilizations[b].MilitaryStrength)
                        { MilitaryNo(); break; }
                        List<GiftUnitOption> units = [];
                        for (int u = parent.Stacks.First(first); u >= 0; u = parent.Stacks.Next(u))
                        { units.Add(new(new((ushort)u), parent.Rules.Definitions.Units[World.Entities.Units.Storage[u].Type.Value].Identity.Name)); }
                        phase = GiftPhase.Unit;
                        return new DiplomaticGiftDecision.Unit(a, new(units));
                    case GiftPhase.Unit:
                        if (transferring == null)
                        {
                            int unit = reply!.Value.Selected;
                            reply = null;
                            if (unit < 0)
                            { Cancel(); break; }
                            var rule = parent.Rules.Definitions.Units[World.Entities.Units.Storage[unit].Type.Value];
                            if ((int)rule.ObsoleteBy >= 0 && parent.Knows(b, (int)rule.ObsoleteBy))
                            { MilitaryNo(); break; }
                            transferring = unit;
                        }
                        if (!Transfer(transferring.Value))
                        { return null; }
                        int accepted = transferring.Value;
                        transferring = null;
                        FinishTransfer(accepted);
                        break;
                    case GiftPhase.Grant:
                        var decision = grant!.Resume(reply?.Selected);
                        reply = null;
                        if (!grant.Completed)
                        { return decision is null ? null : new DiplomaticGiftDecision.Grant(decision); }
                        failures.AddRange(grant.PresentationFailures);
                        grant.Dispose();
                        grant = null;
                        if (purpose == GiftGrantPurpose.Technology)
                        {
                            DiplomaticAttitudes.Adjust(World, b, a, unchecked(-benefit));
                            parent.Accept(a, b);
                        }
                        Complete();
                        break;
                }
            }
            return null;
        }
        // V05 §4. Each guest placement can span several pumps. Ownership
        // changes exactly once, after detach and before the host attaches.
        private bool Transfer(int unit)
        {
            var client = World.RemoteEntities;
            var slot = new UnitSlot((ushort)unit);
            if (!ownershipChanged)
            {
                if (client == null)
                { parent.Stacks.Detach(unit, true); }
                else if (!client.Detach(slot))
                { return false; }
                int type = World.Entities.Units.Storage[unit].Type.Value;
                World.Civilizations[a].UnitsActive[type] = unchecked((byte)(World.Civilizations[a].UnitsActive[type] - 1));
                World.Entities.Units.Storage[unit].Owner = new((byte)b);
                World.Entities.Units.Storage[unit].Visibility = default;
                World.Civilizations[b].UnitsActive[type] = unchecked((byte)(World.Civilizations[b].UnitsActive[type] + 1));
                ownershipChanged = true;
                if (client != null)
                { World.NetworkMovement!.SynchronizeMovement(); }
            }
            var destination = World.Entities.Cities.At(target!.Value).Position;
            if (client != null)
            { return client.Attach(slot, destination); }
            parent.Stacks.AttachAtFront(unit, destination, true);
            return true;
        }
        private void FinishTransfer(int unit)
        {
            World.Entities.Units.Storage[unit].Home = null;
            var rule = parent.Rules.Definitions.Units[World.Entities.Units.Storage[unit].Type.Value];
            int value = unchecked((sbyte)rule.CostRows * 3);
            if (parent.Knows(b, (int)rule.Prerequisite))
            { value /= 2; }
            Present(() => parent.Effects.RefreshCity(target!.Value));
            Present(() => parent.Effects.RefreshCity(source!.Value));
            DiplomaticAttitudes.Adjust(World, b, a, unchecked(-value));
            parent.Notice(DiplomaticGiftNoticeKind.Accept, a, b, 2);
            int prerequisite = (int)parent.Rules.Definitions.Units[World.Entities.Units.Storage[unit].Type.Value].Prerequisite;
            source = target = null;
            if (!parent.Knows(b, prerequisite))
            {
                for (int advance = 0; advance < RuleLimits.Advances; ++advance)
                {
                    if (parent.Knows(b, advance) || !Research.DescendsFrom(parent.Rules.Definitions, prerequisite, advance))
                    { continue; }
                    if (advance > 0 && parent.Random.PrimaryModulo(new ChoiceKey("V05.gift-breakthrough", call), 2) == 0)
                    {
                        parent.Notice(DiplomaticGiftNoticeKind.Breakthrough, a, b, advance: advance);
                        Grant(advance, GiftGrantPurpose.Breakthrough);
                        return;
                    }
                    break;
                }
            }
            Complete();
        }
        private void Grant(int advance, GiftGrantPurpose next)
        {
            purpose = next;
            grant = parent.Grants.Begin(b, advance, a, false, call + GrantSuffix(next));
            phase = GiftPhase.Grant;
        }
        private void Complete() { source = target = null; benefit = 0; purpose = default; phase = GiftPhase.Completed; }
        private void Cancel() { parent.Request(b, -1); Complete(); }
        private void Wasting() { parent.Notice(DiplomaticGiftNoticeKind.Wasting, a, b, 4); Complete(); }
        private void MilitaryNo() { parent.Notice(DiplomaticGiftNoticeKind.MilitaryNo, a, b, 4); Complete(); }
        public void Dispose() { disposed = true; grant?.Dispose(); }
    }
}
