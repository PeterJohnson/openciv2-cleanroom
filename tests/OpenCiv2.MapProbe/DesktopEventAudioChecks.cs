using OpenCiv2.Session;

// Run with the held-device test provider and a cold full-catalog desktop save.
internal static class DesktopEventAudioChecks
{
    internal static async Task Run(string save)
    {
        var game = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(save)).Resources;
        string directory = game.ScenarioDirectory + "\\SOUND\\";
        string log = Environment.GetEnvironmentVariable("OC2_TEST_DEVICE_LOG") ?? throw new InvalidOperationException();
        string Trace() => File.Exists(log) ? File.ReadAllText(log) : "";
        async Task Expect(string expected)
        {
            for (int i = 0; i < 250 && Trace().Length < expected.Length; ++i)
            { await Task.Delay(20); }
            await Task.Delay(120);
            if (Trace() != expected)
            { throw new InvalidOperationException($"Expected {expected}, received {Trace()}"); }
        }
        void Queue(DesktopClassicGameplayContent owner)
        {
            owner.PlayWave(directory + "BELL.WAV");
            owner.PlayWave(directory + "S02.WAV");
            owner.PlayWave(directory + "S03.WAV");
        }
        void Fresh(DesktopClassicGameplayContent owner) => owner.PlayWave(directory + "S01.WAV");

        using (var canceled = new DesktopClassicGameplayContent(game))
        { Queue(canceled); }
        await Expect("");
        using var first = new DesktopClassicGameplayContent(game);
        Queue(first);
        first.ActivateEffects();
        await Expect("O");
        first.SetEventSound(false);
        Queue(first);
        first.SetEventSound(true);
        Fresh(first);
        await Expect("OCOC");
        Queue(first);
        await Expect("OCOCO");
        first.StopEffects();
        Queue(first);
        first.ActivateEffects();
        Fresh(first);
        await Expect("OCOCOCOC");
        Queue(first);
        await Expect("OCOCOCOCO");
        first.Dispose();
        Queue(first);
        using var replacement = new DesktopClassicGameplayContent(game);
        replacement.ActivateEffects();
        Fresh(replacement);
        await Expect("OCOCOCOCOCOC");
        Console.WriteLine("Canceled candidate, mute, reveal and owner replacement passed");
    }
}
