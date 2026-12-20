using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

/// <summary>U01 §9 and C01. The operation yields while a result is pending. A negative slot
/// is a completed creation failure. The network session owns all messages and deadlines.</summary>
public interface INetworkEntities
{
    int? CreateCity(MapPoint position, int civilization);
    int? CreateUnit(UnitType type, CivilizationSlot owner, MapPoint position);
    bool Lift(UnitSlot unit);
    bool Relocate(UnitSlot unit, MapPoint position);
    bool DeleteUnit(UnitSlot unit);
    bool DeleteCity(CitySlot city);
}
