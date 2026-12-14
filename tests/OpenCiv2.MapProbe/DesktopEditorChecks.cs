using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

/// <summary>S03 graphical drafts and explicit editor access over the actual single-player owner.</summary>
internal static partial class DesktopEditorChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output);
        List<string> checks = [];
        ReplayWaveInputs(output, checks);
        AssetArchivePersistence(atlas, fonts, output, checks);
        CityArchivePresentation(atlas, fonts, output, checks);
        TerrainArchivePresentation(atlas, fonts, output, checks);
        IconArchivePresentation(atlas, fonts, output, checks);
        RuleIconPresentation(atlas, fonts, output, checks);
        UnitAssetPersistence(output, checks);
        RuleAssetPersistence(output, checks);
        RuleAssetControls(output, checks);
        CityAssetControls(output, checks);
        UnitAssetControls(output, checks);
        PixelAssetControls(output, checks);
        AssetTargetControls(output, checks);
        UnitSoundPersistence(output, checks);
        UnitSoundControls(output, checks);
        ScenarioMediaDirectories(output, checks);
        EventMediaPersistence(output, checks);
        EventEditing(atlas, fonts, output, checks);
        EventInterchangeExport(atlas, fonts, output, checks);
        ClassicEditorMenus(atlas, fonts, output, checks);
        ClassicWorldMenus(atlas, fonts, output, checks);
        AdvanceRuleEditing(atlas, fonts, output, checks);
        ImprovementRuleEditing(atlas, fonts, output, checks);
        UnitRuleEditing(atlas, fonts, output, checks);
        TerrainRuleEditing(atlas, fonts, output, checks);
        TribeRuleEditing(atlas, fonts, output, checks);
        CosmicRuleEditing(atlas, fonts, output, checks);
        FoundationSuite.WithOrdinaryOwner((game, runtime) =>
        {
            var settler = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
            RunCommand(new(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))])));
            var city = game.Player.OwnCities().Records.Single();
            // The generated fixture begins with one settler, consumed by actual founding.
            // Create a fresh test unit through U01 before opening the editor.
            var creation = new UnitCreation(runtime.World, runtime.Process, new(runtime.World, new(100000, 128)), new CreationEffects());
            _ = creation.Create(new(0), game.Player.Identity.Observer, city.Position);
            var unit = game.Player.OwnUnits().Records.First();
            var presentation = new SinglePlayerDesktopPresentation { Cursor = unit.Position };
            using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No file write in UI probe"), "", presentation);
            var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
            var window = new Window { Width = 1200, Height = 850, Content = view };
            int width = 1200, height = 850;
            window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate(); Layout();
            var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
            void OpenEditor() => DesktopMenuInput.Invoke(DesktopMenuInput.Require(view, "single-player.editor"));
            OpenEditor();
            Require(editor.IsVisible && editor.Inspection is null && !game.Editor.Status.Enabled, "explicit editor opens without enabling or revealing objects");
            ClickEditor("mode"); Snapshot("confirm.png");
            ClickEditor("decline");
            void LateConfirm() => editor.Controls["confirm"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            LateConfirm();
            Require(!game.Editor.Status.Enabled && !game.Editor.Status.EverCheated, "cancelled confirmation rejects a queued click and preserves both mode flags");
            ClickEditor("mode");
            ref var passwords = ref runtime.World.Multiplayer.Passwords;
            passwords.Present[0] = true;
            editor.Refresh();
            Require(!editor.Controls["mode"].IsEnabled && !editor.Controls["confirm"].IsEffectivelyVisible
                && ((TextBlock)editor.Controls["state"]).Text!.Contains("1 civilization password is set", StringComparison.Ordinal), "one password blocks an outstanding confirmation");
            passwords.Present[7] = true;
            editor.Refresh();
            Require(((TextBlock)editor.Controls["state"]).Text!.Contains("2 civilization passwords", StringComparison.Ordinal), "password notice counts both end slots");
            passwords.Present[0] = passwords.Present[7] = false;
            editor.Refresh();
            LateConfirm();
            Require(!game.Editor.Status.Enabled && !game.Editor.Status.EverCheated, "clearing passwords cannot revive a withdrawn confirmation");
            ClickEditor("mode"); ClickEditor("confirm");
            Require(game.Editor.Status.Enabled && game.Editor.Status.EverCheated, "accepted enable publishes mode and cheated history");
            var objects = (ComboBox)editor.Controls["object"];
            objects.SelectedIndex = editor.Inspection!.Units.ToList().FindIndex(u => u.Target.Slot == unit.Slot);
            Choose("Set damage");
            byte originalDamage = runtime.World.Entities.Units.At(unit.Slot).Damage;
            ((TextBox)editor.Controls["value"]).Text = "271";
            Snapshot("unit-draft.png");
            byte[] beforeLayout = NativeWorldRecordCodec.Encode(runtime.World);
            Resize(840, 640);
            Snapshot("unit-draft-small.png");
            var closePosition = editor.Controls["close"].TranslatePoint(new(0, 0), view)!.Value;
            Require(closePosition.X >= 0 && closePosition.X + editor.Controls["close"].Bounds.Width <= width
                && closePosition.Y >= 0 && closePosition.Y + editor.Controls["close"].Bounds.Height <= height,
                "small-window editor close control stays inside the viewport");
            Require(beforeLayout.AsSpan().SequenceEqual(NativeWorldRecordCodec.Encode(runtime.World)),
                "resizing and repainting the editor preserve the complete world");
            Resize(1200, 850);
            Require(runtime.World.Entities.Units.At(unit.Slot).Damage == originalDamage, "editing a draft has no game effect");
            ClickEditor("cancel-draft");
            Require(runtime.World.Entities.Units.At(unit.Slot).Damage == originalDamage, "Cancel draft does not commit");
            Choose("Set damage"); ((TextBox)editor.Controls["value"]).Text = "271"; ClickEditor("apply");
            Require(runtime.World.Entities.Units.At(unit.Slot).Damage == 15, "Apply uses low-byte damage through the real owner");
            Choose("Set damage"); ((TextBox)editor.Controls["value"]).Text = "bad"; ClickEditor("apply");
            Require(runtime.World.Entities.Units.At(unit.Slot).Damage == 15, "invalid numeric draft preserves committed damage");
            Choose("Set home city"); ((ComboBox)editor.Controls["source"]).SelectedIndex = 0; ClickEditor("apply");
            Require(runtime.World.Entities.Units.At(unit.Slot).Home is null, "No home explicitly clears the previous home city");
            Choose("Set home city"); ((ComboBox)editor.Controls["source"]).SelectedIndex = 1; ClickEditor("apply");
            Require(runtime.World.Entities.Units.At(unit.Slot).Home == city.Slot, "home chooser assigns an actual owned city");
            Choose("Toggle veteran"); ClickEditor("apply");
            Require(runtime.World.Entities.Units.At(unit.Slot).Flags.Veteran, "veteran Apply affects the selected unit");
            Snapshot("unit-applied.png");
            ClickEditor("close");
            presentation.Cursor = city.Position;
            OpenEditor();
            objects.SelectedIndex = editor.Inspection!.Units.Count;
            Choose("Set shield stock"); ((TextBox)editor.Controls["value"]).Text = "31"; ClickEditor("apply");
            Require(runtime.World.Entities.Cities.At(city.Slot).ShieldBox == 31, "city shield draft commits through its mutation owner");
            Choose("Toggle objective"); ClickEditor("apply");
            Require(runtime.World.Entities.Cities.At(city.Slot).Flags.Objective, "city objective updates without normal gameplay effects");
            Choose("Set city size"); ((TextBox)editor.Controls["value"]).Text = "9";
            Snapshot("city-draft.png"); ClickEditor("close");
            Require(runtime.World.Entities.Cities.At(city.Slot).Size != 9, "closing editor discards an unaccepted city draft");
            OpenEditor(); objects.SelectedIndex = editor.Inspection!.Units.Count;
            Choose("Set shield stock"); ((TextBox)editor.Controls["value"]).Text = "72";
            // Disposable source slots exercise ambiguous names and invalidation through the production controls.
            var table = runtime.World.Entities.Cities;
            int end = table.End;
            var original = table.At(city.Slot);
            table.SetEnd(end + 2);
            for (int i = 0; i < 2; ++i)
            {
                table.Storage[end + i] = new()
                {
                    Token = new((uint)(40000 + i)),
                    Owner = original.Owner,
                    Name = "Twin",
                    Position = runtime.World.Map.Geometry.Coordinates(i),
                    Size = 2,
                    Improvements = default(ImprovementSet).With(i == 0 ? BuildingIds.Granary : BuildingIds.Temple)
                };
            }
            ClickEditor("reload");
            Choose("Copy improvements");
            var copies = (ComboBox)editor.Controls["source"];
            var twins = copies.Items.Cast<string>().Where(x => x.StartsWith("Twin · ", StringComparison.Ordinal)).ToArray();
            Require(twins.Length == 2 && twins[0] != twins[1], "duplicate city names display distinct source slots");
            copies.SelectedItem = twins[1];
            table.Storage[end + 1].Token = default;
            ClickEditor("apply");
            Require(table.At(city.Slot).Improvements == original.Improvements, "a vanished source never falls back to the other city of the same name");
            table.Storage[end + 1].Token = new(40001);
            ClickEditor("reload");
            Choose("Copy improvements");
            copies.SelectedItem = twins[1];
            ClickEditor("apply");
            var copied = table.At(city.Slot).Improvements;
            Require(editor.Inspection!.Cities.Single().Improvements.Contains(
                RuleText.Display(runtime.Process.Rules.Definitions.Improvements[BuildingIds.Temple].Identity.Name)),
                "refreshed city inspection names the copied improvement");
            Require(copied.Contains(BuildingIds.Temple) && !copied.Contains(BuildingIds.Granary)
                && copied.Contains(BuildingIds.Palace) == original.Improvements.Contains(BuildingIds.Palace),
                "selected second source supplies improvements while the destination keeps its palace status");
            Choose("Set shield stock");
            ((TextBox)editor.Controls["value"]).Text = "72";
            table.At(city.Slot).Token = default;
            ClickEditor("apply");
            Require(table.At(city.Slot).ShieldBox == 31, "disappearing destination refuses uncommitted changes");
            table.At(city.Slot) = original;
            table.Storage[end] = table.Storage[end + 1] = default;
            table.SetEnd(end);
            ClickEditor("reload");
            Choose("Set shield stock");
            ((TextBox)editor.Controls["value"]).Text = "72";
            var oldOwner = runtime.World.Entities.Cities.At(city.Slot).Owner;
            runtime.World.Entities.Cities.At(city.Slot).Owner = new(2);
            ClickEditor("apply");
            Require(runtime.World.Entities.Cities.At(city.Slot).ShieldBox == 31, "owner change rejects a stale graphical selection");
            runtime.World.Entities.Cities.At(city.Slot).Owner = oldOwner;
            ClickEditor("reload");
            ((ComboBox)editor.Controls["scope"]).SelectedIndex = 1;
            var civilizations = editor.GetLogicalDescendants().OfType<CivilizationEditorPanel>().Single();
            var civPicker = (ComboBox)editor.Controls["civilization.civilization"];
            civPicker.SelectedIndex = 1;
            var selectedCiv = civilizations.Inspection!.Civilizations[0];
            int selectedSlot = selectedCiv.Slot.Value;
            ChooseCivilization("Set treasury");
            ((TextBox)editor.Controls["civilization.value"]).Text = "30001";
            Require(runtime.World.Civilizations[selectedSlot].Gold == selectedCiv.Treasury, "civilization numeric draft has no effects before Apply");
            ClickEditor("civilization.cancel-draft");
            Require(runtime.World.Civilizations[selectedSlot].Gold == selectedCiv.Treasury, "cancelled civilization draft preserves treasury");
            ((TextBox)editor.Controls["civilization.value"]).Text = "30001"; ClickEditor("civilization.apply");
            Require(runtime.World.Civilizations[selectedSlot].Gold == 30000, "civilization Apply clamps treasury through the host");
            ChooseCivilization("Set treaties");
            ((ComboBox)editor.Controls["civilization.other"]).SelectedIndex = 1;
            int otherSlot = civilizations.Inspection!.Civilizations[1].Slot.Value;
            bool reverseEmbassy = runtime.World.Civilizations[otherSlot].Treaties[selectedSlot].Embassy;
            for (int flag = 0; flag < 7; ++flag) { ((CheckBox)editor.Controls["civilization.treaty-" + flag]).IsChecked = flag is 0 or 3 or 6; }
            Snapshot("civilization-treaty-draft.png");
            byte[] treatyDraft = NativeWorldRecordCodec.Encode(runtime.World);
            Resize(840, 640); Snapshot("civilization-treaty-small.png");
            Require(treatyDraft.AsSpan().SequenceEqual(NativeWorldRecordCodec.Encode(runtime.World)), "civilization draft resize preserves world state");
            Resize(1200, 850); ClickEditor("civilization.apply");
            Require(runtime.World.Civilizations[selectedSlot].Treaties[otherSlot].Alliance
                && runtime.World.Civilizations[otherSlot].Treaties[selectedSlot].Peace
                && runtime.World.Civilizations[selectedSlot].Treaties[otherSlot].Embassy
                && runtime.World.Civilizations[otherSlot].Treaties[selectedSlot].Embassy == reverseEmbassy,
                "treaty controls preserve cascades and unilateral embassy");
            bool female = runtime.World.Civilizations[selectedSlot].Flags.FemaleLeader;
            ChooseCivilization("Toggle leader gender"); ClickEditor("civilization.apply");
            Require(runtime.World.Civilizations[selectedSlot].Flags.FemaleLeader == !female
                && runtime.Process.Rules.Leaders[runtime.World.Civilizations[selectedSlot].Tribe].Female == !female,
                "gender control changes both civilization and tribe rules");
            var tribeLeader = runtime.Process.Rules.Leaders[runtime.World.Civilizations[selectedSlot].Tribe];
            tribeLeader.Plural = new("Inherited people"); tribeLeader.Adjective = new("Inherited");
            tribeLeader.Titles[0][0] = new("Before editor", true);
            runtime.World.Names[selectedSlot].Tribe = "Old local";
            byte[] beforeNameChoice = NativeWorldRecordCodec.Encode(runtime.World);
            byte[] beforeNameProcess = NativeProcessCodec.Encode(runtime.Process);
            ChooseCivilization("Edit names");
            Require(beforeNameChoice.AsSpan().SequenceEqual(NativeWorldRecordCodec.Encode(runtime.World))
                && beforeNameProcess.AsSpan().SequenceEqual(NativeProcessCodec.Encode(runtime.Process)), "selecting name editing does not commit its preparation");
            ClickEditor("civilization.apply");
            Require(runtime.World.Names[selectedSlot].Tribe == "Inherited people" && tribeLeader.Plural.Custom
                && !tribeLeader.Titles[0][0].Custom && tribeLeader.Titles[0][0].Text != "Before editor",
                "explicit name preparation materializes names and resets titles");
            ((TextBox)editor.Controls["civilization.plural-name"]).Text = "Cancelled people";
            ClickEditor("civilization.cancel-draft");
            Require(runtime.World.Names[selectedSlot].Tribe == "Inherited people" && tribeLeader.Plural.Custom
                && !tribeLeader.Titles[0][0].Custom, "name cancellation retains preparation but discards draft text");
            ChooseCivilization("Edit names"); ClickEditor("civilization.apply");
            ((TextBox)editor.Controls["civilization.leader-name"]).Text = new string('a', 24);
            string oldLeader = runtime.World.Names[selectedSlot].Leader;
            ClickEditor("civilization.apply");
            Require(runtime.World.Names[selectedSlot].Leader == oldLeader, "overlong name draft does not commit");
            string acceptedName = string.Concat(Enumerable.Repeat("𐐀", 23));
            ((TextBox)editor.Controls["civilization.leader-name"]).Text = acceptedName;
            ((TextBox)editor.Controls["civilization.plural-name"]).Text = "People 世界";
            ((TextBox)editor.Controls["civilization.adjective-name"]).Text = "Named";
            Require(string.IsNullOrEmpty(((TextBlock)editor.Controls["civilization.feedback"]).Text), "correcting a name draft clears its previous validation message");
            Snapshot("civilization-names-draft.png");
            byte[] beforeNameLayout = NativeWorldRecordCodec.Encode(runtime.World);
            byte[] beforeNameRules = NativeProcessCodec.Encode(runtime.Process);
            Resize(840, 640); ((ScrollViewer)editor.Child!).ScrollToEnd(); Dispatcher.UIThread.RunJobs(); Layout();
            Snapshot("civilization-names-small.png");
            var applyNames = editor.Controls["civilization.apply"];
            var applyPosition = applyNames.TranslatePoint(new(0, 0), view)!.Value;
            Require(applyPosition.Y >= 0 && applyPosition.Y + applyNames.Bounds.Height <= height,
                "name Apply control is reachable by scrolling the smaller window");
            Require(beforeNameLayout.AsSpan().SequenceEqual(NativeWorldRecordCodec.Encode(runtime.World))
                && beforeNameRules.AsSpan().SequenceEqual(NativeProcessCodec.Encode(runtime.Process)), "name draft resize preserves world and mutable rules");
            Resize(1200, 850); ClickEditor("civilization.apply");
            Require(runtime.World.Names[selectedSlot].Leader == acceptedName && runtime.World.Names[selectedSlot].Tribe == "People 世界"
                && runtime.World.Names[selectedSlot].Adjective == "Named", "name Apply accepts all three fields and 23 Unicode characters");
            ((ScrollViewer)editor.Child!).Offset = new(0, 0);
            ChooseCivilization("Set treasury"); ((TextBox)editor.Controls["civilization.value"]).Text = "999";
            var fresh = game.Editor.InspectCivilizations()!;
            game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, fresh.Revision, selectedCiv.Slot, 111));
            ClickEditor("civilization.apply");
            Require(runtime.World.Civilizations[selectedSlot].Gold == 111, "intervening published edit rejects a stale civilization draft");
            ClickEditor("civilization.reload");
            ((TextBox)editor.Controls["civilization.value"]).Text = "222";
            ClickEditor("close");
            Require(runtime.World.Civilizations[selectedSlot].Gold == 111 && civilizations.Inspection is null,
                "closing clears civilization observations and discards the draft");
            OpenEditor(); civPicker.SelectedIndex = 0;
            ((TextBox)editor.Controls["civilization.value"]).Text = "65540"; ClickEditor("civilization.apply");
            Require(runtime.World.Globals.Turn == 4, "world date control accepts a turn and stores its narrowed value");
            Snapshot("civilization-turn-applied.png");
            // S03 §3: real grant effects and retained command completion, through explicit controls.
            runtime.Process.Rules.Definitions.Advances[AdvanceIds.Gunpowder] =
                runtime.Process.Rules.Definitions.Advances[AdvanceIds.Gunpowder] with { Enabled = true };
            var human = game.Player.Identity.Observer;
            runtime.World.Civilizations[human.Value].Advances = runtime.World.Civilizations[human.Value].Advances.With(AdvanceIds.Gunpowder, false);
            runtime.World.Entities.Cities.At(city.Slot).Improvements = runtime.World.Entities.Cities.At(city.Slot).Improvements.With(BuildingIds.Barracks);
            ((ComboBox)editor.Controls["scope"]).SelectedIndex = 2;
            var technology = editor.GetLogicalDescendants().OfType<TechnologyEditorPanel>().Single();
            var technologyCiv = (ComboBox)editor.Controls["technology.civilization"];
            technologyCiv.SelectedIndex = game.Editor.InspectCivilizations()!.Civilizations.ToList().FindIndex(c => c.Slot == human);
            var advances = (ComboBox)editor.Controls["technology.advance"];
            advances.SelectedIndex = technology.Inspection!.Advances.ToList().FindIndex(a => a.Advance == AdvanceIds.Gunpowder);
            Require(technology.Inspection.Advances.Select(a => a.Advance).SequenceEqual(
                runtime.Process.Rules.Definitions.Advances.Select((a, i) => (a, i)).Where(x => x.a.Enabled).Select(x => x.i)),
                "technology chooser offers enabled advances in slot order");
            Require(advances.Items.Cast<string>().SequenceEqual(technology.Inspection.Advances.Select(a =>
                (a.Known ? "* " : a.MissingPrerequisites ? "− " : "") + a.Name)), "technology chooser distinguishes knowledge and missing prerequisites");
            var technologyDraft = NativeWorldRecordCodec.Encode(runtime.World);
            Resize(840, 640); Snapshot("technology-draft-small.png"); Resize(1200, 850);
            ClickEditor("technology.cancel-draft"); ClickEditor("close");
            Require(technology.Inspection is null && technologyDraft.AsSpan().SequenceEqual(NativeWorldRecordCodec.Encode(runtime.World)),
                "technology selection, resizing, cancelling and closing have no world effects");
            OpenEditor();
            technologyCiv.SelectedIndex = game.Editor.InspectCivilizations()!.Civilizations.ToList().FindIndex(c => c.Slot == human);
            advances.SelectedIndex = technology.Inspection!.Advances.ToList().FindIndex(a => a.Advance == AdvanceIds.Gunpowder);
            var technologyRevision = technology.Inspection.Revision;
            game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, technologyRevision, human, 123));
            ClickEditor("technology.apply");
            Require(!runtime.World.Civilizations[human.Value].Advances.Contains(AdvanceIds.Gunpowder)
                && technology.Inspection.Revision == technologyRevision
                && ((TextBlock)editor.Controls["technology.feedback"]).Text!.Contains("Reload"),
                "stale technology draft rejects without silently refreshing its revision");
            ClickEditor("technology.reload");
            advances.SelectedIndex = technology.Inspection!.Advances.ToList().FindIndex(a => a.Advance == AdvanceIds.Gunpowder);
            ClickEditor("technology.apply");
            Require(!technology.IsEffectivelyEnabled && !runtime.World.Civilizations[human.Value].Advances.Contains(AdvanceIds.Gunpowder),
                "accepted technology action queues once and disables repeat submission");
            FinishTechnology();
            Require(runtime.World.Civilizations[human.Value].Advances.Contains(AdvanceIds.Gunpowder)
                && !runtime.World.Entities.Cities.At(city.Slot).Improvements.Contains(BuildingIds.Barracks),
                "desktop grant runs real V03 knowledge and Barracks effects");
            Require(technology.Inspection!.Advances[advances.SelectedIndex].Advance == AdvanceIds.Gunpowder
                && (string)((Button)editor.Controls["technology.apply"]).Content! == "Remove selected technology",
                "completion refreshes knowledge while retaining the accepted advance");
            ClickEditor("technology.apply"); FinishTechnology();
            Require(!runtime.World.Civilizations[human.Value].Advances.Contains(AdvanceIds.Gunpowder)
                && !runtime.World.Entities.Cities.At(city.Slot).Improvements.Contains(BuildingIds.Barracks),
                "desktop removal clears knowledge without undoing grant effects");
            runtime.World.Globals.Turn = 0;
            runtime.World.Globals.WonderCity[WonderIds.GreatLibrary] = -1;
            runtime.World.Civilizations[human.Value].FutureTechs = 0;
            ClickEditor("technology.reload"); ClickEditor("technology.all"); FinishTechnology();
            Require(runtime.World.Civilizations[human.Value].FutureTechs == 1
                && technology.Inspection!.Advances.Where(a => a.Advance != 89).All(a => a.Known)
                && (string)((Button)editor.Controls["technology.all"]).Content! == "Remove all technologies",
                "bulk grant finishes all real children and refreshes its Future Tech toggle");
            Snapshot("technology-all-applied.png");
            ClickEditor("technology.all"); FinishTechnology();
            Require(runtime.World.Civilizations[human.Value].FutureTechs == 0
                && runtime.World.Civilizations[human.Value].NumAdvances == 1
                && technology.Inspection!.Advances.All(a => !a.Known), "bulk removal resets knowledge and the specified counters");
            void FinishTechnology()
            {
                for (int i = 0; i < 110 && !game.Editor.Status.Available; ++i) { view.Tick(); }
                view.Tick(); Layout();
                Require(game.Editor.Status.Available && technology.IsEffectivelyEnabled, "technology command settles through desktop pumping");
            }
            ClickEditor("mode");
            Require(technology.Inspection is null, "disabled editing clears technology observations");
            Require(civilizations.Inspection is null, "disabled editing clears civilization observations");
            Require(!game.Editor.Status.Enabled && game.Editor.Status.EverCheated && editor.Inspection is null,
                "disabling clears editor observations while retaining cheated history");
            ClickEditor("close"); view.Activate(); Layout();
            Require(owner.CanSaveNative == false && game.CanCaptureNativeOwner, "ordinary owner remains natively capturable without an editor binding");
            Snapshot("closed.png");
            window.Close();

            void Require(bool condition, string label)
            {
                if (!condition) { throw new InvalidOperationException(label); }
                checks.Add(label);
            }
            void RunCommand(CommandRequest request)
            {
                var result = game.Player.Submit(request);
                for (int i = 0; i < 100000 && !result.Status.Terminal(); ++i)
                {
                    if (result.Interaction is { } ask)
                    {
                        int reply = ask.Spec.TextInput?.SubmitChoice ?? ask.Spec.DefaultChoice ?? ask.Spec.Choices[0];
                        if (ask.Spec.TextInput is { } text) { game.Player.Reply(ask.Id, reply, text.InitialText); }
                        else { game.Player.Reply(ask.Id, reply); }
                    }
                    game.AdvanceOne();
                    result = game.Player.Result(result.Correlation.Command)!;
                }
                if (result.Status != CommandStatus.Completed) { throw new InvalidOperationException("Fixture command: " + result.Code); }
            }
            void Choose(string label)
            {
                var choices = (ComboBox)editor.Controls["operation"];
                choices.SelectedIndex = choices.Items.Cast<string>().ToList().IndexOf(label);
                if (choices.SelectedIndex < 0) { throw new InvalidOperationException("Missing editor option: " + label); }
            }
            void ChooseCivilization(string label)
            {
                var choices = (ComboBox)editor.Controls["civilization.operation"];
                choices.SelectedIndex = choices.Items.Cast<string>().ToList().IndexOf(label);
                if (choices.SelectedIndex < 0) { throw new InvalidOperationException("Missing civilization editor option: " + label); }
            }
            void ClickEditor(string id) => Click((Button)editor.Controls[id]);
            void Click(Button button)
            {
                if (!button.IsEffectivelyEnabled || !button.IsEffectivelyVisible) { throw new InvalidOperationException("Unavailable button: " + button.Content); }
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs(); Layout();
            }
            void Layout() { view.Measure(new(width, height)); view.Arrange(new(0, 0, width, height)); }
            void Resize(int nextWidth, int nextHeight)
            {
                width = nextWidth; height = nextHeight; window.Width = width; window.Height = height;
                // Native configure events need the platform loop, not just queued layout jobs.
                for (int i = 0; i < 20; ++i)
                {
                    using var stop = new CancellationTokenSource(50);
                    Dispatcher.UIThread.MainLoop(stop.Token);
                    if (Math.Abs(window.ClientSize.Width - width) < 1 && Math.Abs(window.ClientSize.Height - height) < 1) { break; }
                }
                if (Math.Abs(window.ClientSize.Width - width) >= 1 || Math.Abs(window.ClientSize.Height - height) >= 1)
                { throw new InvalidOperationException("Native window resize did not settle"); }
                Layout();
            }
            void Snapshot(string name)
            {
                view.InvalidateMeasure(); view.InvalidateArrange(); Layout(); Dispatcher.UIThread.RunJobs();
                using var bitmap = new RenderTargetBitmap(new(width, height), new(96, 96));
                bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
            }
        });
        TechnologyDecisions(atlas, fonts, output, checks);
        ResearchDecisions(atlas, fonts, output, checks);
        CompletionDecisions(atlas, fonts, output, checks);
        GovernmentDecisions(atlas, fonts, output, checks);
        ScenarioParameters(atlas, fonts, output, checks);
        ScenarioExport(atlas, fonts, output, checks);
        MapExport(atlas, fonts, output, checks);
        ScenarioMode(atlas, fonts, output, checks);
        NativeScenarioModePersistence(atlas, fonts, output, checks);
        TerrainEditing(atlas, fonts, output, checks);
        UnitCreationChoices(atlas, fonts, output, checks);
        UnitCreationContact(atlas, fonts, output, checks);
        DestructionChoices(atlas, fonts, output, checks);
        DestructionPrivate(atlas, fonts, output, checks);
        ControlEditing(atlas, fonts, output, checks);
        File.WriteAllText(Path.Combine(output, "desktop-editor.json"), JsonSerializer.Serialize(new { passed = true, checks }));
        File.WriteAllText(Path.Combine(output, "desktop-editor.identity.json"),
            ApplicationIdentity.Read(typeof(DesktopEditorChecks).Assembly, typeof(FoundationSuite).Assembly,
                typeof(DesktopHost).Assembly, typeof(OpenCiv2.IO.Native.ClassicStorage).Assembly, typeof(OpenCiv2.Platform.Native.ClassicGameplayResources).Assembly));
    }
    private sealed class CreationEffects : IUnitCreationEffects
    {
        public void RevealSurroundings(int slot, bool allowContact) { }
        public void Notice(UnitCreationNotice notice) { }
        public void SynchronizeCreation() { }
    }
}
