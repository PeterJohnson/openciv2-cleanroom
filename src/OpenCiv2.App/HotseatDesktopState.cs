using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Owned desktop continuation. Resources and tasks belong to the enclosing
/// save transaction; the view and countdown remain private until authentication.</summary>
public sealed record HotseatDesktopState(NativeHotseatOwnerState Engine, SinglePlayerDesktopState View, TurnTimerState Timer);
