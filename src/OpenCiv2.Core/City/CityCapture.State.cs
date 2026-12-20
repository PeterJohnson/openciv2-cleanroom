using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.City;

public enum CityCapturePhase { Initial, Schism, Palace, Population, Event, Technology, Production, Lifecycle, Partisans, Completed }
/// <summary>C09: captured parent operands and exactly one actual pending child. Live gameplay belongs to Resume.</summary>
public sealed record CityCaptureState(CitySlot City, int NewOwner, int Mode, int Number, string Call,
    bool Incited, bool RetainedEvents, CityCapturePhase Phase, int OldOwner, MapPoint Center, string Name, bool Restored,
    CitySlot? RemainingCity, int Plunder, CitySlot? Replacement, OwnedList<string> PresentationFailures)
{
    public CivilWarState? Schism { get; init; }
    public PalaceEscapeChoice? Palace { get; init; }
    public CapturePopulationState? Population { get; init; }
    public ScenarioTriggerState? Event { get; init; }
    public CapturedTechnologyState? Technology { get; init; }
    public CaptureProductionState? Production { get; init; }
    public CivilizationEliminationState? Check { get; init; }
    public CapturePartisansState? Partisans { get; init; }
}

public sealed partial class CityCapture
{
    public Operation Restore(CityCaptureState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        if (saved.RetainedEvents != (retainedEvents is not null))
        { throw new ArgumentException("Capture event services changed"); }
        return Operation.Restore(this, saved, restoreCreation);
    }
    public static void ValidateState(CityCaptureState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        bool untouched = saved.Phase == CityCapturePhase.Initial || saved.NewOwner < 0;
        if (saved.City.Value >= EntityLimits.Cities || saved.NewOwner >= EntityLimits.Civilizations || saved.NewOwner < 0 && !saved.Incited
            || saved.OldOwner is < 0 or >= EntityLimits.Civilizations || string.IsNullOrEmpty(saved.Call) || saved.Name is null
            || !Enum.IsDefined(saved.Phase) || saved.NewOwner < 0 && saved.Phase is not (CityCapturePhase.Initial or CityCapturePhase.Completed)
            || saved.RemainingCity is { } remaining && remaining != saved.City
            || saved.RemainingCity is null && saved.Phase is not (CityCapturePhase.Technology or CityCapturePhase.Lifecycle or CityCapturePhase.Completed)
            || saved.Replacement is { } replacement && (replacement == saved.City || replacement.Value >= EntityLimits.Cities)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || untouched && (saved.OldOwner != 0 || saved.Center != default || saved.Name != "" || saved.Restored
                || saved.RemainingCity != saved.City || saved.Plunder != 0 || saved.Replacement is not null || saved.PresentationFailures.Count != 0)
            || (saved.Phase == CityCapturePhase.Schism) != (saved.Schism is not null)
            || (saved.Phase == CityCapturePhase.Palace) != (saved.Palace is not null)
            || (saved.Phase == CityCapturePhase.Population) != (saved.Population is not null)
            || (saved.Phase == CityCapturePhase.Event) != (saved.Event is not null)
            || (saved.Phase == CityCapturePhase.Technology) != (saved.Technology is not null)
            || (saved.Phase == CityCapturePhase.Production) != (saved.Production is not null)
            || (saved.Phase == CityCapturePhase.Lifecycle) != (saved.Check is not null)
            || (saved.Phase == CityCapturePhase.Partisans) != (saved.Partisans is not null))
        { throw new ArgumentException("Invalid city capture checkpoint"); }
        if (saved.Schism is { } schism)
        {
            CivilWar.ValidateState(schism);
            if (schism.Parent != saved.OldOwner || schism.Call != saved.Call + "/schism"
                || schism.Phase is CivilWarPhase.Initial or CivilWarPhase.Completed || saved.Replacement is not null || saved.Plunder != 0)
            { throw new ArgumentException("Capture civil-war child disagrees"); }
        }
        if (saved.Palace is { } palace && (palace.Owner != saved.OldOwner || palace.Destination.Value is 0 or >= EntityLimits.Cities
            || palace.Destination == saved.City || palace.CityName is null || palace.Adjective is null || palace.Cost != 1000
            || saved.Number != 1000 || saved.Replacement is not null))
        { throw new ArgumentException("Capture Palace choice disagrees"); }
        if (saved.Population is { } population)
        {
            CapturePopulationLoss.ValidateState(population);
            if (population.City != saved.City || population.NewOwner != saved.NewOwner || population.OldOwner != saved.OldOwner
                || population.Center != saved.Center || population.Call != saved.Call + "/population" || population.Phase != CapturePopulationPhase.Deletion)
            { throw new ArgumentException("Capture population child disagrees"); }
        }
        if (saved.Event is { } trigger)
        {
            ScenarioTriggers.ValidateState(trigger);
            if (!saved.RetainedEvents || trigger.Trigger != EventTrigger.CityTaken || trigger.Value != 0 || trigger.Who != saved.NewOwner
                || trigger.Whom != saved.OldOwner || trigger.City != saved.RemainingCity || trigger.Call != saved.Call + "/city-taken"
                || trigger.Result is not null || trigger.Dispatch is null)
            { throw new ArgumentException("Capture event child disagrees"); }
        }
        if (saved.Technology is { } technology)
        {
            CapturedTechnology.ValidateState(technology);
            if (technology.Civilization != saved.NewOwner || technology.Victim != saved.OldOwner || technology.Call != saved.Call + "/technology"
                || technology.Phase is CapturedTechnologyPhase.Initial or CapturedTechnologyPhase.Completed)
            { throw new ArgumentException("Capture technology child disagrees"); }
        }
        if (saved.Production is { } production)
        {
            CaptureProduction.ValidateState(production);
            if (production.City != saved.RemainingCity || production.NewOwner != saved.NewOwner || production.OldOwner != saved.OldOwner
                || production.Center != saved.Center || production.Call != saved.Call + "/production"
                || production.Phase is CaptureProductionPhase.Initial or CaptureProductionPhase.Completed)
            { throw new ArgumentException("Capture production child disagrees"); }
        }
        if (saved.Check is { } check)
        {
            CivilizationElimination.ValidateState(check);
            if (check.Result is not null || check.Frames[0] is not EliminationCheckFrame root || root.Civilization != saved.OldOwner
                || root.Killer != saved.NewOwner || root.Call != saved.Call + "/check")
            { throw new ArgumentException("Capture elimination child disagrees"); }
        }
        if (saved.Partisans is { } partisans)
        {
            CapturePartisans.ValidateState(partisans);
            if (partisans.City != saved.RemainingCity || partisans.NewOwner != saved.NewOwner || partisans.OldOwner != saved.OldOwner
                || partisans.Center != saved.Center || partisans.Mode != saved.Mode || partisans.OriginalName != saved.Name
                || partisans.Call != saved.Call + "/partisans" || partisans.Phase != CapturePartisansPhase.Creation || saved.Restored)
            { throw new ArgumentException("Capture partisan child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && palaceReply == null && publishing == null && declaration == null && city.Value < EntityLimits.Cities
            && newOwner < EntityLimits.Civilizations && (newOwner >= 0 || incited) && oldOwner is >= 0 and < EntityLimits.Civilizations
            && (schism?.CanCapture ?? true) && (population?.CanCapture ?? true) && (trigger?.CanCapture ?? true)
            && (technology?.CanCapture ?? true) && (production?.CanCapture ?? true) && (check?.CanCapture ?? true) && (partisans?.CanCapture ?? true);
        private static CityCapturePhase CapturedPhase(Stage stage) => stage switch
        {
            Stage.Initial => CityCapturePhase.Initial,
            Stage.Schism => CityCapturePhase.Schism,
            Stage.Palace => CityCapturePhase.Palace,
            Stage.Population => CityCapturePhase.Population,
            Stage.Event => CityCapturePhase.Event,
            Stage.Technology => CityCapturePhase.Technology,
            Stage.Production => CityCapturePhase.Production,
            Stage.Lifecycle => CityCapturePhase.Lifecycle,
            Stage.Partisans => CityCapturePhase.Partisans,
            Stage.Completed => CityCapturePhase.Completed,
            _ => throw new InvalidOperationException("Capture is inside an accepted step")
        };
        private static Stage RestoredStage(CityCapturePhase phase) => phase switch
        {
            CityCapturePhase.Initial => Stage.Initial,
            CityCapturePhase.Schism => Stage.Schism,
            CityCapturePhase.Palace => Stage.Palace,
            CityCapturePhase.Population => Stage.Population,
            CityCapturePhase.Event => Stage.Event,
            CityCapturePhase.Technology => Stage.Technology,
            CityCapturePhase.Production => Stage.Production,
            CityCapturePhase.Lifecycle => Stage.Lifecycle,
            CityCapturePhase.Partisans => Stage.Partisans,
            CityCapturePhase.Completed => Stage.Completed,
            _ => throw new ArgumentException("Unknown capture checkpoint phase")
        };
        public CityCaptureState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("City capture has no checkpoint boundary");
            }

            var saved = new CityCaptureState(city, newOwner, mode, Number, call, incited, parent.retainedEvents is not null, CapturedPhase(stage),
                oldOwner, center, Name, Restored, RemainingCity, plunder, replacement, new(failures.Select(error => error.Message)))
            {
                Schism = schism?.Capture(),
                Palace = palace,
                Population = population?.Capture(),
                Event = trigger?.Capture(),
                Technology = technology?.Capture(),
                Production = production?.Capture(),
                Check = check?.Capture(),
                Partisans = partisans?.Capture()
            };
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CityCapture parent, CityCaptureState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var operation = new Operation(parent, saved.City, saved.NewOwner, saved.Mode, saved.Number, saved.Call, saved.Incited)
            {
                stage = RestoredStage(saved.Phase),
                oldOwner = saved.OldOwner,
                center = saved.Center,
                Name = saved.Name,
                Restored = saved.Restored,
                RemainingCity = saved.RemainingCity,
                plunder = saved.Plunder,
                replacement = saved.Replacement,
                palace = saved.Palace
            };
            try
            {
                if (saved.Schism is { } schism)
                { operation.schism = parent.Services.CivilWar.Restore(schism, restoreCreation); operation.Pending = SchismDecision(operation.schism.Pending); }
                if (saved.Palace is { } palace)
                {
                    operation.Pending = new CityCaptureDecision.Palace(palace);
                }

                if (saved.Population is { } population)
                { operation.population = parent.Services.Population.Restore(population, restoreCreation); operation.Pending = LifecycleDecision(operation.population.Pending); }
                if (saved.Event is { } trigger)
                { operation.trigger = parent.retainedEvents!.Restore(trigger); operation.Pending = LifecycleDecision(operation.trigger.Pending); }
                if (saved.Technology is { } technology)
                { operation.technology = parent.Services.Technology.Restore(technology); operation.Pending = TechnologyDecision(operation.technology.Pending); }
                if (saved.Production is { } production)
                { operation.production = parent.Services.Production.Restore(production, restoreCreation); operation.Pending = ProductionDecision(operation.production.Pending); }
                if (saved.Check is { } check)
                { operation.check = parent.Services.Lifecycle.Restore(check, parent.Services.Incidents, restoreCreation: restoreCreation); operation.Pending = LifecycleDecision(operation.check.Pending); }
                if (saved.Partisans is { } partisans)
                { operation.partisans = parent.Services.Partisans.Restore(partisans); operation.Pending = operation.partisans.Pending is { } contact ? LifecycleDecision(new LifecycleContact(contact)) : null; }
                operation.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return operation;
            }
            catch { operation.Dispose(); throw; }
        }
    }
}
