namespace OpenCiv2.App;

/// <summary>P10 cosmetic playback, independent of commands, saves and random streams.</summary>
public interface IDesktopMusic
{
    bool Enabled { get; }
    string Status { get; }
    IReadOnlyList<(int Number, string Title)> Tracks { get; }
    int SelectedTrack { get; }
    int? ScenarioTrack { get; }
    void SelectTrack(int track);
    void SetEnabled(bool enabled);
    void Next();
    /// <summary>Only the currently displayed, authorized game view activates playback.</summary>
    void Refresh(bool active);
}
