using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.City;

public sealed partial class CityCapture
{
    public sealed partial class Operation : IDisposable
    {
        private enum Stage
        {
            Initial, Force, Schism, Loot, Palace, Reset, Population, Takeover, Event, Announcement, Technology,
            BeginProduction, Production, BeginCheck, Lifecycle, Partisans, Finish, Completed
        }
        private readonly CityCapture parent;
        private readonly CitySlot city;
        private readonly int newOwner, mode;
        private readonly string call;
        private readonly bool incited;
        private Stage stage;
        private int oldOwner, plunder;
        private MapPoint center;
        private CitySlot? replacement;
        private PalaceEscapeChoice? palace;
        private Func<int?>? palaceReply;
        private Func<bool>? publishing;
        private IEnumerator<bool>? declaration;
        private CivilWar.Operation? schism;
        private CapturePopulationLoss.Operation? population;
        private ScenarioTriggers.Operation? trigger;
        private CapturedTechnology.Operation? technology;
        private CaptureProduction.Operation? production;
        private CivilizationElimination.Operation? check;
        private CapturePartisans.Operation? partisans;
        private bool faulted, disposed, advancing;
        internal int Number;
        internal string Name = string.Empty;
        internal bool Restored;
        public CitySlot? RemainingCity { get; internal set; }
        private readonly List<Exception> failures = [];
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        public bool Completed => stage == Stage.Completed;
        public CityCaptureDecision? Pending { get; private set; }
        internal Operation(CityCapture parent, CitySlot city, int newOwner, int mode, int number, string call, bool incited = false)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.city = city;
            this.newOwner = newOwner;
            this.mode = mode;
            this.call = call;
            this.incited = incited;
            Number = number;
            RemainingCity = city;
        }
        /// <summary>Null without completion means bounded nested work. A reply is consumed by one pending decision.</summary>
        public CityCaptureDecision? Resume(ResearchReply? response = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing city capture cannot resume"); }
            if (Completed)
            {
                return null;
            }

            if (Pending is not null && response is null)
            {
                return Pending;
            }

            response = Pending is null ? null : response;
            Pending = null;
            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                while (true)
                {
                    switch (stage)
                    {
                        case Stage.Initial:
                            if (incited)
                            {
                                if (publishing == null)
                                {
                                    var previous = unchecked((sbyte)parent.City(city).Owner.Value);
                                    var position = parent.City(city).Position;
                                    if (newOwner < 0)
                                    { stage = Stage.Completed; return null; }
                                    oldOwner = previous;
                                    center = position;
                                    publishing = parent.BeginIncitement(newOwner, center);
                                }
                                if (publishing?.Invoke() == false)
                                { return null; }
                                publishing = null;
                                parent.FinishIncitement(this, city, newOwner, oldOwner, center);
                            }
                            // C09 samples owner and coordinates again after the wrapper.
                            oldOwner = unchecked((sbyte)parent.City(city).Owner.Value);
                            center = parent.City(city).Position;
                            if (mode < 2)
                            { declaration = parent.Services.War.ForceSteps(newOwner, oldOwner).GetEnumerator(); }
                            stage = Stage.Force;
                            break;
                        case Stage.Force:
                            if (declaration?.MoveNext() == true)
                            { return null; }
                            declaration?.Dispose();
                            declaration = null;
                            if (parent.Prefix(this, city, newOwner, oldOwner))
                            { schism = parent.Services.CivilWar.Begin(oldOwner, call + "/schism"); stage = Stage.Schism; }
                            else
                            {
                                stage = Stage.Loot;
                            }

                            break;
                        case Stage.Schism:
                            schism!.AdvanceDecision(answer: response);
                            response = null;
                            if (schism.Result is null)
                            { return Hold(SchismDecision(schism.Pending)); }
                            failures.AddRange(schism.PresentationFailures);
                            if (schism.Result == 0)
                            {
                                replacement = parent.Replacement(city, oldOwner);
                            }

                            schism.Dispose();
                            schism = null;
                            stage = Stage.Loot;
                            break;
                        case Stage.Loot:
                            plunder = CityCaptureQueries.TreasuryShare(parent.World, city);
                            if (parent.Facility(city, BuildingIds.Palace))
                            {
                                palace = parent.PreparePalace(this, city, oldOwner, center, replacement, out var best, out int decision);
                                if (palace is not null)
                                {
                                    stage = Stage.Palace;
                                    if (parent.Local == oldOwner)
                                    { return Hold(new CityCaptureDecision.Palace(palace)); }
                                    palaceReply = parent.World.NetworkDecisions!.AskPalace(Name, palace);
                                    break;
                                }
                                parent.FinishPalace(this, newOwner, oldOwner, best, replacement, decision);
                            }
                            stage = Stage.Reset;
                            break;
                        case Stage.Palace:
                            int payment;
                            if (palaceReply != null)
                            {
                                // C09: an actual reply only ends polling. Only timeout can buy a remote Palace.
                                if (palaceReply() is not { } answer)
                                { return null; }
                                payment = answer == -1 && parent.WouldMovePalace(oldOwner) ? 1 : 0;
                                palaceReply = null;
                            }
                            else
                            { payment = response!.Value.Selected; }
                            parent.FinishPalace(this, newOwner, oldOwner, palace!.Destination, replacement, payment);
                            response = null;
                            palace = null;
                            stage = Stage.Reset;
                            break;
                        case Stage.Reset:
                            plunder = parent.CompleteLoot(this, city, newOwner, oldOwner, mode, plunder, call);
                            if (parent.ReducePopulation(this, city, mode))
                            { population = parent.Services.Population.Begin(city, newOwner, oldOwner, center, call + "/population"); stage = Stage.Population; }
                            else
                            {
                                stage = Stage.Takeover;
                            }

                            break;
                        case Stage.Population:
                            var loss = population!.ResumeDecision(response);
                            response = null;
                            if (loss is not null || !population.Completed)
                            {
                                return Hold(LifecycleDecision(loss));
                            }

                            RemainingCity = population.RemainingCity;
                            population.Dispose();
                            population = null;
                            stage = Stage.Takeover;
                            break;
                        case Stage.Takeover:
                            if (RemainingCity is { } surviving)
                            {
                                publishing ??= parent.BeginTakeover(newOwner, center);
                                if (publishing?.Invoke() == false)
                                { return null; }
                                publishing = null;
                                parent.FinishTakeover(surviving, newOwner, oldOwner);
                                if (parent.World.Events.Loaded)
                                {
                                    if (parent.retainedEvents is null)
                                    {
                                        parent.DispatchTaken(surviving, newOwner, oldOwner);
                                    }
                                    else
                                    { trigger = parent.retainedEvents.BeginTaken(surviving, newOwner, oldOwner, call + "/city-taken"); stage = Stage.Event; break; }
                                }
                            }
                            stage = Stage.Announcement;
                            break;
                        case Stage.Event:
                            var action = trigger!.Resume(response);
                            response = null;
                            if (trigger.Result is null)
                            {
                                return Hold(LifecycleDecision(action));
                            }

                            failures.AddRange(trigger.PresentationFailures);
                            trigger.Dispose();
                            trigger = null;
                            stage = Stage.Announcement;
                            break;
                        case Stage.Announcement:
                            if (publishing == null)
                            {
                                parent.PrepareAnnouncement(newOwner, oldOwner, center);
                                publishing = parent.World.NetworkDecisions?.CaptureStatus();
                            }
                            if (publishing?.Invoke() == false)
                            { return null; }
                            publishing = null;
                            parent.Announce(this, newOwner, oldOwner, center, plunder);
                            if (parent.ConquestTechnology)
                            { technology = parent.Services.Technology.Begin(newOwner, oldOwner, call + "/technology"); stage = Stage.Technology; }
                            else
                            {
                                stage = Stage.BeginProduction;
                            }

                            break;
                        case Stage.Technology:
                            var research = technology!.Resume(response);
                            response = null;
                            if (research is not null || !technology.Finished)
                            {
                                return Hold(TechnologyDecision(research));
                            }

                            technology.Dispose();
                            technology = null;
                            stage = Stage.BeginProduction;
                            break;
                        case Stage.BeginProduction:
                            if (RemainingCity is { } kept)
                            { production = parent.Services.Production.Begin(kept, newOwner, oldOwner, center, call + "/production"); stage = Stage.Production; }
                            else
                            {
                                stage = Stage.BeginCheck;
                            }

                            break;
                        case Stage.Production:
                            var repaired = production!.ResumeDecision(response);
                            response = null;
                            if (repaired is not null || !production.Completed)
                            {
                                return Hold(ProductionDecision(repaired));
                            }

                            production.Dispose();
                            production = null;
                            stage = Stage.BeginCheck;
                            break;
                        case Stage.BeginCheck:
                            check = parent.Services.Lifecycle.Begin(oldOwner, newOwner, call + "/check", parent.Services.Incidents);
                            stage = Stage.Lifecycle;
                            break;
                        case Stage.Lifecycle:
                            var incident = check!.ResumeDecision(response);
                            response = null;
                            if (incident is not null || check.Result is null)
                            {
                                return Hold(LifecycleDecision(incident));
                            }

                            bool spawn = check.Result == 0 && parent.SpawnPartisans(this, oldOwner);
                            check.Dispose();
                            check = null;
                            if (spawn)
                            { partisans = parent.Services.Partisans.Begin(RemainingCity!.Value, newOwner, oldOwner, center, mode, Name, call + "/partisans"); stage = Stage.Partisans; }
                            else
                            {
                                stage = Stage.Finish;
                            }

                            break;
                        case Stage.Partisans:
                            var contact = partisans!.Resume(response);
                            response = null;
                            if (partisans.Result is null)
                            {
                                return Hold(contact is null ? null : LifecycleDecision(new LifecycleContact(contact)));
                            }

                            failures.AddRange(partisans.PresentationFailures);
                            partisans.Dispose();
                            partisans = null;
                            stage = Stage.Finish;
                            break;
                        case Stage.Finish:
                            if (publishing == null)
                            {
                                parent.Finish(this, newOwner, oldOwner);
                                publishing = parent.World.NetworkDecisions?.CaptureStatus();
                            }
                            if (publishing?.Invoke() == false)
                            { return null; }
                            publishing = null;
                            stage = Stage.Completed;
                            return null;
                        default:
                            throw new InvalidOperationException("Invalid capture execution stage");
                    }
                }
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private CityCaptureDecision? Hold(CityCaptureDecision? decision) => Pending = decision;
        private static CityCaptureDecision? LifecycleDecision(LifecycleDecision? decision) => decision is null ? null : new CityCaptureDecision.Lifecycle(decision);
        private static CityCaptureDecision? SchismDecision(LifecycleDecision? decision) => decision is ResearchGrantDecision grant
            ? new CityCaptureDecision.Grant(grant) : LifecycleDecision(decision);
        private static CityCaptureDecision? TechnologyDecision(CapturedTechnologyDecision? decision) => decision switch
        {
            CapturedTechnologyChoice choice => new CityCaptureDecision.Technology(choice),
            CapturedTechnologyDecision.Goal goal => new CityCaptureDecision.Goal(goal.Decision),
            CapturedTechnologyDecision.Grant grant => new CityCaptureDecision.Grant(grant.Decision),
            _ => null
        };
        private static CityCaptureDecision? ProductionDecision(CaptureProductionDecision? decision) => decision switch
        {
            CaptureProductionDecision.Lifecycle incident => LifecycleDecision(incident.Decision),
            CaptureProductionDecision.Window window => new CityCaptureDecision.Window(window.Request),
            _ => null
        };
        private void DisposeChildren()
        { declaration?.Dispose(); schism?.Dispose(); population?.Dispose(); trigger?.Dispose(); technology?.Dispose(); production?.Dispose(); check?.Dispose(); partisans?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
