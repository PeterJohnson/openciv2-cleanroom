using OpenCiv2.Core.City;
using OpenCiv2.Core.Units;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    // OC2ONE16/OC2OWN19: actual C09 parent at the required production city window.
    // Parent/child city, owners, center and call scopes derive from the arrival.
    private static void WriteCaptureWindow(ByteWriter output, CityCaptureState saved)
    {
        output.I32(saved.Number);
        Flag(output, saved.RetainedEvents);
        Write(output, saved.Name);
        Flag(output, saved.Restored);
        output.I32(saved.Plunder);
        Write(output, saved.Replacement);
        Write(output, saved.PresentationFailures);
        Write(output, saved.Production!.Window!.City);
        Write(output, saved.Production.Window.Name);
    }
    private static CityCaptureState ReadCaptureWindow(ref ByteReader input, MovementStep step, string call)
    {
        Require(step.City is not null && step.DestinationOwner is not null, "capture arrival has no city or previous owner");
        int number = input.I32();
        bool retained = Flag(ref input);
        string name = Required(ReadString(ref input));
        bool restored = Flag(ref input);
        int plunder = input.I32();
        var replacement = ReadNullableCitySlot(ref input);
        var errors = Required(ReadOwnedListString(ref input));
        var window = new CaptureCityVisit(ReadCityTarget(ref input), step.Owner, Required(ReadString(ref input)));
        return new(step.City!.Value, step.Owner, 0, number, call, false, retained, CityCapturePhase.Production,
            step.DestinationOwner!.Value, step.To, name, restored, step.City, plunder, replacement, errors)
        {
            Production = new(step.City.Value, step.Owner, step.DestinationOwner.Value, step.To, call + "/production",
                CaptureProductionPhase.Window, Window: window)
        };
    }
}
