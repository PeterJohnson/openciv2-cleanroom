using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

/// <summary>U01 §9 and C01. The operation yields while a result is pending. A negative slot
/// is a completed creation failure. The network session owns all messages and deadlines.</summary>
public interface INetworkEntities
{
    int? CreateCity(MapPoint position, int civilization);
    int? CreateUnit(UnitType type, CivilizationSlot owner, MapPoint position);
    bool Detach(UnitSlot unit);
    bool Attach(UnitSlot unit, MapPoint position);
    bool Bottom(UnitSlot unit);
    int? Gather(UnitSlot unit, bool lift);
    bool Lift(UnitSlot unit);
    bool Relocate(UnitSlot unit, MapPoint position);
    int? NewCivilization(int civilization);
    int? CheckCivilization(int civilization, int killer);
    bool Retire(int civilization);
    bool EraseCargo(UnitSlot unit);
    bool Destroy(UnitSlot unit);
    int? AcquireWonder(int owner, CitySlot city, int wonder, int cost, int improvement);
    bool DeleteUnit(UnitSlot unit);
    bool DeleteCity(CitySlot city);
}
