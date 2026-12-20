using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class HutEntry
{
    public sealed partial class Operation : IDisposable
    {
        private readonly HutEntry parent;
        private readonly UnitSlot slot;
        private readonly MovementContinuation movement;
        private readonly string call;
        private HutPhase phase;
        private int actor, near, redirect, step;
        private int outcome = -1;
        private MapPoint point, target;
        private bool single, disposed, faulted, advancing;
        private CityCreation.Operation? city;
        private UnitCreation.Operation? unit;
        private ResearchGrants.Operation? grant;
        private HutCityVisit? window;
        private readonly List<Exception> presentationFailures = [];
        public bool Completed => phase == HutPhase.Completed;
        public HutDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => presentationFailures.AsReadOnly();
        private GameState World => parent.World;
        internal Operation(HutEntry parent, UnitSlot slot, MovementContinuation movement, string call)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.slot = slot;
            this.movement = movement;
            this.call = call;
        }
        private void Present(Action action) { try { action(); } catch (Exception error) { presentationFailures.Add(error); } }
        private void Notice(HutNoticeKind kind, int? amount = null, int? advance = null)
        {
            if (movement.LocalHuman)
            {
                parent.Effects.Notice(new(kind, actor, point, amount, advance));
            }
        }
        private int Roll(string site, int bound, int index = 0) => parent.Roll(site, call, bound, index);
        private HutDecision? Complete() { phase = HutPhase.Completed; return Pending = null; }
        private HutDecision? Redirect(int next) { outcome = next; ++redirect; phase = HutPhase.Outcome; return null; }
        private static HutDecision? Contact(DiplomaticContactDecision? contact) => contact is null ? null : new HutDecision.Contact(contact);
        public HutDecision? Resume(int? reply = null) => ResumeDecision(reply is { } selected ? new(selected) : null);
        public HutDecision? ResumeDecision(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("A failed or executing hut operation cannot resume");
            }

            if (Completed)
            {
                return null;
            }

            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(World);
                if (Pending is not null && reply is null)
                {
                    return Pending;
                }

                reply = Pending is null ? null : reply;
                Pending = null;
                while (true)
                {
                    switch (phase)
                    {
                        case HutPhase.Initial:
                            outcome = parent.Start(slot, call, out actor, out point, out near);
                            if (outcome == -1)
                            {
                                return Complete();
                            }

                            phase = HutPhase.Outcome;
                            break;
                        case HutPhase.Outcome:
                            switch (outcome)
                            {
                                case 0:
                                    if (near < 4 || World.Civilizations[actor].CityCount == 0 && World.Globals.Turn < 50 && parent.UnsupportedSettlers(null) > 1)
                                    {
                                        return Redirect(1);
                                    }

                                    if (World.Map.ClaimantOrFertility(point) <= 11)
                                    {
                                        return Redirect(5);
                                    }

                                    Notice(HutNoticeKind.Tribe);
                                    city = parent.Cities.Begin(new((byte)actor), point, call + "/city");
                                    phase = HutPhase.City;
                                    break;
                                case 1:
                                    Notice(HutNoticeKind.Mercenaries);
                                    unit = parent.Units.Begin(new((byte)parent.MercenaryType(call)), new((byte)actor), point, call + "/mercenary");
                                    phase = HutPhase.Mercenary;
                                    break;
                                case 2:
                                    int amount = 50;
                                    if (Roll("metals-size", 3) == 0)
                                    {
                                        amount = Roll("metals-value", 10) - (byte)World.Globals.Difficulty + 2 < 5 ? 25 : 100;
                                    }

                                    if (World.Globals.Year > 1000)
                                    {
                                        amount *= 2;
                                    }

                                    World.Civilizations[actor].Gold = unchecked(World.Civilizations[actor].Gold + amount);
                                    Notice(HutNoticeKind.Metals, amount);
                                    if (World.Multiplayer.LocalHuman == actor)
                                    {
                                        Present(parent.Effects.RefreshStatus);
                                    }

                                    return Complete();
                                case 3:
                                    if (near < 4 || World.Civilizations[actor].CityCount == 0 && World.Globals.Turn < 50)
                                    {
                                        return Redirect(1);
                                    }

                                    if (!World.Globals.HumanPlayers.Contains(actor) && World.Globals.PowerRank[actor] < World.Globals.PowerRank[World.Globals.WorstHumanRank]
                                        && Roll("barbarian-redirect", 8) < (byte)World.Globals.Difficulty)
                                    {
                                        return Redirect(0);
                                    }

                                    if (World.Globals.BarbarianActivity < 3 && (World.Globals.Turn < 30 || World.Globals.Turn < 50 && Roll("early-barbarians", 2) == 0))
                                    {
                                        near = CityQueries.Nearest(World, point, actor).Distance;
                                        if (World.Civilizations[actor].ContinentCities[World.Map.TileAt(point).Region] != 0 && near < 24)
                                        { Notice(HutNoticeKind.Nothing); return Complete(); }
                                    }
                                    single = World.Globals.Turn < 50 || World.Globals.Turn < 75 && Roll("single-barbarian", 2) == 0;
                                    Notice(HutNoticeKind.Barbarians);
                                    phase = HutPhase.Barbarian;
                                    break;
                                case 4:
                                    if (World.Globals.Turn == 0 || CivilizationKnowledge.KnowsAdvance(World.Civilizations, actor, AdvanceIds.Invention))
                                    {
                                        return Redirect(2);
                                    }

                                    int advance = Roll("scroll-start", 100, redirect), attempts = 0;
                                    for (; attempts < 999; ++attempts)
                                    {
                                        if (Research.Available(World, parent.Rules, actor, advance))
                                        {
                                            break;
                                        }

                                        advance = (advance + 1) % 100;
                                    }
                                    if (attempts == 999)
                                    {
                                        return Redirect(0);
                                    }

                                    Notice(HutNoticeKind.Scrolls, advance: advance);
                                    grant = parent.Grants.Begin(actor, advance, actor, false, call + "/scroll");
                                    phase = HutPhase.Scroll;
                                    break;
                                case 5:
                                    if (parent.Known(AdvanceIds.Explosives))
                                    {
                                        return Redirect(2);
                                    }

                                    if (parent.UnsupportedSettlers(actor) > (World.Civilizations[actor].CityCount >> 3))
                                    {
                                        return Redirect(4);
                                    }

                                    Notice(HutNoticeKind.Nomads);
                                    unit = parent.Units.Begin(new(UnitTypeIds.Settlers), new((byte)actor), point, call + "/nomad");
                                    phase = HutPhase.Nomad;
                                    break;
                                default:
                                    throw new InvalidOperationException("Unknown hut outcome");
                            }
                            break;
                        case HutPhase.City:
                            var contact = city!.Resume(reply);
                            reply = null;
                            if (!city.Completed)
                            {
                                return Pending = Contact(contact);
                            }

                            presentationFailures.AddRange(city.PresentationFailures);
                            var created = city.Result;
                            city.Dispose();
                            city = null;
                            parent.CityAwards(created, call);
                            if (movement.LocalHuman)
                            {
                                RedrawArea();
                                if (created is { } visit)
                                {
                                    window = new(actor, new(visit, World.Entities.Cities.At(visit).Token), World.Entities.Cities.At(visit).Name);
                                    phase = HutPhase.Window;
                                    return Pending = window;
                                }
                            }
                            return Complete();
                        case HutPhase.Window:
                            window = null;
                            return Complete();
                        case HutPhase.Mercenary:
                        case HutPhase.Nomad:
                            var rewardContact = unit!.Resume(reply);
                            reply = null;
                            if (!unit.Completed)
                            {
                                return Pending = Contact(rewardContact);
                            }

                            presentationFailures.AddRange(unit.PresentationFailures);
                            var reward = unit.Result;
                            unit.Dispose();
                            unit = null;
                            if (phase == HutPhase.Nomad)
                            {
                                if (reward is { } nomad)
                                {
                                    World.Entities.Units.At(nomad).Home = null;
                                }

                                if (movement.LocalHuman)
                                {
                                    RedrawArea();
                                }
                            }
                            else if (!movement.LocalHuman && World.Multiplayer.LocalHuman != actor)
                            {
                                if (reward is { } unsupported)
                                {
                                    World.Entities.Units.At(unsupported).Home = null;
                                }
                            }
                            else
                            {
                                RedrawArea();
                            }

                            return Complete();
                        case HutPhase.Scroll:
                            var decision = grant!.Resume(reply?.Selected);
                            reply = null;
                            if (decision is not null)
                            {
                                return Pending = new HutDecision.Grant(decision);
                            }

                            if (!grant.Completed)
                            {
                                return null;
                            }

                            presentationFailures.AddRange(grant.PresentationFailures);
                            grant.Dispose();
                            grant = null;
                            return Complete();
                        case HutPhase.Barbarian:
                            return Barbarians(reply);
                        default:
                            throw new InvalidOperationException("Unknown hut phase");
                    }
                }
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private void RedrawArea()
        {
            Present(() => parent.Effects.RedrawNeighbors(point));
            World.NetworkMovement?.DrawArea(point);
        }

        private HutDecision? Barbarians(ResearchReply? reply)
        {
            while (step < 8)
            {
                if (unit is null)
                {
                    int direction = (World.Globals.Turn + step) % 8;
                    if (direction < 0)
                    {
                        throw new InvalidOperationException("Hut barbarian direction requires valid neighborhood backing");
                    }

                    target = MapNeighborhoods.Offset(World.Map.Geometry, point, MapNeighborhoods.Directions[direction], World.Globals.Rules.FlatWorld);
                    if (World.Map.Geometry.InBounds(target) && World.Map.UnitOwner(target) is null && World.Map.CityOwner(target) is null && !World.Map.TileAt(target).Ocean)
                    {
                        unit = parent.Units.Begin(new((byte)parent.BarbarianType(target)), new(0), target, call + "/barbarian/" + step);
                    }
                }
                if (unit is not null)
                {
                    var contact = unit.Resume(reply);
                    reply = null;
                    if (!unit.Completed)
                    {
                        return Pending = Contact(contact);
                    }

                    presentationFailures.AddRange(unit.PresentationFailures);
                    var barbarian = unit.Result;
                    unit.Dispose();
                    unit = null;
                    if (barbarian is { } spawned)
                    {
                        World.Entities.Units.At(spawned).Visibility = World.Entities.Units.At(spawned).Visibility.Union(World.Map.TileAt(point).RevealedTo);
                        Present(() => parent.Effects.Redraw(target));
                        World.NetworkMovement?.DrawSquare(target);
                    }
                    if (single)
                    {
                        return Complete();
                    }
                }
                step += Arithmetic.ClampAB(4 - World.Civilizations[actor].CityCount, 1, 4);
            }
            return Complete();
        }
        private void DisposeChildren() { city?.Dispose(); unit?.Dispose(); grant?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
