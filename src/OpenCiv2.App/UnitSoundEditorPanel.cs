using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.IO;

namespace OpenCiv2.App;

/// <summary>S04 independent sound child. Picking and previewing never publish a file;
/// only an explicit replacement uses the revision captured by the open child.</summary>
internal sealed class UnitSoundEditorPanel : StackPanel
{
    private readonly IUnitSoundEditor port;
    private readonly IFileTransfer transfer;
    private readonly IPresentationMedia media;
    private readonly Action changed, closed;
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap }, feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel draft = new() { Spacing = 8 };
    private readonly Button[] previews = new Button[6], picks = new Button[6];
    private UnitSoundInspection? inspection;
    private StoredDocument? selected;
    private PcmAudio? selectedAudio;
    private UnitSoundSlot selectedSlot;
    private CancellationTokenSource? picking, playback;
    private int generation;
    internal Dictionary<string, Control> Controls { get; } = [];
    internal bool Open => IsVisible;
    internal bool Busy => picking is not null || playback is not null;
    internal UnitSoundEditorPanel(IUnitSoundEditor port, IFileTransfer transfer, IPresentationMedia media, Action changed, Action closed)
    {
        this.port = port;
        this.transfer = transfer;
        this.media = media;
        this.changed = changed;
        this.closed = closed;
        Spacing = 8;
        IsVisible = false;
        Register("state", state);
        Register("feedback", feedback);
        Register("draft", draft);
        Children.Add(state);
        foreach (UnitSoundSlot slot in Enum.GetValues<UnitSoundSlot>())
        {
            string id = slot.ToString().ToLowerInvariant();
            previews[(int)slot] = Button(id + "-preview", "Preview " + id, () => Preview(slot));
            picks[(int)slot] = Button(id + "-choose", "Choose " + id + " WAV…", () => Choose(slot));
            Children.Add(new WrapPanel { Children = { previews[(int)slot], picks[(int)slot] } });
        }
        draft.Children.Add(Button("selected-preview", "Preview selected WAV", PreviewSelected));
        draft.Children.Add(Button("replace", "Replace this sound now", () => { Replace(); return Task.CompletedTask; }));
        draft.Children.Add(Button("discard", "Discard selected WAV", () => { ClearSelection(); Refresh(); return Task.CompletedTask; }));
        Children.Add(draft);
        Children.Add(Button("stop", "Stop preview", () => { playback?.Cancel(); return Task.CompletedTask; }));
        Children.Add(Button("close", "Close sounds", () => { Close(); return Task.CompletedTask; }));
        Children.Add(feedback);
        DetachedFromVisualTree += (_, _) => { Reset(); inspection = null; IsVisible = false; };
    }
    private void Register(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.rule-unit.sounds." + id); }
    private Button Button(string id, string caption, Func<Task> action)
    {
        var button = new Button { Content = caption, Margin = new(0, 0, 8, 4) };
        Register(id, button);
        button.Click += async (_, _) => await action();
        return button;
    }
    internal void Load(int row)
    {
        Reset();
        inspection = port.Inspect(row);
        IsVisible = inspection is not null;
        feedback.Text = "";
        Refresh();
    }
    private void ClearSelection() { selected = null; selectedAudio = null; }
    private void Reset()
    { ++generation; picking?.Cancel(); playback?.Cancel(); picking = playback = null; ClearSelection(); }
    internal void Close()
    { Reset(); inspection = null; IsVisible = false; closed(); }
    private void Refresh()
    {
        for (int i = 0; i < 6; ++i)
        {
            bool available = inspection?.Choices[(UnitSoundSlot)i] is not null && !Busy;
            picks[i].IsEnabled = available;
            previews[i].IsEnabled = available && port is IUnitSoundPreviewSource;
        }
        draft.IsVisible = selected is not null;
        draft.IsEnabled = !Busy;
        Controls["stop"].IsEnabled = playback is not null;
        state.Text = inspection is null ? "Sound editing is unavailable."
            : $"Sounds: {inspection.Name}\nReplacements are saved immediately in {inspection.ScenarioDirectory}\\SOUND. Cancelling unit rules does not undo them."
                + (selected is null ? "" : $"\nSelected {selectedSlot.ToString().ToLowerInvariant()} sound: {selected.Name}");
    }
    private async Task Choose(UnitSoundSlot slot)
    {
        if (Busy || inspection?.Choices[slot] is null)
        { return; }
        int epoch = generation;
        using var cancel = new CancellationTokenSource();
        picking = cancel;
        Refresh();
        try
        {
            var file = await transfer.ImportAsync(cancel.Token);
            if (cancel.IsCancellationRequested || epoch != generation || file is null)
            { return; }
            var decoded = WaveAudio.Decode(file.Bytes.ToArray());
            selected = file;
            selectedAudio = decoded;
            selectedSlot = slot;
            feedback.Text = "Preview the selected file or replace the sound. No file has changed yet.";
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { if (epoch == generation) { feedback.Text = "Cannot select this WAV: " + error.Message; } }
        finally { if (epoch == generation) { picking = null; Refresh(); } }
    }
    private Task Preview(UnitSoundSlot slot)
    {
        if (Busy || inspection is null || port is not IUnitSoundPreviewSource source)
        { return Task.CompletedTask; }
        var result = source.Preview(inspection, slot);
        if (!result.Receipt.Accepted || result.Media is null)
        { feedback.Text = Message(result.Receipt.Code); return Task.CompletedTask; }
        return Play(result.Media);
    }
    private Task PreviewSelected() => !Busy && selected is { } file && selectedAudio is { } audio
        ? Play(new("unit-sound-selection", file.Name, audio)) : Task.CompletedTask;
    private async Task Play(MediaRequest request)
    {
        int epoch = generation;
        using var cancel = new CancellationTokenSource();
        playback = cancel;
        Refresh();
        feedback.Text = "Previewing " + request.Caption + "…";
        try
        {
            var result = await media.PlayAsync(request, cancel.Token);
            if (epoch == generation)
            {
                feedback.Text = result switch
                {
                    MediaResult.Completed => "Preview finished.",
                    MediaResult.Cancelled => "Preview stopped.",
                    MediaResult.Skipped => "Preview was skipped.",
                    _ => "Audio output is unavailable."
                };
            }
        }
        catch (OperationCanceledException) { if (epoch == generation) { feedback.Text = "Preview stopped."; } }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { if (epoch == generation) { feedback.Text = "Cannot preview this sound: " + error.Message; } }
        finally { if (epoch == generation) { playback = null; Refresh(); } }
    }
    private void Replace()
    {
        if (Busy || inspection is not { } view || selected is not { } file)
        { return; }
        var result = port.Apply(new(view.Revision, view.Session, view.Row, selectedSlot, file.Bytes));
        if (result.Receipt.Accepted)
        { inspection = port.Inspect(view.Row); ClearSelection(); changed(); Refresh(); }
        feedback.Text = result.Exported == true ? "Sound replaced. This change survives cancellation of unit rules."
            : result.Receipt.Accepted ? "The sound could not be written. Check the existing SOUND folder and file permissions."
            : Message(result.Receipt.Code);
    }
    private static string Message(string code) => code switch
    {
        "stale_editor" or "stale_target" => "The unit draft changed. Close and reopen sounds before continuing.",
        "preview_missing" => "This sound file is unavailable in the scenario and home SOUND folders.",
        "preview_failed" or "invalid_wave" => "This sound could not be read as a supported WAV file.",
        _ => "This sound role is unavailable."
    };
}
