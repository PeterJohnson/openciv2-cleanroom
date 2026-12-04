using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static (Func<RuleAssetRequest> Current, Action Cancel) OpenAssetRules(SinglePlayerDesktopGame owner, RuleAssetParent parent)
    {
        switch (parent)
        {
            case RuleAssetParent.Advance:
                var advances = owner.RuleEditor!; var advance = advances.Inspect()!;
                if (!advances.Apply(new(AdvanceRuleEditKind.Begin, advance.Revision)).Receipt.Accepted) { throw new InvalidOperationException("Begin advances"); }
                advance = advances.Inspect()!;
                if (!advances.Apply(new(AdvanceRuleEditKind.Fields, advance.Revision, advance.Session, 0,
                    advance.Rows[0].Fields with { Category = 4, Epoch = 3 })).Receipt.Accepted) { throw new InvalidOperationException("Stage technology image"); }
                return (() => new(parent, advances.Inspect()!.Revision, advances.Inspect()!.Session, 0),
                    () => { var view = advances.Inspect()!; if (!advances.Apply(new(AdvanceRuleEditKind.Cancel, view.Revision, view.Session)).Receipt.Accepted) { throw new InvalidOperationException("Cancel advances"); } }
                );
            case RuleAssetParent.Unit:
                var units = owner.UnitRuleEditor!; var unit = units.Inspect()!;
                if (!units.Apply(new(UnitRuleEditKind.Begin, unit.Revision)).Receipt.Accepted) { throw new InvalidOperationException("Begin units"); }
                return (() => new(parent, units.Inspect()!.Revision, units.Inspect()!.Session, 0),
                    () => { var view = units.Inspect()!; if (!units.Apply(new(UnitRuleEditKind.Cancel, view.Revision, view.Session)).Receipt.Accepted) { throw new InvalidOperationException("Cancel units"); } }
                );
            case RuleAssetParent.Improvement:
                var improvements = owner.ImprovementEditor!; var improvement = improvements.Inspect()!;
                if (!improvements.Apply(new(ImprovementRuleEditKind.Begin, improvement.Revision)).Receipt.Accepted) { throw new InvalidOperationException("Begin improvements"); }
                return (() => new(parent, improvements.Inspect()!.Revision, improvements.Inspect()!.Session, 1),
                    () => { var view = improvements.Inspect()!; if (!improvements.Apply(new(ImprovementRuleEditKind.Cancel, view.Revision, view.Session)).Receipt.Accepted) { throw new InvalidOperationException("Cancel improvements"); } }
                );
            case RuleAssetParent.Terrain:
                var terrains = owner.TerrainRuleEditor!; var terrain = terrains.Inspect()!;
                if (!terrains.Apply(new(TerrainRuleEditKind.Begin, terrain.Revision)).Receipt.Accepted) { throw new InvalidOperationException("Begin terrain"); }
                return (() => new(parent, terrains.Inspect()!.Revision, terrains.Inspect()!.Session, 0),
                    () => { var view = terrains.Inspect()!; if (!terrains.Apply(new(TerrainRuleEditKind.Cancel, view.Revision, view.Session)).Receipt.Accepted) { throw new InvalidOperationException("Cancel terrain"); } }
                );
            default: throw new ArgumentOutOfRangeException(nameof(parent));
        }
    }
    private static void RuleAssetPersistence(string output, List<string> checks)
    {
        foreach (bool native in new[] { false, true })
            foreach (bool initialized in new[] { false, true })
            {
                string root = Path.GetFullPath(Path.Combine(output, $"rule-assets-{native}-{initialized}"));
                if (Directory.Exists(root)) { Directory.Delete(root, true); }
                string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves"); Directory.CreateDirectory(home); Directory.CreateDirectory(saves);
                File.WriteAllBytes(Path.Combine(home, "EDITORPT.GIF"), FoundationSuite.AssetInputGif());
                var sheet = AssetSheet(13); uint[] palette = ClassicAssetPalette.Create(); palette[202] = 0x123456;
                var kinds = new[] { ClassicAssetKind.City, ClassicAssetKind.Technology, ClassicAssetKind.Unit, ClassicAssetKind.Terrain, ClassicAssetKind.TerrainOverlay };
                var initial = new ClassicAssetArchive(kinds.Where(k => initialized || k == ClassicAssetKind.City)
                    .Select(k => new ClassicAssetSnapshot(ClassicAssetFamily.Load(k, sheet), palette, tileBackdrop: new(1, 1, 7, [9]))));
                void Run(SinglePlayerGame game)
                {
                    Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable rule asset owner");
                    var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home).WithGraphics(initial);
                    var persistence = new EventMediaScenarioPersistence(); var presentation = new SinglePlayerDesktopPresentation();
                    using var recording = native ? new DesktopNativeReplay(new string('a', 64), new string('b', 64)) : null;
                    using var content = new DesktopClassicGameplayContent(resources);
                    using var owner = native
                        ? DesktopScenarioResources.Load(DesktopScenarioResourcesCodec.Encode(EventMediaScenarioPersistence.Encode(game.CaptureNativeScenarioOwner()), resources, persistence.MaximumBytes),
                            saves, presentation, null, null, CancellationToken.None, persistence, _ => throw new InvalidOperationException(), recording)!
                        : new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation)
                        {
                            RuleEditor = DesktopAdvanceRuleEditor.Bind(game),
                            ImprovementEditor = DesktopImprovementRuleEditor.Bind(game),
                            TerrainRuleEditor = DesktopTerrainRuleEditor.Bind(game),
                            UnitRuleEditor = DesktopUnitRuleEditor.Bind(game, content),
                            UnitAssetImporter = DesktopUnitAssetImporter.Bind(game, content),
                            RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, content)
                        };
                    if (!native) { DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "assets.oc2save"), new ClassicStorage(saves), primary: true); }
                    owner.NotifyExecutionBoundary(); var assets = owner.RuleAssetImporter!;
                    bool exportedSheet = false;
                    Require(assets is IRuleAssetPreviewSource, "desktop rule asset owner exposes inert preview");
                    foreach (var parent in Enum.GetValues<RuleAssetParent>().Where(parent => parent != RuleAssetParent.City))
                    {
                        var (current, cancel) = OpenAssetRules(owner, parent);
                        Import(current());
                        if (parent == RuleAssetParent.Advance)
                        {
                            Require(assets.Inspect(current())!.Target.Cell == 19, "technology preview resolves staged category and epoch");
                            string same = owner.Graphics!.Identity; Import(current());
                            Require(owner.Graphics.Identity == same, "identical generic imports retain their ordered publication");
                        }
                        if (parent == RuleAssetParent.Unit)
                        {
                            var legacy = owner.UnitAssetImporter!; var request = legacy.Inspect(0)!.Request;
                            Require(legacy.Apply(new(request.Revision, request.Session, 0, "UNITS.BMP", new(AssetSheet(55).EncodeBmp()), true)).Imported == 63,
                                "legacy and generic unit imports share accepted resource history");
                            Import(current());
                        }
                        if (parent == RuleAssetParent.Improvement)
                        {
                            var cursor = current() with { Action = RuleAssetAction.Miscellaneous };
                            Require(assets.Apply(new(cursor, "ICONS.BMP", new(sheet.EncodeBmp()), true)).Receipt.Code == "asset_unavailable", "cursor bulk import remains unavailable");
                            Import(current() with { Action = RuleAssetAction.Miscellaneous, Choice = 1 });
                        }
                        if (parent == RuleAssetParent.Terrain)
                        {
                            Import(current() with { Action = RuleAssetAction.Miscellaneous });
                            Import(current() with { Action = RuleAssetAction.River });
                            Import(current() with { Action = RuleAssetAction.Coast });
                        }
                        string accepted = owner.Graphics!.Identity; cancel(); Require(owner.Graphics.Identity == accepted, "parent Cancel retains its accepted asset kinds");
                    }
                    var final = owner.Graphics!;
                    Require(new ClassicAssetArchive([final.Family("CITIES")!]).Identity == new ClassicAssetArchive([initial.Family("CITIES")!]).Identity,
                        "mixed imports retain the untouched city family");
                    foreach (var (action, choice) in new[] { (RuleAssetAction.Icon, 0), (RuleAssetAction.Miscellaneous, 0), (RuleAssetAction.Miscellaneous, 2) })
                    { Import(new(RuleAssetParent.City, owner.Editor.InspectScenario()!.Revision, 0, 0, action, choice)); }
                    final = owner.Graphics!;
                    Require(exportedSheet, "mixed graphics history includes a classic sheet export");
                    Directory.Delete(home, true);
                    byte[] image = Save(); Require(Resources(image).Graphics.Identity == final.Identity, "native save captures all accepted rule asset families"); owner.Dispose();
                    if (recording is not null)
                    {
                        byte[] capsule = recording.Capture(); var document = DesktopNativeReplayCodec.Decode(capsule);
                        Require(DesktopNativeReplayCodec.DecodeEnvironment(document.Environment).Graphics.Identity == initial.Identity, "native recording freezes initial mixed-family resources");
                        string? replayed = null; _ = DesktopNativeReplay.Replay(capsule, new string('a', 64), null, archive => replayed = archive.Identity);
                        Require(replayed == final.Identity, "mixed v29/v30 native replay reproduces all graphics without source files");
                        RuleAssetJournalChecks(initial, document.Document.Replay.Tape, final, checks);
                    }
                    using var restored = native
                        ? DesktopScenarioResources.Load(image, saves, new(), null, null, CancellationToken.None, persistence, _ => throw new InvalidOperationException(), null)!
                        : DesktopSinglePlayerPersistence.Load(image, saves, new(), null, null, CancellationToken.None, null, null)!;
                    Require(restored.RuleAssetImporter is not null && restored.Graphics!.Identity == final.Identity, "cold ordinary/native restore reattaches rule assets without source files");
                    byte[] resaved;
                    if (native) { resaved = persistence.Save(); }
                    else { Require(restored.Save() == CoreSaveStatus.Success, "cold rule asset owner resaves"); resaved = File.ReadAllBytes(restored.SavePath); }
                    Require(Resources(resaved).Graphics.Identity == final.Identity && !Directory.Exists(home), "cold resave preserves graphics without recreating source directories");

                    void Import(RuleAssetRequest request)
                    {
                        var view = assets.Inspect(request)!; var kind = view.Target.Kind; string name = ClassicAssetLayout.SheetName(kind);
                        var file = new ClassicAssetSelection("chosen\\" + name + ".BMP", new(AssetSheet(42).EncodeBmp()));
                        var edit = new RuleAssetImportEdit(request, file.Path, file.Bytes, true);
                        if (owner.Graphics!.Family(name) is null)
                        {
                            Require(assets.Apply(edit).Receipt.Code == "asset_source_failed", "missing selected source is rejected");
                            using (var oversized = File.Create(Path.Combine(home, name + ".BMP"))) { oversized.SetLength(ClassicAssetImport.MaximumBytes + 1L); }
                            Require(assets.Apply(edit).Receipt.Code == "asset_source_failed", "oversized selected source is rejected before allocation");
                            File.WriteAllBytes(Path.Combine(home, name + ".BMP"), sheet.EncodeBmp());
                        }
                        string previous = owner.Graphics.Identity;
                        var preview = ((IRuleAssetPreviewSource)assets).Preview(view, file);
                        Require(preview.Receipt.Accepted && preview.Import!.Kind == kind && preview.Import.Preview.Pixel(0, 0) == 42,
                            "rule asset preview reads the selected family"); preview.Import!.Cancel();
                        Require(owner.Graphics.Identity == previous && assets.Inspect(request) == view, "preview does not publish graphics or editor revisions");
                        Require(((IRuleAssetPreviewSource)assets).Preview(view with { Name = "forged" }, file).Receipt.Code == "stale_editor", "preview rejects a changed staged selection");
                        Require(assets.Apply(edit with { Image = new([0, 1]) }).Receipt.Code == "invalid_image", "malformed input leaves initialized state unpublished");
                        Require(assets.Apply(edit).Imported == ClassicAssetLayout.BulkCells(kind).Count(), "generic desktop import publishes the complete selected kind");
                        Require(assets.Apply(edit).Receipt.Code == "stale_target", "accepted import invalidates its old revision");
                        var family = owner.Graphics.Family(name)!;
                        Require(ClassicAssetLayout.BulkCells(kind).All(cell => family.OpenFamily().Sprite(kind, cell).Pixel(0, 0) == 42), "accepted pixels reach desktop resources");
                        if (initialized) { Require(family.Palette[202] == 0x123456 && family.TileBackdrop!.Pixel(0, 0) == 9, "generic import retains reserved colors and backdrops"); }
                        string path = Path.Combine(home, name + ".BMP");
                        if (File.Exists(path)) { Require(File.ReadAllBytes(path).SequenceEqual(sheet.EncodeBmp()), "generic import does not overwrite the source sheet"); File.Delete(path); }
                        // Keep this already large mixed-import tape within the production cap.
                        // Per-family export/replay coverage lives in RuleAssetExportCases.
                        if (exportedSheet || kind != (initialized ? ClassicAssetKind.City : ClassicAssetKind.Terrain)) return;
                        exportedSheet = true;
                        File.WriteAllBytes(path, sheet.EncodeBmp());
                        string accepted = owner.Graphics.Identity;
                        var exporter = (IRuleAssetExporter)assets;
                        Require(exporter.Export(new(request with { Revision = request.Revision + 1 }, true)).Exported == true, "desktop asset export writes the selected classic sheet");
                        var exported = ClassicAssetSheet.Decode(File.ReadAllBytes(path), ClassicAssetPalette.Create());
                        var cell = ClassicAssetLayout.Cell(kind, view.Target.Cell);
                        Require(exported.Pixel(cell.X, cell.Y) == 42 && exported.Pixel(0, 0) == 13, "export uses accepted pixels and retains unrelated sheet regions");
                        Require(owner.Graphics.Identity == accepted, "classic export does not replace the accepted resource archive");
                        File.Delete(path);
                    }
                    byte[] Save()
                    {
                        if (native) { return persistence.Save(); }
                        Require(owner.SaveNative() == CoreSaveStatus.Success, "ordinary rule asset owner saves"); return File.ReadAllBytes(owner.NativeSavePath!);
                    }
                    ClassicGameplayResources Resources(byte[] bytes) => native ? DesktopScenarioResourcesCodec.Decode(bytes, persistence.MaximumBytes).Resources : DesktopSinglePlayerSaveCodec.Decode(bytes).Resources;
                }
                if (native) { FoundationSuite.WithScenarioCreationOwner((game, _, _) => Run(game), home: home); }
                else { FoundationSuite.WithScenarioModeOwner(home, (game, _) => Run(game)); }
            }
        void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } checks.Add(message); }
    }
    private static void RuleAssetJournalChecks(ClassicAssetArchive initial, SinglePlayerReplayTape tape, ClassicAssetArchive final, List<string> checks)
    {
        var imports = tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.RuleAssetImport>().Where(i => i.Result.Receipt.Accepted).ToArray();
        var hashes = tape.Frames.Select(f => f.Input switch
        {
            SinglePlayerReplayInput.RuleAssetImport { Result.Receipt.Accepted: true } rule => rule.PublishedSha256,
            SinglePlayerReplayInput.UnitAssetImport { Result.Receipt.Accepted: true } unit => unit.PublishedSha256,
            _ => null
        }).OfType<string>().ToArray();
        DesktopGraphicsJournal.Validate(initial, hashes, final.Identity, tape);
        Reject(() => DesktopGraphicsJournal.Validate(initial, hashes[..^1], final.Identity, tape));
        Reject(() => DesktopGraphicsJournal.Validate(initial, hashes.Reverse().ToArray(), final.Identity, tape));
        var target = imports.First(i => i.Target!.Value.Kind == ClassicAssetKind.Terrain);
        var before = DesktopGraphicsJournal.Decode(target.Source!.Archive!);
        var foreign = before.With(new(ClassicAssetFamily.Load(ClassicAssetKind.City, AssetSheet(88)), ClassicAssetPalette.Create()));
        Changed(target with { Source = new(true, new(ClassicAssetArchiveCodec.Encode(foreign))) });
        Changed(target with { Source = new(true, new(ClassicAssetArchiveCodec.Encode(new(before.Families.Where(f => f.SheetName != "TERRAIN1"))))) });
        Changed(target with { Source = new(true, null) }); Changed(target with { Target = null }); Changed(target with { PublishedSha256 = null });
        Changed(target with { Result = new(new(false, "cancelled")) });
        var old = imports[0]; var later = imports.Last();
        target = later; Changed(later with { Source = old.Source });
        checks.Add("mixed graphics journal rejects reordered, missing, forged, unrelated and stale sheet state");
        void Changed(SinglePlayerReplayInput.RuleAssetImport changed)
        {
            var altered = tape with { Frames = new(tape.Frames.Select(f => ReferenceEquals(f.Input, target) ? f with { Input = changed } : f)) };
            Reject(() => DesktopGraphicsJournal.Validate(initial, hashes, final.Identity, altered));
        }
        static void Reject(Action action)
        {
            try { action(); } catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Invalid mixed graphics history was accepted");
        }
    }
}
