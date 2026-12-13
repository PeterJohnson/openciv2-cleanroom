using System.Runtime.CompilerServices;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;

namespace OpenCiv2.Session;

public sealed record CaravanDisplay(int Unit, string Origin, string Destination, string Cargo, bool? Demanded)
{
    private static readonly ConditionalWeakTable<InteractionSpec, CaravanDisplay> displays = new();
    public static CaravanDisplay? Read(InteractionSpec? spec) => spec is not null && displays.TryGetValue(spec, out var value) ? value : null;
    internal static void Bind(OperationContext context, InteractionSpec spec, CaravanMenu request)
    {
        var entities = context.World.Entities;
        ref readonly var unit = ref entities.Units.At(request.Unit.Slot);
        if (unit.Token != request.Unit.Token || unit.Owner.Value != request.Actor)
        {
            return;
        }

        string origin = "No home city";
        if (unit.Home is { } home && home.Value < entities.Cities.Storage.Length)
        {
            ref readonly var city = ref entities.Cities.At(home);
            if (city.Token.Occupied && city.Owner == unit.Owner)
            {
                origin = city.Name;
            }
        }
        displays.Add(spec, new(unit.Type.Value, origin, request.CityName, request.CargoName, request.Demanded));
    }
}
