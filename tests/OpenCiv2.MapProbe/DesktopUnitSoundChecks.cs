using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void UnitSoundPersistence(string output, List<string> checks)
    {
        foreach (bool external in new[] { false, true })
            foreach (bool native in new[] { false, true })
            {
                string root = Path.GetFullPath(Path.Combine(output, "unit-sounds-" + native + "-" + external));
                if (Directory.Exists(root)) { Directory.Delete(root, true); }
                string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
                Directory.CreateDirectory(Path.Combine(home, "SOUND")); Directory.CreateDirectory(saves);
                byte[] first = EventWave(), second = EventWave(); second[^1] = 140;
                string leaf = ClassicUnitSoundFile.FileName(UnitSoundEffect.HelicopterShot);
                string destination = home + "\\SOUND\\" + leaf;
                string alias = home + "\\SOUND\\" + leaf.ToLowerInvariant();
                void Run(SinglePlayerGame game, SessionRuntime runtime)
                {
                    Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable sound editor fixture");
                    var events = new EventCollection();
                    foreach (string name in new[] { leaf, leaf.ToLowerInvariant() })
                    { var e = events.Append(); e.Values.Actions.PlayWaveFile = true; e.SetString(34, new(name)); }
                    var source = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", events, home, home);
                    var baseline = EventWave();
                    if (external)
                    {
                        var selected = Path.Combine(root, "selected");
                        Directory.CreateDirectory(Path.Combine(selected, "sound"));
                        baseline[^1] = 137;
                        File.WriteAllBytes(Path.Combine(selected, "sound", leaf), baseline);
                        source = source.WithBases(DesktopBases.Capture(DesktopBase.Parse(selected), DesktopBase.Parse("openciv2"), "TXT"));
                        Directory.Move(selected, selected + "-offline");
                        Require(DesktopBases.Effect(source, home, leaf)!.SequenceEqual(baseline), "installed effect before accepted edit");
                    }
                    var presentation = new SinglePlayerDesktopPresentation();
                    var provider = new EventMediaScenarioPersistence();
                    using var recording = native ? new DesktopNativeReplay(new string('a', 64), new string('b', 64)) : null;
                    using var content = new DesktopClassicGameplayContent(source);
                    using var owner = native
                        ? DesktopScenarioResources.Load(DesktopScenarioResourcesCodec.Encode(EventMediaScenarioPersistence.Encode(game.CaptureNativeScenarioOwner()), source, provider.MaximumBytes),
                            saves, presentation, null, null, CancellationToken.None, provider, _ => throw new InvalidOperationException(), recording)!
                        : new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation)
                        { UnitRuleEditor = DesktopUnitRuleEditor.Bind(game, content), UnitSoundEditor = DesktopUnitSoundEditor.Bind(game, content) };
                    if (!native)
                    { DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "sound.oc2save"), new ClassicStorage(saves), primary: true); }
                    owner.NotifyExecutionBoundary();
                    var rules = owner.UnitRuleEditor!; var sounds = owner.UnitSoundEditor!;
                    Require(sounds.Inspect(29) is null, "sound child requires a parent draft");
                    Stage();
                    var stale = Edit(first);
                    Apply(UnitRuleEditKind.Rename, name: "Staged plane");
                    Require(!sounds.Apply(stale).Receipt.Accepted && !File.Exists(Path.Combine(home, "SOUND", leaf)), "stale sound does not touch files");
                    Require(sounds.Apply(Edit(first)).Exported == true && rules.Inspect()!.Open && !owner.CanSaveNative,
                        "sound publishes immediately while parent remains held");
                    Require(File.ReadAllBytes(Path.Combine(home, "SOUND", leaf)).SequenceEqual(first), "sound writes the selected exact WAV");
                    Apply(UnitRuleEditKind.Cancel);
                    byte[] savedFirst = Save();
                    Require(Resources(savedFirst).ReadWave(alias)!.SequenceEqual(first), "parent Cancel retains sound and updates captured absence aliases");
                    Stage();
                    Require(sounds.Apply(Edit(second)).Exported == true, "second sound replacement succeeds");
                    Directory.Move(Path.Combine(home, "SOUND"), Path.Combine(home, "retained"));
                    var failed = sounds.Apply(Edit(first));
                    Require(failed.Receipt.Accepted && failed.Exported == false, "missing SOUND reports independent accepted output failure");
                    Directory.Move(Path.Combine(home, "retained"), Path.Combine(home, "SOUND"));
                    string target = Path.Combine(home, "SOUND", leaf);
                    File.Move(target, target + ".keep"); Directory.CreateDirectory(target);
                    Require(sounds.Apply(Edit(first)).Exported == false, "native write failure after media preflight preserves captured bytes");
                    Directory.Delete(target); File.Move(target + ".keep", target);
                    Apply(UnitRuleEditKind.Cancel);
                    byte[] image = Save();
                    Require(Resources(image).ReadWave(destination)!.SequenceEqual(second) && Resources(image).ReadWave(alias)!.SequenceEqual(second),
                        "failed sound output retains latest captured bytes in saved aliases");
                    Require(DesktopBases.Effect(Resources(image), home, leaf)!.SequenceEqual(second), "accepted edit still wins over captured installation");
                    owner.Dispose();
                    byte[]? replay = recording?.Capture();
                    if (replay is not null)
                    {
                        var envelope = DesktopNativeReplayCodec.Decode(replay);
                        var environment = DesktopNativeReplayCodec.DecodeEnvironment(envelope.Environment);
                        Require(envelope.Environment.AsSpan().StartsWith(external ? "OC2ENV10"u8 : "OC2ENV08"u8) && environment.SoundPublications.Length == 2,
                            "native replay records successful sound aliases only");
                        Require(environment.Waves.Single(w => w.Path == destination).Bytes is null
                            && environment.Waves.Single(w => w.Path == alias).Bytes is null, "native replay retains pre-edit missing WAV inputs");
                        if (external) Require(environment.Bases?.Overrides.Count == 0 && environment.Bases.Files.Single(f => f.Key == leaf).Bytes!.SequenceEqual(baseline), "pre-edit installation retained independently of publications");
                        var media = new DesktopCapturedMedia(environment.Working, home, home, environment.Waves);
                        var publications = new DesktopSoundReplay(environment);
                        string recordedDestination = environment.SoundPublications[0].Destination;
                        Require(!media.WaveExists(alias), "replay starts with recorded absence");
                        ExpectInvalid(() => publications.Apply(media, new("wrong destination", new(first))));
                        publications.Apply(media, new(recordedDestination, new(first)));
                        Require(media.WaveExists(alias) && media.DecodeWave(alias).Samples[1] == 1 / 128f,
                            "first recorded sound makes each alias available with the first sample payload");
                        publications.Apply(media, new(recordedDestination, new(second))); publications.Complete(); media.PlayWave(alias);
                        Require(media.DecodeWave(alias).Samples[1] == 12 / 128f, "second publication changes decoded replay samples at that input");
                        Require(environment.Waves.Single(w => w.Path == alias).Bytes is null, "replay publications preserve initial environment arrays");
                        ExpectInvalid(() => publications.Apply(media, new(destination, new(first))));
                        ExpectInvalid(() => new DesktopSoundReplay(environment).Complete());
                        ExpectInvalid(() => DesktopNativeReplayCodec.EncodeEnvironment(environment with
                        { SoundPublications = [new(destination, new([destination, "uncaptured"]))] }));
                        ExpectInvalid(() => DesktopNativeReplayCodec.EncodeEnvironment(environment with
                        { SoundPublications = [new(destination, new([destination, destination]))] }));
                    }
                    Directory.Delete(home, true);
                    if (replay is not null) { _ = DesktopNativeReplay.Replay(replay, new string('a', 64), null); }
                    using var restored = native
                        ? DesktopScenarioResources.Load(image, saves, new(), null, null, CancellationToken.None, provider, _ => throw new InvalidOperationException(), null)!
                        : DesktopSinglePlayerPersistence.Load(image, saves, new(), null, null, CancellationToken.None, null, null)!;
                    Require(restored.UnitSoundEditor is not null, "cold owner reattaches the sound child port");
                    byte[] resaved;
                    if (native) { resaved = provider.Save(); }
                    else { Require(restored.Save() == CoreSaveStatus.Success, "cold ordinary sound owner resaves"); resaved = File.ReadAllBytes(restored.SavePath); }
                    Require(Resources(resaved).ReadWave(alias)!.SequenceEqual(second), "cold resave retains sound bytes after source removal");

                    ClassicGameplayResources Resources(byte[] image) => native ? DesktopScenarioResourcesCodec.Decode(image, provider.MaximumBytes).Resources
                        : DesktopSinglePlayerSaveCodec.Decode(image).Resources;
                    byte[] Save()
                    {
                        if (native) { return provider.Save(); }
                        Require(owner.SaveNative() == CoreSaveStatus.Success, "sound owner saves after parent cancellation");
                        return File.ReadAllBytes(owner.NativeSavePath!);
                    }
                    void Stage()
                    {
                        Apply(UnitRuleEditKind.Begin);
                        var fields = rules.Inspect()!.Rows[29].Fields with
                        { Role = 0, Domain = 1, Cost = 1, Holds = 0, Movement = 1, Range = 0, Attack = 2, Defense = 1, HitPoints = 1, Firepower = 1 };
                        Apply(UnitRuleEditKind.Fields, fields: fields); Apply(UnitRuleEditKind.Abilities, abilities: new(0, 0));
                    }
                    void Apply(UnitRuleEditKind kind, string? name = null, UnitRuleValues? fields = null, UnitRuleAbilityReply? abilities = null)
                    {
                        var view = rules.Inspect()!;
                        var result = rules.Apply(new(kind, view.Revision, kind == UnitRuleEditKind.Begin ? 0 : view.Session,
                            kind is UnitRuleEditKind.Begin or UnitRuleEditKind.Cancel ? 0 : 29, fields, name, abilities));
                        Require(result.Receipt.Accepted, "sound parent " + kind + ": " + result.Receipt.Code);
                    }
                    UnitSoundEdit Edit(byte[] wave) { var view = sounds.Inspect(29)!; return new(view.Revision, view.Session, 29, UnitSoundSlot.Attack, new(wave)); }
                }
                if (native) { FoundationSuite.WithScenarioCreationOwner((game, runtime, _) => Run(game, runtime), home: home); }
                else { FoundationSuite.WithScenarioModeOwner(home, Run); }
                checks.Add("unit-sound-native-files-cancel-cold-restore-replay-" + native + "-" + external);
            }
        static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }
        static void ExpectInvalid(Action action)
        {
            try { action(); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Invalid sound replay metadata was accepted");
        }
    }
}
