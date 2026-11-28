using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>Retained desktop inputs and pending presentation actions, without controls or devices.</summary>
public sealed record SinglePlayerDesktopState(MapPoint Cursor, CityTarget? SelectedCity, CityTarget? PendingCity,
    UnitSlot? ParadropUnit, int? PendingShip, bool SuppressWonders, UnitTarget? SelectedUnit, bool CityOpen, bool CityDirty);
