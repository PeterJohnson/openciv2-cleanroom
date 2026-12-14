using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S03 desktop drafts over a separately issued host editor port.</summary>
internal sealed partial class WorldEditorView : Border
{
    private readonly IWorldEditor editor;
    private readonly Action changed;
    private readonly Action closed;
    private readonly TextBlock title = new()
    {
        FontFamily = DesktopTheme.Display,
        FontSize = 21,
        FontWeight = FontWeight.Bold,
        Foreground = DesktopTheme.Gold,
        VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.Wrap
    };
    private readonly ScrollViewer content;
    private bool modeOnly, placing, choosingObserver;
    private DesktopWorldEditorAction? activeAction;
    private DesktopEditorSection? classicSection;
    internal ScrollViewer EditorScroll => content;
    private bool SingleAction => classicSection is not null || ObjectEdit || modeOnly || placing || choosingObserver || activeAction is
        DesktopWorldEditorAction.ScenarioMode or DesktopWorldEditorAction.SaveScenario or
        DesktopWorldEditorAction.ScenarioParameters or DesktopWorldEditorAction.Civilization or DesktopWorldEditorAction.Turn or DesktopWorldEditorAction.Money or DesktopWorldEditorAction.Government or
        DesktopWorldEditorAction.Terrain or DesktopWorldEditorAction.DestroyCivilization or
        DesktopWorldEditorAction.CompleteResearch or DesktopWorldEditorAction.Technologies;
    internal EditorTechnology? Technology => technologies.IsEffectivelyVisible ? technologies.Selection : null;
    internal string? ScenarioDetails => scenario.IsEffectivelyVisible ? ((TextBlock)scenario.Controls["details"]).Text : null;
    internal string? ActionStatus => activeAction == DesktopWorldEditorAction.SaveScenario ? feedback.Text
        : activeAction == DesktopWorldEditorAction.ScenarioMode && scenarioMode is not null
        ? ((TextBlock)scenarioMode.Controls["feedback"]).Text
        : scenario.IsEffectivelyVisible ? ((TextBlock)scenario.Controls["feedback"]).Text
        : ObjectEdit ? feedback.Text
        : technologies.IsEffectivelyVisible ? ((TextBlock)technologies.Controls["feedback"]).Text
        : civilizations.IsEffectivelyVisible
        ? ((TextBlock)civilizations.Controls["feedback"]).Text
        : terrain.IsEffectivelyVisible ? ((TextBlock)terrain.Controls["feedback"]).Text
        : destruction.IsEffectivelyVisible ? destruction.Warning ?? ((TextBlock)destruction.Controls["feedback"]).Text : null;
    internal void ResetTerrain() => terrain.ResetFeatures();
    internal bool RepeatTerrain(MapPoint point) => terrain.TryRepeat(point);
    internal EditorTerrainFeatures? TerrainFeatures => terrain.IsEffectivelyVisible ? terrain.Applied : null;
    internal string? TribeDetails => tribeRules is { Open: true, IsEffectivelyVisible: true }
        ? ((TextBlock)tribeRules.Controls["leaders"]).Text + " " + ((TextBlock)tribeRules.Controls["city-list"]).Text : null;
    internal string? CivilizationDetails => civilizations.IsEffectivelyVisible
        ? ((TextBlock)civilizations.Controls["details"]).Text : null;
    internal string CreationFeedback => ((TextBlock)creation.Controls["feedback"]).Text ?? "";
    internal int? TypeCount => creation.Inspection?.Types.Count;
    private string? modeNotice;
    internal bool Confirming => confirmation.IsVisible && IsVisible;
    internal string Heading => title.Text ?? "";
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ListBox stack = new() { MaxHeight = 108, IsVisible = false };
    private readonly WrapPanel actions = new() { IsVisible = false };
    private readonly TextBlock objectTitle = new();
    private bool ObjectEdit => activeAction is DesktopWorldEditorAction.Unit or DesktopWorldEditorAction.City;
    internal string? ObjectDetails => IsEffectivelyVisible && ObjectEdit ? details.Text : null;
    private readonly ComboBox objects = new() { MinWidth = 320 };
    private readonly ComboBox operation = new() { MinWidth = 320 };
    private readonly TextBox value = new() { PlaceholderText = "Value", IsUndoEnabled = false };
    private readonly ComboBox source = new() { MinWidth = 320 };
    private readonly ComboBox cargo = new() { MinWidth = 320 };
    private readonly StackPanel fields = new() { Spacing = 12 };
    private readonly ComboBox scope = new() { ItemsSource = new[] { "Tile objects", "Civilizations and turn", "Technologies and research", "Scenario parameters", "Terrain and features", "Create units", "Destroy units or civilization", "Human control and map view" }, SelectedIndex = 0 };
    private readonly CivilizationEditorPanel civilizations;
    private readonly TechnologyEditorPanel technologies;
    private readonly ScenarioEditorPanel scenario;
    private readonly TerrainEditorPanel terrain;
    private readonly UnitCreationEditorPanel creation;
    private readonly DestructionEditorPanel destruction;
    private readonly ControlEditorPanel control;
    private readonly ScenarioModePanel? scenarioMode;
    private readonly IScenarioModeEditor? scenarioModePort;
    private readonly EventEditorPanel? events;
    private readonly AdvanceRuleEditorPanel? rules;
    private readonly int ruleScope = -1;
    private readonly CosmicRuleEditorPanel? cosmicRules;
    private readonly int cosmicRuleScope = -1;
    private readonly RuleAssetImportPanel? cityImages;
    private readonly int cityImageScope = -1;
    private readonly TribeRuleEditorPanel? tribeRules;
    private readonly int tribeRuleScope = -1;
    private readonly TerrainRuleEditorPanel? terrainRules;
    private readonly int terrainRuleScope = -1;
    private readonly UnitRuleEditorPanel? unitRules;
    private readonly int unitRuleScope = -1;
    private readonly ImprovementRuleEditorPanel? improvements;
    private readonly int improvementScope = -1;
    private readonly StackPanel confirmation = new() { Spacing = 8, IsVisible = false };
    private readonly TextBlock confirmationText = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button toggle, apply, reload;
    private readonly Button? exportScenario, exportMap, exportPackage;
    private readonly Action? saveScenario;
    private WorldEditorTile? tile;
    private MapPoint position;
    private WorldEditKind[] operations = [];
    private EditorCityOption?[] sources = [];
    private bool updating;
    private readonly Dictionary<string, Control> controls = [];
    public Dictionary<string, Control> Controls
    {
        get
        {
            foreach (string key in controls.Keys.Where(k => k.StartsWith("events.", StringComparison.Ordinal)).ToArray())
            { controls.Remove(key); }
            if (events is not null)
            { foreach (var item in events.Controls) { controls.Add("events." + item.Key, item.Value); } }
            return controls;
        }
    }
    internal WorldEditorTile? Inspection => tile;
    internal bool ContentSessionOpen => events?.Open == true || rules?.Open == true || improvements?.Open == true || unitRules?.Open == true || terrainRules?.Open == true || tribeRules?.Open == true || cosmicRules?.Open == true;

    public WorldEditorView(IWorldEditor editor, Action changed, Action closed, Action<CommandId> follow, Action? export = null, IScenarioModeEditor? scenarioModeEditor = null, IEventWorldEditor? eventEditor = null, IAdvanceRuleEditor? ruleEditor = null, IImprovementRuleEditor? improvementEditor = null, IUnitRuleEditor? unitRuleEditor = null, ITerrainRuleEditor? terrainRuleEditor = null, ITribeRuleEditor? tribeRuleEditor = null, ICosmicRuleEditor? cosmicRuleEditor = null, IUnitSoundEditor? unitSoundEditor = null, IUnitAssetImporter? unitAssetImporter = null, IRuleAssetImporter? ruleAssetImporter = null, RuleIconSource? icons = null, IClassicAssetPicker? cityAssetPicker = null, Action? exportMap = null, Action? exportPackage = null, Map.MapControl? eventMap = null)
    {
        this.editor = editor;
        this.changed = changed;
        this.closed = closed;
        saveScenario = export;
        scenarioModePort = scenarioModeEditor;
        civilizations = new(editor, () => { Load(); changed(); }, follow);
        technologies = new(editor, follow, changed);
        scenario = new(editor, changed);
        terrain = new(editor, changed, icons);
        creation = new(editor, follow, changed, icons);
        destruction = new(editor, follow, changed);
        control = new(editor, changed, Close);
        foreach (var item in control.Controls)
        { Controls.Add("control." + item.Key, item.Value); }
        foreach (var control in destruction.Controls)
        { Controls.Add("destruction." + control.Key, control.Value); }
        foreach (var control in creation.Controls)
        { Controls.Add("creation." + control.Key, control.Value); }
        foreach (var control in terrain.Controls)
        {
            Controls.Add("terrain." + control.Key, control.Value);
        }

        if (eventEditor is not null)
        {
            scope.ItemsSource = new[] { "Tile objects", "Civilizations and turn", "Technologies and research", "Scenario parameters", "Terrain and features", "Create units", "Destroy units or civilization", "Human control and map view", "Events" };
            events = new(eventEditor, () => { Refresh(); changed(); }, eventMap);
        }
        if (ruleEditor is not null)
        {
            var choices = ((IEnumerable<string>)scope.ItemsSource!).ToArray();
            ruleScope = choices.Length;
            scope.ItemsSource = choices.Append("Technology rules").ToArray();
            rules = new(ruleEditor, () => { Refresh(); changed(); }, ruleAssetImporter, iconSource: icons);
            foreach (var item in rules.Controls)
            { controls.Add("rule-technology." + item.Key, item.Value); }
        }
        if (improvementEditor is not null)
        {
            var choices = ((IEnumerable<string>)scope.ItemsSource!).ToArray();
            improvementScope = choices.Length;
            scope.ItemsSource = choices.Append("Improvement and wonder rules").ToArray();
            improvements = new(improvementEditor, () => { Refresh(); changed(); }, ruleAssetImporter, iconSource: icons);
            foreach (var item in improvements.Controls)
            { controls.Add("rule-improvement." + item.Key, item.Value); }
        }
        if (unitRuleEditor is not null)
        {
            var choices = ((IEnumerable<string>)scope.ItemsSource!).ToArray();
            unitRuleScope = choices.Length;
            scope.ItemsSource = choices.Append("Unit rules").ToArray();
            unitRules = new(unitRuleEditor, () => { Refresh(); changed(); }, unitSoundEditor, assetPort: unitAssetImporter, icons: icons);
            foreach (var item in unitRules.Controls)
            { controls.Add("rule-unit." + item.Key, item.Value); }
        }
        if (terrainRuleEditor is not null)
        {
            var choices = ((IEnumerable<string>)scope.ItemsSource!).ToArray();
            terrainRuleScope = choices.Length;
            scope.ItemsSource = choices.Append("Terrain rules").ToArray();
            terrainRules = new(terrainRuleEditor, () => { Refresh(); changed(); }, ruleAssetImporter, icons: icons);
            foreach (var item in terrainRules.Controls)
            { controls.Add("rule-terrain." + item.Key, item.Value); }
        }
        if (tribeRuleEditor is not null)
        {
            var choices = ((IEnumerable<string>)scope.ItemsSource!).ToArray();
            tribeRuleScope = choices.Length;
            scope.ItemsSource = choices.Append("Tribe rules").ToArray();
            tribeRules = new(tribeRuleEditor, () => { Refresh(); changed(); }, icons);
            foreach (var item in tribeRules.Controls)
            { controls.Add("rule-tribe." + item.Key, item.Value); }
        }
        if (cosmicRuleEditor is not null)
        {
            var choices = ((IEnumerable<string>)scope.ItemsSource!).ToArray();
            cosmicRuleScope = choices.Length;
            scope.ItemsSource = choices.Append("Cosmic rules").ToArray();
            cosmicRules = new(cosmicRuleEditor, () => { Refresh(); changed(); });
            foreach (var item in cosmicRules.Controls)
            { controls.Add("rule-cosmic." + item.Key, item.Value); }
        }
        if (ruleAssetImporter is not null)
        {
            var choices = ((IEnumerable<string>)scope.ItemsSource!).ToArray();
            cityImageScope = choices.Length;
            scope.ItemsSource = choices.Append("City graphics").ToArray();
            cityImages = new(ruleAssetImporter, cityAssetPicker ?? new AvaloniaAssetPicker(() => TopLevel.GetTopLevel(this)),
                () => editor.InspectScenario() is { } view ? new(RuleAssetParent.City, view.Revision, 0, 0) : null,
                () => { Refresh(); changed(); }, () =>
                {
                    if (classicSection == DesktopEditorSection.Cities)
                    { Close(); }
                    else
                    { scope.SelectedIndex = 0; }
                }, "city-graphics", icons);
            foreach (var item in cityImages.Controls)
            { controls.Add("city-images." + item.Key, item.Value); }
        }
        if (scenarioModeEditor is not null)
        {
            scenarioMode = new(scenarioModeEditor, finished => { if (finished) { Load(); } else { Refresh(); } changed(); });
            foreach (var control in scenarioMode.Controls)
            {
                Controls.Add("scenario-mode." + control.Key, control.Value);
            }
        }
        foreach (var control in scenario.Controls)
        { Controls.Add("scenario." + control.Key, control.Value); }
        foreach (var control in technologies.Controls)
        { Controls.Add("technology." + control.Key, control.Value); }
        foreach (var control in civilizations.Controls)
        { Controls.Add("civilization." + control.Key, control.Value); }
        IsVisible = false;
        Background = DesktopTheme.Gradient("#FFF8E6", "#EFDAB0");
        BorderBrush = DesktopTheme.Gold;
        BorderThickness = new(3);
        BoxShadow = BoxShadows.Parse("4 7 15 1 #770B101C");
        Padding = new(14);
        Margin = new(18);
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        var header = new DockPanel { Background = DesktopTheme.Ink, Margin = new(0, 0, 0, 3) };
        title.Margin = new(10, 7);
        DesktopTheme.HighlightRows(header);
        var close = Make("close", "Close editor", Close);
        close.Background = DesktopTheme.Gold;
        close.Foreground = DesktopTheme.Ink;
        close.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(title);
        toggle = Make("mode", "Enable editing…", Toggle);
        Add("state", state);
        Add("warning", confirmationText);
        confirmation.Children.Add(confirmationText);
        confirmation.Children.Add(new WrapPanel
        {
            Children =
        {
            Make("confirm", "Enable editing", ConfirmMode),
            Make("decline", "Cancel", () =>
            {
                if (modeOnly) { Close(); return; }
                confirmation.IsVisible = false;
                Refresh();
            })
        }
        });
        Add("object", objects);
        Add("operation", operation);
        Add("value", value);
        Add("source", source);
        Add("cargo", cargo);
        Add("scope", scope);
        Add("stack", stack);
        Add("actions", actions);
        fields.Children.Add(objectTitle);
        fields.Children.Add(stack);
        stack.SelectionChanged += (_, _) =>
        {
            if (!updating && stack.IsVisible && stack.SelectedIndex >= 0)
            { objects.SelectedIndex = stack.SelectedIndex; }
        };
        fields.Children.Add(objects);
        fields.Children.Add(details);
        fields.Children.Add(operation);
        fields.Children.Add(actions);
        fields.Children.Add(value);
        fields.Children.Add(source);
        fields.Children.Add(cargo);
        apply = Make("apply", "Apply", Apply);
        if (icons?.HasAtlas == true)
        { DecorateTools(icons); }
        reload = Make("reload", "Reload tile", Load);
        fields.Children.Add(new WrapPanel { Children = { apply, Make("cancel-draft", "Cancel draft", Load), reload } });
        content = new ScrollViewer
        {
            Padding = new(0, 0, 12, 0),
            Content = new StackPanel
            {
                Spacing = 16,
                Children =
            { state, toggle, confirmation, scope, fields, civilizations, technologies, scenario, terrain, creation, destruction, control, feedback }
            }
        };
        var body = (StackPanel)content.Content;
        DockPanel.SetDock(header, Dock.Top);
        Child = new DockPanel { Children = { header, content } };
        if (events is not null)
        { body.Children.Add(events); }
        if (rules is not null)
        { body.Children.Add(rules); }
        if (improvements is not null)
        { body.Children.Add(improvements); }
        if (unitRules is not null)
        { body.Children.Add(unitRules); }
        if (terrainRules is not null)
        { body.Children.Add(terrainRules); }
        if (tribeRules is not null)
        { body.Children.Add(tribeRules); }
        if (cosmicRules is not null)
        { body.Children.Add(cosmicRules); }
        if (cityImages is not null)
        { body.Children.Add(cityImages); }
        if (scenarioMode is not null)
        {
            body.Children.Insert(2, scenarioMode);
        }

        if (export is not null)
        {
            exportScenario = Make("export-scenario", "Save as scenario…", export);
            scenario.Children.Add(new TextBlock { Text = "Classic scenario export writes the world. Distribute rules, events and assets separately.", TextWrapping = TextWrapping.Wrap });
            scenario.Children.Add(exportScenario);
        }
        if (exportPackage is not null)
        {
            this.exportPackage = Make("export-package", "Export current-world package…", exportPackage);
            scenario.Children.Add(new TextBlock { Text = "Start a new scenario from this world with accepted rule and event edits, current scenario variables as defaults, and supported graphics and sounds. Events start fresh and scripts require new consent. Use Save to resume play.", TextWrapping = TextWrapping.Wrap });
            scenario.Children.Add(this.exportPackage);
        }
        if (exportMap is not null)
        {
            this.exportMap = Make("export-map", "Save map…", exportMap);
            scenario.Children.Add(new TextBlock { Text = "Classic maps contain terrain and starting positions. New-game setup clears units, cities and ownership.", TextWrapping = TextWrapping.Wrap });
            scenario.Children.Add(this.exportMap);
        }
        KeyDown += (_, e) =>
        {
            if (IsVisible && e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && events?.CancelPick() == true)
            { e.Handled = true; return; }
            if (IsVisible && SingleAction && e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
            { e.Handled = true; Close(); }
        };
        objects.SelectionChanged += (_, _) =>
        {
            if (!updating)
            {
                feedback.Text = "";
                ChooseObject();
            }
        };
        operation.SelectionChanged += (_, _) =>
        {
            if (!updating)
            {
                feedback.Text = "";
                ChooseOperation();
            }
        };
        value.TextChanging += (_, _) => feedback.Text = "";
        source.SelectionChanged += (_, _) => feedback.Text = "";
        cargo.SelectionChanged += (_, _) => feedback.Text = "";
        scope.SelectionChanged += (_, _) => { if (!updating) { Load(); } };
    }

    private void Add(string id, Control control)
    {
        Controls.Add(id, control);
        AutomationProperties.SetAutomationId(control, "world-editor." + id);
    }
    private Button Make(string id, string label, Action action)
    {
        var button = new Button { Content = label, Margin = new(0, 0, 8, 0) };
        Add(id, button);
        button.Click += (_, _) => action();
        return button;
    }
    private int SectionIndex(DesktopEditorSection section) => section switch
    {
        DesktopEditorSection.Advances => ruleScope,
        DesktopEditorSection.Cities => cityImageScope,
        DesktopEditorSection.Effects => cosmicRuleScope,
        DesktopEditorSection.Improvements => improvementScope,
        DesktopEditorSection.Terrain => terrainRuleScope,
        DesktopEditorSection.Tribes => tribeRuleScope,
        DesktopEditorSection.Units => unitRuleScope,
        DesktopEditorSection.Events => events is null ? -1 : 8,
        _ => -1
    };
    // P05 menu admission, separate from S04's Begin/Finish ownership checks.
    internal bool CanOpenClassicSection(DesktopEditorSection section) => !IsVisible
        && SectionIndex(section) >= 0 && editor.Status is { Available: true, Enabled: true }
        && scenarioModePort?.Inspect() is { Scenario: true, Editing: true } mode && mode.Directory != mode.Home;

    public void Open(MapPoint point, bool controlOnly = false, DesktopEditorSection? section = null, DesktopWorldEditorAction? action = null)
    {
        position = point;
        modeOnly = action == DesktopWorldEditorAction.Toggle;
        placing = action == DesktopWorldEditorAction.CreateUnit;
        choosingObserver = action is DesktopWorldEditorAction.Human or DesktopWorldEditorAction.Reveal;
        classicSection = section;
        activeAction = action;
        actions.IsVisible = ObjectEdit;
        objects.IsVisible = operation.IsVisible = !ObjectEdit;
        fields.Spacing = ObjectEdit ? 7 : 12;
        objectTitle.Text = ObjectEdit ? $"At {point.X}, {point.Y}" : "Object on this tile";
        objectTitle.FontWeight = ObjectEdit ? FontWeight.Bold : FontWeight.Normal;
        scenario.ParametersOnly = action == DesktopWorldEditorAction.ScenarioParameters;
        civilizations.SelectForm(action);
        technologies.SelectForm(action);
        destruction.SelectForm(action);
        control.QuickChoice = choosingObserver;
        modeNotice = null;
        MaxWidth = section is not null ? 940 : scenario.ParametersOnly ? 825 : modeOnly ? 482 : choosingObserver ? 530 : SingleAction && !placing ? 580 : 844;
        VerticalAlignment = SingleAction && section is null ? VerticalAlignment.Center : VerticalAlignment.Stretch;
        content.Offset = default;
        if (scenarioMode is not null)
        { scenarioMode.IsVisible = !modeOnly; }
        toggle.IsVisible = !SingleAction;
        state.IsVisible = modeOnly || !SingleAction;
        feedback.IsVisible = state.IsVisible || ObjectEdit || action == DesktopWorldEditorAction.SaveScenario;
        title.Text = action switch
        {
            DesktopWorldEditorAction.Reveal => "Reveal map",
            DesktopWorldEditorAction.Human => "Choose human player",
            DesktopWorldEditorAction.CompleteResearch => "Complete research",
            DesktopWorldEditorAction.Technologies => "Edit technologies",
            DesktopWorldEditorAction.Turn => "Set game year",
            DesktopWorldEditorAction.Money => "Change money",
            DesktopWorldEditorAction.Government => "Force government",
            DesktopWorldEditorAction.ScenarioMode => "Scenario mode",
            DesktopWorldEditorAction.SaveScenario => "Save classic scenario",
            DesktopWorldEditorAction.ScenarioParameters => "Scenario parameters",
            DesktopWorldEditorAction.Civilization => "Edit ruler",
            DesktopWorldEditorAction.DestroyCivilization => "Destroy civilization",
            DesktopWorldEditorAction.Terrain => "Change terrain",
            DesktopWorldEditorAction.Unit => "Edit unit",
            DesktopWorldEditorAction.City => "Edit city",
            DesktopWorldEditorAction.Toggle => "Cheat mode",
            DesktopWorldEditorAction.CreateUnit => "Create unit",
            _ => $"World editor · {point.X}, {point.Y}"
        };
        feedback.Text = "";
        confirmation.IsVisible = false;
        IsVisible = true;
        if (action is { } intent)
        { updating = true; scope.SelectedIndex = ActionScope(intent); updating = false; }
        else if (controlOnly)
        { updating = true; scope.SelectedIndex = 7; updating = false; }
        else if (section is { } selected)
        {
            updating = true;
            scope.SelectedIndex = SectionIndex(selected);
            updating = false;
            title.Text = scope.SelectedItem?.ToString() ?? "Scenario editor";
        }
        Load();
        if (action is { } opened)
        { SelectClassicAction(opened); }
        if (SingleAction && IsVisible)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (SingleAction && IsEffectivelyVisible && !IsKeyboardFocusWithin)
                {
                    if (classicSection is not null && Controls.FirstOrDefault(pair =>
                        pair.Key.EndsWith(".begin", StringComparison.Ordinal) && pair.Value.IsEffectivelyVisible
                        && pair.Value.IsEffectivelyEnabled).Value is { } begin)
                    {
                        begin.Focus(NavigationMethod.Directional);
                        return;
                    }

                    string focus = activeAction switch
                    {
                        DesktopWorldEditorAction.Turn or DesktopWorldEditorAction.Money => "civilization.value",
                        DesktopWorldEditorAction.Government => "civilization.government",
                        DesktopWorldEditorAction.ScenarioParameters => "scenario.list",
                        DesktopWorldEditorAction.Civilization => "civilization.roster",
                        DesktopWorldEditorAction.CompleteResearch => "technology.complete-research",
                        DesktopWorldEditorAction.Technologies => "technology.knowledge",
                        DesktopWorldEditorAction.Unit when stack.IsVisible => "stack",
                        DesktopWorldEditorAction.Unit or DesktopWorldEditorAction.City => "close",
                        DesktopWorldEditorAction.DestroyCivilization => "destruction.roster",
                        DesktopWorldEditorAction.Terrain => Controls["terrain.chain"].IsEnabled ? "terrain.chain" : "terrain.terrain",
                        DesktopWorldEditorAction.Reveal or DesktopWorldEditorAction.Human => "control.roster",
                        DesktopWorldEditorAction.CreateUnit => "creation.type",
                        _ => Confirming ? "decline" : "close"
                    };
                    Controls[focus].Focus();
                }
            }, Avalonia.Threading.DispatcherPriority.Input);
        }
    }
    internal bool CancelFocusedAction()
    {
        if (IsEffectivelyVisible && IsEffectivelyEnabled && events?.CancelPick() == true)
        { return true; }
        if (!SingleAction || !IsEffectivelyVisible || !IsEffectivelyEnabled
            || Controls.Values.OfType<ComboBox>().Any(c => c.IsDropDownOpen))
        { return false; }
        Close();
        return true;
    }
    private void Close()
    {
        if (events?.Open == true)
        { events.Cancel(); }
        if (rules?.Open == true)
        { rules.Cancel(); }
        if (improvements?.Open == true)
        { improvements.Cancel(); }
        if (unitRules?.Open == true)
        { unitRules.Cancel(); }
        if (terrainRules?.Open == true)
        { terrainRules.Cancel(); }
        if (tribeRules?.Open == true)
        { tribeRules.Cancel(); }
        if (cosmicRules?.Open == true)
        { cosmicRules.Cancel(); }
        IsVisible = false;
        cityImages?.Clear();
        tile = null;
        civilizations.Clear();
        technologies.Clear();
        scenario.Clear();
        scenarioMode?.Clear();
        terrain.Clear();
        creation.Clear();
        destruction.Clear();
        control.Clear();
        stack.ItemsSource = null;
        actions.Children.Clear();
        objects.ItemsSource = null;
        source.ItemsSource = null;
        value.Text = "";
        closed();
    }
    public void Refresh(CommandUpdate? command = null)
    {
        if (!IsVisible)
        {
            return;
        }
        civilizations.Refresh(command);
        technologies.Refresh(command);
        creation.Refresh(command);
        destruction.Refresh(command);
        var status = editor.Status;
        if (!status.ControlAvailable || status.Enabled || status.EverCheated || status.PasswordCount != 0)
        { confirmation.IsVisible = false; }
        events?.Refresh(status.Available && status.Enabled);
        if (events is not null)
        { events.IsVisible = status.Enabled && scope.SelectedIndex == 8; }
        rules?.Refresh(status.Available && status.Enabled);
        if (rules is not null)
        { rules.IsVisible = status.Enabled && scope.SelectedIndex == ruleScope; }
        improvements?.Refresh(status.Available && status.Enabled);
        if (improvements is not null)
        { improvements.IsVisible = status.Enabled && scope.SelectedIndex == improvementScope; }
        unitRules?.Refresh(status.Available && status.Enabled);
        if (unitRules is not null)
        { unitRules.IsVisible = status.Enabled && scope.SelectedIndex == unitRuleScope; }
        terrainRules?.Refresh(status.Available && status.Enabled);
        if (terrainRules is not null)
        { terrainRules.IsVisible = status.Enabled && scope.SelectedIndex == terrainRuleScope; }
        tribeRules?.Refresh(status.Available && status.Enabled);
        if (tribeRules is not null)
        { tribeRules.IsVisible = status.Enabled && scope.SelectedIndex == tribeRuleScope; }
        cosmicRules?.Refresh(status.Available && status.Enabled);
        if (cosmicRules is not null)
        { cosmicRules.IsVisible = status.Enabled && scope.SelectedIndex == cosmicRuleScope; }
        if (cityImages is not null)
        {
            cityImages.IsVisible = status.Enabled && scope.SelectedIndex == cityImageScope;
            cityImages.IsEnabled = status.Available && status.Enabled;
        }
        scenarioMode?.Refresh();
        if (scenarioMode is not null)
        {
            scenarioMode.IsEnabled = status.Available && !confirmation.IsVisible;
        }

        ((Button)Controls["close"]).Content = ContentSessionOpen ? "Cancel editing" : "Close editor";
        bool modeDraft = scenarioMode?.HasDraft == true;
        state.Text = status.PasswordCount == 1 ? "The editing-mode toggle is blocked while 1 civilization password is set."
            : status.PasswordCount > 1 ? $"The editing-mode toggle is blocked while {status.PasswordCount} civilization passwords are set."
            : status.Enabled ? "Editing is enabled. Use the action buttons to apply changes."
            : "Editing is disabled. Enable it to inspect and edit the world.";
        if (!status.Available && status.ControlAvailable)
        { state.Text += " Play is paused between rounds. Human control and map view can be changed here."; }
        else if (!status.Available && !ContentSessionOpen)
        {
            state.Text += " Wait for the current game operation to finish.";
        }
        if (classicSection is { } section && section != DesktopEditorSection.Cities)
        {
            // An explicit Begin acquires the draft. Give the working panel the
            // full available height only while the session owns it.
            bool intro = !ContentSessionOpen;
            MaxWidth = intro ? 520 : 940;
            VerticalAlignment = intro ? VerticalAlignment.Center : VerticalAlignment.Stretch;
            state.IsVisible = intro;
            if (intro && status.Available)
            {
                state.Text = section switch
                {
                    DesktopEditorSection.Advances => "Choose an advance to review its prerequisites, era and dependencies.",
                    DesktopEditorSection.Effects => "Review the current rule values and their allowed ranges.",
                    DesktopEditorSection.Improvements => "Choose a building or wonder to review its cost and technology requirements.",
                    DesktopEditorSection.Terrain => "Review terrain yields, improvements and map artwork.",
                    DesktopEditorSection.Tribes => "Choose a civilization to review its rulers, names and cities.",
                    DesktopEditorSection.Units => "Choose a unit to review its abilities, artwork and sounds.",
                    DesktopEditorSection.Events => "Review the scenario’s triggers and the order of their actions.",
                    _ => ""
                };
            }
        }
        toggle.Content = status.Enabled ? "Disable editing" : "Enable editing…";
        toggle.IsEnabled = status.ControlAvailable && status.PasswordCount == 0 && !confirmation.IsVisible && !modeDraft;
        confirmation.IsEnabled = status.ControlAvailable;
        if (modeOnly)
        {
            if (scenarioMode is not null)
            { scenarioMode.IsVisible = false; }
            if (status.PasswordCount == 0)
            { state.Text = modeNotice ?? (confirmation.IsVisible ? "This choice affects the entire game." : "Cheat mode is unavailable."); }
        }
        if (SingleAction && scenarioMode is not null)
        { scenarioMode.IsVisible = activeAction == DesktopWorldEditorAction.ScenarioMode; }
        scope.IsVisible = !SingleAction && status.Enabled;
        scope.IsEnabled = status.Available && !confirmation.IsVisible && !modeDraft;
        control.IsVisible = status.Enabled && scope.SelectedIndex == 7;
        control.IsEnabled = status.ControlAvailable && !confirmation.IsVisible && !modeDraft;
        fields.IsVisible = (!SingleAction || ObjectEdit) && status.Enabled && scope.SelectedIndex == 0;
        civilizations.IsVisible = status.Enabled && scope.SelectedIndex == 1;
        civilizations.IsEnabled = status.Available && !confirmation.IsVisible && !modeDraft;
        technologies.IsVisible = status.Enabled && scope.SelectedIndex == 2;
        technologies.IsEnabled = status.Available && !confirmation.IsVisible && !modeDraft;
        destruction.IsVisible = status.Enabled && scope.SelectedIndex == 6;
        destruction.IsEnabled = status.Available && !confirmation.IsVisible && !modeDraft;
        creation.IsVisible = status.Enabled && scope.SelectedIndex == 5;
        creation.IsEnabled = status.Available && !confirmation.IsVisible && !modeDraft;
        terrain.IsVisible = status.Enabled && scope.SelectedIndex == 4;
        terrain.IsEnabled = status.Available && !confirmation.IsVisible && !modeDraft;
        scenario.IsVisible = status.Enabled && scope.SelectedIndex == 3;
        scenario.IsEnabled = status.Available && !confirmation.IsVisible && !modeDraft;
        fields.IsEnabled = status.Available && !confirmation.IsVisible && !modeDraft;
        apply.IsEnabled = operations.Length != 0 && objects.SelectedIndex >= 0;
        reload.IsEnabled = status.Available;
        if (exportScenario is not null)
        {
            exportScenario.IsEnabled = status.Available && status.Enabled;
        }
        if (exportPackage is not null)
        { exportPackage.IsEnabled = status.Available && status.Enabled; }
        if (exportMap is not null)
        { exportMap.IsEnabled = status.Available && status.Enabled; }
    }
    internal void ShowExportResult(string text) => feedback.Text = text;
    private void ConfirmMode()
    {
        if (!IsVisible || !confirmation.IsVisible || editor.Status is not
            { ControlAvailable: true, Enabled: false, EverCheated: false, PasswordCount: 0 })
        { Refresh(); return; }
        Commit(new(WorldEditKind.ToggleMode, 1));
    }
    private void Toggle()
    {
        var status = editor.Status;
        if (!IsVisible || !toggle.IsEnabled)
        { return; }
        if (!status.Enabled && !status.EverCheated)
        {
            confirmationText.Text = "Enable cheat mode? This game will stay marked as cheated even if you turn it off."
                + (status.Scenario ? " Editing this scenario can change its intended challenge." : "");
            confirmation.IsVisible = true;
            Refresh();
            return;
        }
        Commit(new(WorldEditKind.ToggleMode));
    }
    private void Load()
    {
        feedback.Text = "";
        if (unitRules is not null && scope.SelectedIndex == unitRuleScope)
        { unitRules.Load(); }
        else if (unitRules?.Open == true)
        { unitRules.Cancel(); }
        if (terrainRules is not null && scope.SelectedIndex == terrainRuleScope)
        { terrainRules.Load(); }
        else if (terrainRules?.Open == true)
        { terrainRules.Cancel(); }
        if (tribeRules is not null && scope.SelectedIndex == tribeRuleScope)
        { tribeRules.Load(); }
        else if (tribeRules?.Open == true)
        { tribeRules.Cancel(); }
        if (cosmicRules is not null && scope.SelectedIndex == cosmicRuleScope)
        { cosmicRules.Load(); }
        else if (cosmicRules?.Open == true)
        { cosmicRules.Cancel(); }
        if (improvements is not null && scope.SelectedIndex == improvementScope)
        { improvements.Load(); }
        else if (improvements?.Open == true)
        { improvements.Cancel(); }
        if (rules is not null && scope.SelectedIndex == ruleScope)
        { rules.Load(); }
        else if (rules?.Open == true)
        { rules.Cancel(); }
        if (scope.SelectedIndex == 8)
        { events?.Load(); }
        else if (events?.Open == true)
        { events.Cancel(); }
        if (cityImages is not null && scope.SelectedIndex == cityImageScope)
        { cityImages.Load(); }
        else
        { cityImages?.Clear(); }
        if (scope.SelectedIndex == 1)
        { civilizations.Load(); }
        else
        { civilizations.Clear(); }
        if (scope.SelectedIndex == 2)
        { technologies.Load(); }
        else
        { technologies.Clear(); }
        if (scope.SelectedIndex == 3)
        { scenario.Load(); }
        else
        { scenario.Clear(); }
        if (scope.SelectedIndex == 4)
        {
            terrain.Load(position);
        }
        else
        {
            terrain.Clear();
        }

        if (scope.SelectedIndex == 5)
        { creation.Load(position); }
        else
        { creation.Clear(); }

        if (scope.SelectedIndex == 6)
        { destruction.Load(position); }
        else
        { destruction.Clear(); }

        if (scope.SelectedIndex == 7)
        { control.Load(); }
        else
        { control.Clear(); }

        int previous = objects.SelectedIndex;
        var previousUnit = Unit?.Target;
        var previousCity = City?.Target;
        tile = editor.Inspect(position);
        if (tile is not null && ObjectEdit)
        {
            tile = activeAction == DesktopWorldEditorAction.Unit
                ? tile with { Cities = new([]) } : tile with { Units = new([]) };
            previous = previousUnit is { } unit ? tile.Units.ToList().FindIndex(u => u.Target == unit)
                : previousCity is { } city ? tile.Cities.ToList().FindIndex(c => c.Target == city) : 0;
        }
        updating = true;
        objects.ItemsSource = tile is null ? Array.Empty<string>() : tile.Units.Select(u => $"{u.Name} · {u.Civilization}")
            .Concat(tile.Cities.Select(c => $"{c.Name} · {c.Civilization}")).ToArray();
        int count = (tile?.Units.Count ?? 0) + (tile?.Cities.Count ?? 0);
        objects.SelectedIndex = count == 0 || ObjectEdit && previous < 0 ? -1 : Math.Clamp(previous, 0, count - 1);
        stack.IsVisible = ObjectEdit && count > 1;
        stack.ItemsSource = stack.IsVisible && tile is not null ? tile.Units.Select(u => new ListBoxItem
        {
            MinHeight = 30,
            Padding = new(9, 4),
            Content = $"#{u.Target.Slot.Value}   {u.Name} · {u.Civilization}   ·   {u.MaximumHitPoints - u.Damage}/{u.MaximumHitPoints} HP"
        }).ToArray() : null;
        stack.SelectedIndex = objects.SelectedIndex;
        updating = false;
        ChooseObject();
        Refresh();
    }
    private EditorUnit? Unit => tile is not null && objects.SelectedIndex >= 0 && objects.SelectedIndex < tile.Units.Count
        ? tile.Units[objects.SelectedIndex] : null;
    private EditorCity? City => tile is not null && objects.SelectedIndex >= tile.Units.Count
        && objects.SelectedIndex - tile.Units.Count < tile.Cities.Count ? tile.Cities[objects.SelectedIndex - tile.Units.Count] : null;
    private void ChooseObject()
    {
        if (Unit is { } unit)
        {
            details.Text = $"{(unit.Veteran ? "Veteran" : "Regular")} · movement used {unit.MovesUsed} · damage {unit.Damage} / {unit.MaximumHitPoints}";
            if (ObjectEdit)
            {
                string home = tile!.CityOptions.FirstOrDefault(c => c.Target.Slot == unit.Home)?.Name ?? "None";
                details.Text = $"#{unit.Target.Slot.Value}   {unit.Name} · {unit.Civilization}   ·   Home: {home}\n" + details.Text;
                if (unit.CanFortify)
                { details.Text += unit.Fortified ? " · Fortified" : " · Unfortified"; }
                if (unit.CanCarryTrade)
                { details.Text += unit.Cargo < tile.Commodities.Count ? $" · {tile.Commodities[unit.Cargo]}" : " · Food"; }
            }
            operations = [WorldEditKind.UnitVeteran, WorldEditKind.UnitMovement, WorldEditKind.UnitDamage,
                .. tile!.CityOptions.Any(c => c.Owner == unit.Owner && c.Target.Slot.Value < 255) ? new[] { WorldEditKind.UnitHome } : [],
                .. unit.CanFortify ? new[] { WorldEditKind.UnitFortification } : [],
                .. unit.CanCarryTrade ? new[] { WorldEditKind.UnitCargo } : []];
        }
        else if (City is { } city)
        {
            details.Text = $"Size {city.Size} · shields {city.Shields} · {(city.Objective ? "Objective" : "Not an objective")}";
            if (ObjectEdit)
            {
                var buildings = city.Improvements.Count == 0 ? "None" : string.Join(", ", city.Improvements);
                details.Text = $"#{city.Target.Slot.Value}   {city.Name} · {city.Civilization}\n" + details.Text
                    + $"\nImprovements: {buildings}";
            }
            operations = [WorldEditKind.CitySize, WorldEditKind.CityRemoveWonders, WorldEditKind.CityClearUnrest,
                .. tile!.CityOptions.Any(c => c.Target != city.Target) ? new[] { WorldEditKind.CityCopyImprovements } : [],
                WorldEditKind.CityShields, WorldEditKind.CityObjective];
        }
        else
        {
            details.Text = "No unit or city on this tile.";
            operations = [];
        }
        updating = true;
        operation.ItemsSource = operations.Select(Label).ToArray();
        actions.Children.Clear();
        if (ObjectEdit)
        {
            foreach (var kind in operations)
            {
                var button = new RadioButton
                {
                    Content = Label(kind),
                    MinWidth = 170,
                    MinHeight = 32,
                    IsChecked = operations[0] == kind
                };
                AutomationProperties.SetAutomationId(button, "world-editor.action." + kind);
                button.IsCheckedChanged += (_, _) =>
                {
                    if (!updating && button.IsChecked == true)
                    { operation.SelectedIndex = Array.IndexOf(operations, kind); }
                };
                actions.Children.Add(button);
            }
        }
        operation.SelectedIndex = operations.Length == 0 ? -1 : 0;
        updating = false;
        ChooseOperation();
    }
    internal static string Label(WorldEditKind kind) => kind switch
    {
        WorldEditKind.UnitVeteran => "Toggle veteran",
        WorldEditKind.UnitMovement => "Restore movement",
        WorldEditKind.UnitDamage => "Set damage",
        WorldEditKind.UnitHome => "Set home city",
        WorldEditKind.UnitFortification => "Toggle fortification",
        WorldEditKind.UnitCargo => "Set trade cargo",
        WorldEditKind.CitySize => "Set city size",
        WorldEditKind.CityRemoveWonders => "Remove wonders",
        WorldEditKind.CityClearUnrest => "Clear unrest and celebration",
        WorldEditKind.CityCopyImprovements => "Copy improvements",
        WorldEditKind.CityShields => "Set shield stock",
        WorldEditKind.CityObjective => "Toggle objective",
        _ => "Unknown edit"
    };
    private void ChooseOperation()
    {
        value.IsVisible = source.IsVisible = cargo.IsVisible = false;
        if (operation.SelectedIndex < 0 || operation.SelectedIndex >= operations.Length)
        {
            return;
        }
        var kind = operations[operation.SelectedIndex];
        value.IsVisible = kind is WorldEditKind.UnitDamage or WorldEditKind.CitySize or WorldEditKind.CityShields;
        value.Text = (kind switch
        {
            WorldEditKind.UnitDamage => Unit!.Damage,
            WorldEditKind.CitySize => City!.Size,
            WorldEditKind.CityShields => City!.Shields,
            _ => 0
        }).ToString(CultureInfo.InvariantCulture);
        if (kind == WorldEditKind.UnitCargo)
        {
            cargo.IsVisible = true;
            cargo.ItemsSource = tile!.Commodities.Append("Food").ToArray();
            cargo.SelectedIndex = Unit!.Cargo >= 128 ? 16 : Unit.Cargo < 16 ? Unit.Cargo : -1;
        }
        if (kind is WorldEditKind.UnitHome or WorldEditKind.CityCopyImprovements)
        {
            source.IsVisible = true;
            sources = kind == WorldEditKind.UnitHome
                ? [null, .. tile!.CityOptions.Where(c => c.Owner == Unit!.Owner && c.Target.Slot.Value < 255)]
                : [.. tile!.CityOptions.Where(c => c.Target != City!.Target)];
            source.ItemsSource = sources.Select(c => c is null ? "No home" :
                $"{c.Name} · {c.Civilization} · #{c.Target.Slot.Value}").ToArray();
            source.SelectedIndex = kind == WorldEditKind.UnitHome
                ? Math.Max(0, Array.FindIndex(sources, c => c?.Target.Slot == Unit!.Home)) : sources.Length == 0 ? -1 : 0;
        }
        Refresh();
    }
    private void Apply()
    {
        if (operation.SelectedIndex < 0 || operation.SelectedIndex >= operations.Length)
        {
            return;
        }
        int number = 0;
        if (value.IsVisible && !int.TryParse(value.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        {
            feedback.Text = "Enter a whole number between -2147483648 and 2147483647.";
            return;
        }
        if (source.IsVisible && (source.SelectedIndex < 0 || source.SelectedIndex >= sources.Length))
        {
            feedback.Text = "Select a city.";
            return;
        }
        if (cargo.IsVisible)
        {
            if (cargo.SelectedIndex is < 0 or > 16)
            {
                feedback.Text = "Select a commodity or food.";
                return;
            }
            number = cargo.SelectedIndex;
        }
        Commit(new(operations[operation.SelectedIndex], number, Unit?.Target, City?.Target,
            source.IsVisible ? sources[source.SelectedIndex]?.Target : null, Unit?.Owner ?? City?.Owner));
    }
    private void Commit(WorldEdit edit)
    {
        var before = editor.Status;
        var result = editor.Apply(edit);
        confirmation.IsVisible = false;
        if (result.Accepted && modeOnly && edit.Kind == WorldEditKind.ToggleMode)
        {
            if (before.Scenario && !before.EverCheated && !before.Enabled)
            {
                modeNotice = "Cheat mode enabled. Editing this scenario can change its intended challenge.";
                changed();
                Refresh();
                Controls["close"].Focus();
            }
            else
            { changed(); Close(); }
            return;
        }
        if (result.Accepted)
        {
            Load();
            int index = Array.IndexOf(operations, edit.Kind);
            if (ObjectEdit && index >= 0)
            { ((RadioButton)actions.Children[index]).IsChecked = true; }
            changed();
        }
        feedback.Text = result.Accepted ? "Change applied." : result.Code switch
        {
            "editor_busy" => "Wait for the current game operation to finish, then try again.",
            "stale_target" => "This object changed. Reload the tile before editing it.",
            "editor_passwords" => "Civilization passwords prevent changing editing mode.",
            "invalid_choice" => "This choice is no longer available. Reload the tile and choose again.",
            _ => "This edit is unavailable. Reload the tile and check your selection."
        };
        Refresh();
    }
}
