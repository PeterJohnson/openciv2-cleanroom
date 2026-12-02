using OpenCiv2.Base;
using OpenCiv2.Core.State;
using OpenCiv2.Platform.Native;

internal static partial class DesktopEditorChecks
{
    // S04 §12 / native replay: resource inputs precede recorded sound replacement.
    // Authored byte fixtures test capture bookkeeping; no audio playback claim.
    private static void ReplayWaveInputs(string output, List<string> checks)
    {
        string root = Path.GetFullPath(Path.Combine(output, "replay-wave-inputs"));
        Directory.CreateDirectory(root);
        var template = ClassicGameplayResources.Capture(new(root), new(root, root, root, "TXT"),
            "GAME", new EventCollection(), root, root);
        Directory.Delete(root, true);
        ClassicGameplayResources Resources(params ClassicGameplayWave[] waves) => new(template.Working, template.Context,
            template.ScenarioDirectory, template.MediaHome, template.Text, new(waves));
        var capture = new DesktopReplayWaves();
        capture.RetainInputs(Resources(new("present", new([1, 2])), new("missing", null)));
        capture.RetainInputs(Resources(new("present", new([3])), new("missing", new([4])), new("added", new([5]))));
        capture.RetainInputs(Resources(new("present", null), new("added", new([6]))));
        var saved = capture.Capture();
        Require(saved.Length == 3 && saved.Single(w => w.Path == "present").Bytes!.SequenceEqual(new byte[] { 1, 2 })
            && saved.Single(w => w.Path == "missing").Bytes is null
            && saved.Single(w => w.Path == "added").Bytes!.SequenceEqual(new byte[] { 5 }),
            "replay wave inputs retain first bytes, absence and later declarations without source files");
        saved.Single(w => w.Path == "present").Bytes![0] = 9;
        Require(capture.Capture().Single(w => w.Path == "present").Bytes![0] == 1,
            "exported wave arrays cannot mutate retained replay inputs");

        var count = new DesktopReplayWaves();
        count.RetainInputs(Resources(Enumerable.Range(0, 128).Select(i => new ClassicGameplayWave("path" + i, null)).ToArray()));
        Require(count.Valid && count.Capture().Length == 128, "replay wave input count admits its exact limit");
        count.RetainInputs(Resources(new ClassicGameplayWave("overflow", null)));
        Require(!count.Valid && CaptureRejected(count), "union of individually bounded resource publications obeys replay count limits");
        count.RetainInputs(Resources());
        Require(!count.Valid, "later publications cannot repair an incomplete replay input capture");

        var bytes = new DesktopReplayWaves();
        var large = new OwnedList<byte>(new byte[DesktopReplayWaves.MaximumBytes / 2 + 1]);
        bytes.RetainInputs(Resources(new ClassicGameplayWave("first", large)));
        bytes.RetainInputs(Resources(new ClassicGameplayWave("first", large)));
        Require(bytes.Valid, "repeated resource paths do not consume replay bytes twice");
        bytes.RetainInputs(Resources(new ClassicGameplayWave("second", large)));
        Require(!bytes.Valid && CaptureRejected(bytes), "retained first inputs enforce the cumulative replay byte budget");

        void Require(bool value, string message)
        {
            if (!value) { throw new InvalidOperationException(message); }
            checks.Add(message);
        }
        static bool CaptureRejected(DesktopReplayWaves value)
        {
            try { _ = value.Capture(); return false; }
            catch (InvalidOperationException) { return true; }
        }
    }
}
