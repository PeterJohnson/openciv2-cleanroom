using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // S04 §11, P03 Appendix B: authored sheets and implementation regressions.
    private static void UnitAssetPersistence(string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
            foreach (bool initialized in new[] { false, true })
            {
                string root = Path.GetFullPath(Path.Combine(output, $"unit-assets-{native}-{initialized}"));
                if (Directory.Exists(root)) { Directory.Delete(root, true); }
                string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
                Directory.CreateDirectory(home); Directory.CreateDirectory(saves);
                var sheet = AssetSheet(13);
                var units = ClassicAssetFamily.Load(ClassicAssetKind.Unit, sheet);
                units.ReplaceUnitMarker(63, new(47, 14));
                uint[] palette = ClassicAssetPalette.Create(); palette[202] = 0x123456;
                var initial = new ClassicAssetArchive(initialized
                    ? [new(units, palette, new(1, 1, 7, [9])), new(ClassicAssetFamily.Load(ClassicAssetKind.City, sheet), palette)] : []);
                void Run(SinglePlayerGame game)
                {
                    Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable asset fixture");
                    var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home).WithGraphics(initial);
                    var presentation = new SinglePlayerDesktopPresentation();
                    var persistence = new EventMediaScenarioPersistence();
                    using var recording = native ? new DesktopNativeReplay(new string('a', 64), new string('b', 64)) : null;
                    using var content = new DesktopClassicGameplayContent(resources);
                    using var owner = native
                        ? DesktopScenarioResources.Load(DesktopScenarioResourcesCodec.Encode(EventMediaScenarioPersistence.Encode(game.CaptureNativeScenarioOwner()), resources, persistence.MaximumBytes),
                            saves, presentation, null, null, CancellationToken.None, persistence, _ => throw new InvalidOperationException(), recording)!
                        : new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation)
                        { UnitRuleEditor = DesktopUnitRuleEditor.Bind(game, content), UnitAssetImporter = DesktopUnitAssetImporter.Bind(game, content) };
                    if (!native) { DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "assets.oc2save"), new ClassicStorage(saves), primary: true); }
                    owner.NotifyExecutionBoundary();
                    var rules = owner.UnitRuleEditor!; var assets = owner.UnitAssetImporter!;
                    Require(assets.Inspect(0) is null, "asset child requires an active parent");
                    Apply(UnitRuleEditKind.Begin);
                    if (!initialized)
                    {
                        Require(assets.Apply(Edit(42)).Receipt.Code == "asset_source_failed", "missing source is an audited failure");
                        Require(owner.Graphics!.Families.Count == 0, "failed source does not initialize accepted state");
                        // The native adapter must bound allocation before decoding this input.
                        using (var file = File.Create(Path.Combine(home, "UNITS.BMP"))) { file.SetLength(ClassicAssetImport.MaximumBytes + 1L); }
                        Require(assets.Apply(Edit(42)).Receipt.Code == "asset_source_failed", "oversized native source is rejected");
                        File.WriteAllBytes(Path.Combine(home, "UNITS.BMP"), sheet.EncodeBmp());
                    }
                    Require(assets.Apply(Edit(42)).Imported == 63, "all sprites import through the desktop child");
                    string first = owner.Graphics!.Identity;
                    Require(!owner.CanSaveNative, "active parent retains save exclusion");
                    Directory.Delete(home, true);
                    Require(assets.Apply(Edit(42)).Receipt.Accepted && owner.Graphics.Identity == first, "accepted no-op import retains an ordered publication without source files");
                    Require(assets.Apply(Edit(55) with { Image = new([1, 2, 3]) }).Receipt.Code == "invalid_image", "malformed subsequent import is audited without publication");
                    Require(assets.Apply(Edit(55)).Imported == 63, "accepted state supplies later imports after source deletion");
                    var accepted = owner.Graphics;
                    var acceptedUnits = accepted.Family("UNITS")!.OpenFamily();
                    Require(Enumerable.Range(0, 63).All(i => acceptedUnits.Sprite(ClassicAssetKind.Unit, i).Pixel(0, 0) == 55), "all 63 accepted unit sprites reach owner resources");
                    if (initialized)
                    {
                        var savedUnits = accepted.Family("UNITS")!;
                        Require(savedUnits.OpenFamily().UnitMarker(63) == new ArtPoint(47, 14)
                            && savedUnits.UnitBackdrop!.Pixel(0, 0) == 9 && savedUnits.Palette[202] == 0x123456
                            && new ClassicAssetArchive([accepted.Family("CITIES")!]).Identity == new ClassicAssetArchive([initial.Family("CITIES")!]).Identity, "desktop publication preserves markers, backdrop, reserved palette and other families");
                    }
                    Apply(UnitRuleEditKind.Cancel);
                    byte[] image = Save();
                    Require(Resources(image).Graphics.Identity == accepted.Identity, "parent cancellation retains accepted graphics in native saves");
                    owner.Dispose();
                    if (recording is not null)
                    {
                        byte[] capsule = recording.Capture();
                        var document = DesktopNativeReplayCodec.Decode(capsule);
                        var environment = DesktopNativeReplayCodec.DecodeEnvironment(document.Environment);
                        Require(environment.Graphics.Identity == initial.Identity, "recording freezes pre-import graphics");
                        string? replayed = null;
                        _ = DesktopNativeReplay.Replay(capsule, new string('a', 64), null, archive => replayed = archive.Identity);
                        Require(replayed == accepted.Identity, "source-free native replay reproduces final graphics");
                        if (!initialized) { AssetJournalChecks(initial, document.Document.Replay.Tape, accepted, checks); }
                    }
                    using var restored = native
                        ? DesktopScenarioResources.Load(image, saves, new(), null, null, CancellationToken.None, persistence, _ => throw new InvalidOperationException(), null)!
                        : DesktopSinglePlayerPersistence.Load(image, saves, new(), null, null, CancellationToken.None, null, null)!;
                    Require(restored.UnitAssetImporter is not null && restored.Graphics!.Identity == accepted.Identity, "cold restore reattaches importer and accepted graphics");
                    byte[] resaved;
                    if (native) { resaved = persistence.Save(); }
                    else { Require(restored.Save() == CoreSaveStatus.Success, "cold graphics owner resaves"); resaved = File.ReadAllBytes(restored.SavePath); }
                    Require(Resources(resaved).Graphics.Identity == accepted.Identity, "cold resave retains source-free graphics");
                    Require(!Directory.Exists(home), "asset replay and restoration do not recreate source paths");

                    ClassicGameplayResources Resources(byte[] image) => native ? DesktopScenarioResourcesCodec.Decode(image, persistence.MaximumBytes).Resources
                        : DesktopSinglePlayerSaveCodec.Decode(image).Resources;
                    byte[] Save()
                    {
                        if (native) { return persistence.Save(); }
                        Require(owner.SaveNative() == CoreSaveStatus.Success, "ordinary asset owner saves");
                        return File.ReadAllBytes(owner.NativeSavePath!);
                    }
                    void Apply(UnitRuleEditKind kind)
                    {
                        var view = rules.Inspect()!;
                        Require(rules.Apply(new(kind, view.Revision, kind == UnitRuleEditKind.Begin ? 0 : view.Session)).Receipt.Accepted, "asset parent " + kind);
                    }
                    UnitAssetImportEdit Edit(byte color)
                    {
                        var view = assets.Inspect(0)!.Request;
                        return new(view.Revision, view.Session, 0, "chosen\\UNITS.BMP", new(AssetSheet(color).EncodeBmp()), true);
                    }
                }
                if (native) { FoundationSuite.WithScenarioCreationOwner((game, _, _) => Run(game), home: home); }
                else { FoundationSuite.WithScenarioModeOwner(home, (game, _) => Run(game)); }
            }
        void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } checks.Add(message); }
    }

    private static ClassicAssetSheet AssetSheet(byte color) => new(Enumerable.Repeat(color, 640 * 480).ToArray(), ClassicAssetPalette.Create());

    private static void AssetJournalChecks(ClassicAssetArchive initial, SinglePlayerReplayTape tape, ClassicAssetArchive final, List<string> checks)
    {
        var imports = tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.UnitAssetImport>().Where(i => i.Result.Receipt.Accepted).ToArray();
        var hashes = imports.Select(i => i.PublishedSha256!).ToArray();
        DesktopGraphicsJournal.Validate(initial, hashes, final.Identity, tape);
        Reject(() => DesktopGraphicsJournal.Validate(initial, hashes[..^1], final.Identity, tape));
        Reject(() => DesktopGraphicsJournal.Validate(initial, hashes.Append(final.Identity).ToArray(), final.Identity, tape));
        Reject(() => DesktopGraphicsJournal.Validate(initial, hashes, initial.Identity, tape));
        var journal = new DesktopGraphicsJournal(initial);
        journal.Observe(final); journal.Observe(initial);
        Reject(() => journal.Complete(tape with { Frames = new([]) }));
        journal = new(initial); journal.Observe(initial); journal.Complete(tape with { Frames = new([]) });
        journal.Announce(initial);
        Reject(() => journal.Complete(tape with { Frames = new([]) }));
        journal.Observe(final);
        Reject(() => journal.Complete(tape with { Frames = new([]) }));
        journal = new(initial); journal.Announce(initial); journal.Observe(initial);
        Reject(() => journal.Complete(tape with { Frames = new([]) }));
        var first = imports[0];
        var source = DesktopGraphicsJournal.Decode(first.Source!.Archive!);
        var foreign = source.With(new(ClassicAssetFamily.Load(ClassicAssetKind.City, AssetSheet(19)), ClassicAssetPalette.Create()));
        Changed(first with { Source = new(true, new(ClassicAssetArchiveCodec.Encode(foreign))) });
        Changed(first with { Source = new(true, null) });
        // An already initialized source cannot silently replace earlier accepted graphics.
        var later = imports[^1];
        Changed(later with { Source = first.Source }, later);
        // Until the generic desktop journal is wired, even a rejected generic frame
        // must not be silently ignored in an otherwise valid unit-only capsule.
        var generic = new SinglePlayerReplayInput.RuleAssetImport(
            new(new(RuleAssetParent.Unit, first.Edit.Revision, first.Edit.Session, first.Edit.Row), first.Edit.Path, first.Edit.Image, false),
            new(ClassicAssetKind.Unit, first.Edit.Row), new(new(false, "cancelled")), null, null, first.WorldSha256, first.DraftSha256);
        var unsupported = tape with { Frames = new(tape.Frames.Append(tape.Frames[0] with { Input = generic })) };
        Reject(() => DesktopGraphicsJournal.Validate(initial, hashes, final.Identity, unsupported));
        checks.Add("graphics journal admits audited initialization and rejects missing, extra, unannounced, restored and forged publications");
        void Changed(SinglePlayerReplayInput.UnitAssetImport changed, SinglePlayerReplayInput.UnitAssetImport? target = null)
        {
            target ??= first;
            var altered = tape with { Frames = new(tape.Frames.Select(f => ReferenceEquals(f.Input, target) ? f with { Input = changed } : f)) };
            Reject(() => DesktopGraphicsJournal.Validate(initial, hashes, final.Identity, altered));
        }
        static void Reject(Action action)
        {
            try { action(); } catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Invalid graphics history was accepted");
        }
    }
}
