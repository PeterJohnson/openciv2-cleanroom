using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.App;

/// <summary>S04 unit definitions, independent row drafts and a cancellable abilities child.</summary>
internal sealed class UnitRuleEditorPanel : StackPanel
{
    private readonly IUnitRuleEditor port;
    private readonly RuleIconSource? icons;
    private readonly RuleIconControl art = new() { Width = 104, Height = 55, IsVisible = false };
    private readonly Action changed;
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap }, feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox rows = new(), prerequisite = new(), obsolete = new(), role = new(), domain = new();
    private readonly TextBox name = new() { IsUndoEnabled = false };
    private readonly string[] numericNames = ["cost", "holds", "movement", "range", "attack", "defense", "hp", "firepower"];
    private readonly TextBox[] numbers = Enumerable.Range(0, 8).Select(_ => new TextBox { IsUndoEnabled = false }).ToArray();
    private readonly StackPanel[] numberFields = Enumerable.Range(0, 8).Select(_ => new StackPanel { Spacing = 8 }).ToArray();
    private readonly StackPanel editing = new() { Spacing = 8 }, rowEditing = new() { Spacing = 8 }, abilities = new() { Spacing = 8, IsVisible = false };
    private readonly TextBlock abilityName = new() { TextWrapping = TextWrapping.Wrap };
    private readonly CheckBox[] flags = Enumerable.Range(0, 15).Select(_ => new CheckBox()).ToArray();
    private readonly Button begin, stage, rename, finish, openAbilities, openSounds, openImages;
    private readonly UnitSoundEditorPanel? sounds;
    private readonly UnitAssetImportPanel? images;
    private UnitRuleInspection? inspection;
    private bool updating, fieldsDirty, nameDirty, canBegin;
    internal Dictionary<string, Control> Controls { get; } = [];
    internal bool Open => inspection?.Open == true;
    internal UnitRuleEditorPanel(IUnitRuleEditor port, Action changed, IUnitSoundEditor? soundPort = null,
        IFileTransfer? transfer = null, IPresentationMedia? media = null,
        IUnitAssetImporter? assetPort = null, IClassicAssetPicker? assetPicker = null, RuleIconSource? icons = null)
    {
        this.port = port;
        this.icons = icons;
        Register("art", art);
        this.changed = changed;
        Spacing = 10;
        Register("state", state);
        Register("feedback", feedback);
        Register("abilities-panel", abilities);
        Register("ability-name", abilityName);
        begin = Button("begin", "Begin editing unit rules", Begin);
        Field("unit", "Unit type", rows);
        rowEditing.Children.Add(art);
        Field("name", "Name (up to 14 characters)", name);
        rename = Button("rename", "Stage name", Rename);
        rowEditing.Children.Add(rename);
        Field("prerequisite", "Required technology", prerequisite);
        Field("obsolete", "Obsolete after technology", obsolete);
        role.ItemsSource = new[] { "Attack", "Defend", "Naval superiority", "Air superiority", "Sea transport", "Settle", "Diplomacy", "Trade" };
        domain.ItemsSource = new[] { "Land", "Air", "Sea" };
        Field("role", "Role", role);
        Field("domain", "Domain", domain);
        string[] labels = ["Cost in shield rows (1–127)", "Transport capacity (0–127)", "Movement", "Range (0–127)", "Attack (0–127)", "Defense (0–127)", "Hit points (0–12)", "Firepower (0–127)"];
        for (int i = 0; i < numbers.Length; ++i)
        {
            Register(numericNames[i], numbers[i]);
            Register(numericNames[i] + "-field", numberFields[i]);
            AutomationProperties.SetName(numbers[i], labels[i]);
            numberFields[i].Children.Add(new TextBlock { Text = labels[i] });
            numberFields[i].Children.Add(numbers[i]);
            rowEditing.Children.Add(numberFields[i]);
            numbers[i].TextChanged += (_, _) => Dirty();
        }
        stage = Button("stage", "Stage fields", StageFields);
        rowEditing.Children.Add(new WrapPanel { Children = { stage, Button("discard", "Discard row changes", Load) } });
        openAbilities = Button("abilities", "Edit abilities…", OpenAbilities);
        rowEditing.Children.Add(openAbilities);
        openSounds = Button("sounds", "Edit sounds…", () => { sounds?.Load(rows.SelectedIndex); Refresh(); });
        openSounds.IsVisible = soundPort is not null;
        rowEditing.Children.Add(openSounds);
        openImages = Button("images", "Import unit images…", () => { images?.Load(rows.SelectedIndex); Refresh(); });
        openImages.IsVisible = assetPort is IUnitAssetPreviewSource;
        rowEditing.Children.Add(openImages);
        string[] names = ["See two spaces", "Ignore zones of control", "Amphibious", "Submarine", "Attack air units", "Coast bound", "Ignore city walls", "Carry aircraft", "Paradrop", "Alpine movement", "Defense against mounted units", "Free support under Fundamentalism", "Destroyed after attacking", "Defense against air units", "Detect submarines"];
        abilities.Children.Add(abilityName);
        for (int i = 0; i < flags.Length; ++i)
        { flags[i].Content = names[i]; Register("ability-" + i, flags[i]); abilities.Children.Add(flags[i]); }
        abilities.Children.Add(new WrapPanel { Children = { Button("abilities-accept", "Accept abilities", () => ReplyAbilities(0)), Button("abilities-cancel", "Cancel abilities", () => ReplyAbilities(-1)) } });
        editing.Children.Add(rowEditing);
        editing.Children.Add(abilities);
        if (soundPort is not null)
        {
            sounds = new(soundPort, transfer ?? new AvaloniaFileTransfer(() => TopLevel.GetTopLevel(this)), media ?? SeamApp.Media,
                () => { inspection = port.Inspect(); Refresh(); changed(); },
                () => { inspection = port.Inspect(); RebuildNames(Math.Max(rows.SelectedIndex, 0)); ShowRow(); });
            foreach (var item in sounds.Controls)
            { Controls.Add("sounds." + item.Key, item.Value); }
            editing.Children.Add(sounds);
        }
        if (assetPort is IUnitAssetPreviewSource)
        {
            images = new(assetPort, assetPicker ?? new AvaloniaAssetPicker(() => TopLevel.GetTopLevel(this)),
                () => { inspection = port.Inspect(); Refresh(); changed(); },
                () => { inspection = port.Inspect(); RebuildNames(Math.Max(rows.SelectedIndex, 0)); ShowRow(); });
            foreach (var item in images.Controls)
            { Controls.Add("images." + item.Key, item.Value); }
            editing.Children.Add(images);
        }
        finish = Button("finish", "Apply all and export rules", Finish);
        editing.Children.Add(new WrapPanel { Children = { finish, Button("cancel", "Cancel all rule changes", Cancel) } });
        editing.Children.Add(Button("reload", "Reload draft", Load));
        Children.Add(state);
        Children.Add(begin);
        Children.Add(editing);
        Children.Add(feedback);
        rows.SelectionChanged += (_, _) => { if (updating) { return; } bool dirty = fieldsDirty || nameDirty; ShowRow(); feedback.Text = dirty ? "Unstaged row changes discarded. Staged changes are retained." : ""; };
        name.TextChanged += (_, _) => Dirty();
        foreach (var combo in new[] { prerequisite, obsolete, role, domain })
        { combo.SelectionChanged += (_, _) => Dirty(); }
        editing.IsVisible = false;
    }
    private void Register(string id, Control control) { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.rule-unit." + id); }
    private void Field(string id, string label, Control control)
    { Register(id, control); AutomationProperties.SetName(control, label); rowEditing.Children.Add(RuleEditorField.Row(label, control)); }
    private Button Button(string id, string label, Action action)
    { var button = new Button { Content = label, Margin = new(0, 0, 8, 4) }; Register(id, button); button.Click += (_, _) => action(); return button; }
    private static int[] Scalars(UnitRuleValues f) => [f.Cost, f.Holds, f.Movement, f.Range, f.Attack, f.Defense, f.HitPoints, f.Firepower];
    private void Dirty() { if (!updating) { Refresh(); } }
    internal void Load()
    {
        if (sounds?.Open == true)
        { sounds.Close(); }
        if (images?.Open == true)
        { images.Close(); }
        abilities.IsVisible = false;
        int selected = Math.Max(rows.SelectedIndex, 0);
        inspection = port.Inspect();
        RebuildNames(selected);
        ShowRow();
    }
    private void RebuildNames(int selected)
    {
        updating = true;
        rows.ItemsSource = inspection?.Rows.Select((r, i) => $"{i + 1}. {r.Name}").ToArray() ?? [];
        rows.SelectedIndex = inspection is null ? -1 : Math.Min(selected, inspection.Rows.Count - 1);
        int pre = prerequisite.SelectedIndex, end = obsolete.SelectedIndex;
        string[] choices = new[] { "No (unavailable)", "None" }.Concat(inspection?.Advances.Select((n, i) => $"{i + 1}. {n}") ?? []).ToArray();
        prerequisite.ItemsSource = choices;
        obsolete.ItemsSource = choices;
        prerequisite.SelectedIndex = pre;
        obsolete.SelectedIndex = end;
        updating = false;
    }
    private void ShowRow(bool resetName = true, bool resetFields = true)
    {
        if (inspection is { Open: true } view && rows.SelectedIndex >= 0 && rows.SelectedIndex < view.Rows.Count)
        {
            var row = view.Rows[rows.SelectedIndex];
            updating = true;
            if (resetName)
            { name.Text = row.Name; }
            if (resetFields)
            {
                prerequisite.SelectedIndex = row.Fields.Prerequisite + 2;
                obsolete.SelectedIndex = row.Fields.ObsoleteBy + 2;
                role.SelectedIndex = row.Fields.Role;
                domain.SelectedIndex = row.Fields.Domain;
                var values = Scalars(row.Fields);
                for (int i = 0; i < numbers.Length; ++i)
                { numbers[i].Text = values[i].ToString(CultureInfo.InvariantCulture); }
            }
            updating = false;
        }
        Refresh();
    }
    internal void Refresh(bool? available = null)
    {
        art.Show(Open ? icons?.Unit(rows.SelectedIndex) : null, rows.SelectedItem?.ToString() ?? "Unit");
        if (available.HasValue)
        { canBegin = available.Value; }
        if (Open && rows.SelectedIndex >= 0 && rows.SelectedIndex < inspection!.Rows.Count)
        {
            var row = inspection.Rows[rows.SelectedIndex];
            nameDirty = name.Text != row.Name;
            // Unrecognized imported role/domain values remain untouched unless a nominal choice is selected.
            fieldsDirty = prerequisite.SelectedIndex != row.Fields.Prerequisite + 2 || obsolete.SelectedIndex != row.Fields.ObsoleteBy + 2
                || (role.SelectedIndex >= 0 && role.SelectedIndex != row.Fields.Role) || (domain.SelectedIndex >= 0 && domain.SelectedIndex != row.Fields.Domain)
                || numbers.Where((n, i) => n.Text != Scalars(row.Fields)[i].ToString(CultureInfo.InvariantCulture)).Any();
        }
        else
        { fieldsDirty = nameDirty = false; }
        if (domain.SelectedIndex is >= 0 and <= 2)
        { numberFields[1].IsVisible = domain.SelectedIndex == 2; numberFields[3].IsVisible = domain.SelectedIndex == 1; }
        begin.IsVisible = !Open;
        begin.IsEnabled = inspection is { MaximumMovement: not null } && canBegin;
        editing.IsVisible = Open;
        rowEditing.IsEnabled = !abilities.IsVisible && sounds?.Open != true && images?.Open != true;
        rowEditing.IsVisible = sounds?.Open != true && images?.Open != true;
        stage.IsEnabled = Open && fieldsDirty;
        rename.IsEnabled = Open && nameDirty;
        openAbilities.IsEnabled = Open && !nameDirty && !fieldsDirty;
        openSounds.IsEnabled = Open && !nameDirty && !fieldsDirty;
        openImages.IsEnabled = Open && !nameDirty && !fieldsDirty;
        finish.IsEnabled = Open && !fieldsDirty && !nameDirty && !abilities.IsVisible && sounds?.Open != true && images?.Open != true;
        state.Text = !Open ? inspection is { MaximumMovement: null } ? "Unit rules require a nonzero road movement multiplier." : "Edit unit definitions for this game. Begin to stage changes."
            : $"Gameplay and saving are paused. Movement is limited to 0…{inspection!.MaximumMovement}. Stage rows, then Apply all. Cancel all or closing discards the session."
                + (inspection.Files is { } files ? files.Scenario == files.Home ? $"\nApplying writes RULES.BAK in {files.Home}." : $"\nApplying writes RULES.{files.Language} in {files.Scenario} with RULES.BAK backup." : "")
                + "\nMatching event unit names are updated and EVENTS is exported before rules.";
    }
    private void Begin()
    {
        if (port.Inspect() is not { } view)
        { return; }
        var result = port.Apply(new(UnitRuleEditKind.Begin, view.Revision));
        Load();
        changed();
        feedback.Text = result.Receipt.Accepted ? "Rule session opened. Staged changes take effect when you Apply all." : Message(result.Receipt.Code);
    }
    private void Rename()
    {
        if (inspection is not { Open: true } view)
        { return; }
        var result = port.Apply(new(UnitRuleEditKind.Rename, view.Revision, view.Session, rows.SelectedIndex, Name: name.Text ?? ""));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        inspection = port.Inspect();
        RebuildNames(rows.SelectedIndex);
        ShowRow(resetFields: false);
        changed();
        feedback.Text = "Name staged.";
    }
    private void StageFields()
    {
        if (inspection is not { Open: true } view)
        { return; }
        int[] values = new int[8];
        for (int i = 0; i < values.Length; ++i)
        { if (!int.TryParse(numbers[i].Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i])) { feedback.Text = "Enter whole decimal numbers for unit fields."; return; } }
        if (role.SelectedIndex < 0 || domain.SelectedIndex < 0)
        { feedback.Text = "Select a supported role and domain before staging fields."; return; }
        var result = port.Apply(new(UnitRuleEditKind.Fields, view.Revision, view.Session, rows.SelectedIndex,
            new(prerequisite.SelectedIndex - 2, obsolete.SelectedIndex - 2, role.SelectedIndex, domain.SelectedIndex,
                values[0], values[1], values[2], values[3], values[4], values[5], values[6], values[7])));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        inspection = port.Inspect();
        ShowRow(resetName: false);
        changed();
        feedback.Text = "Fields staged.";
    }
    private void OpenAbilities()
    {
        if (inspection is not { Open: true } view || fieldsDirty || nameDirty)
        { return; }
        var row = view.Rows[rows.SelectedIndex];
        abilityName.Text = "Abilities: " + row.Name;
        for (int i = 0; i < flags.Length; ++i)
        { flags[i].IsChecked = (row.Flags & (1U << i)) != 0; }
        abilities.IsVisible = true;
        Refresh();
    }
    private void ReplyAbilities(int reply)
    {
        if (inspection is not { Open: true } view)
        { return; }
        uint mask = 0;
        for (int i = 0; i < flags.Length; ++i)
        { if (flags[i].IsChecked == true) { mask |= 1U << i; } }
        var result = port.Apply(new(UnitRuleEditKind.Abilities, view.Revision, view.Session, rows.SelectedIndex, Abilities: new(reply, mask)));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        abilities.IsVisible = false;
        inspection = port.Inspect();
        Refresh();
        changed();
        feedback.Text = reply == 0 ? "Abilities staged." : "Ability changes cancelled.";
    }
    private void Finish()
    {
        if (inspection is not { Open: true } view || fieldsDirty || nameDirty || abilities.IsVisible || sounds?.Open == true || images?.Open == true)
        { return; }
        var result = port.Apply(new(UnitRuleEditKind.Finish, view.Revision, view.Session));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        Load();
        changed();
        feedback.Text = result.ClampNotice ? "Numeric values were limited to their allowed ranges. Review them, then choose Apply all again."
            : (result.Exported == true ? "Unit rules applied and exported." : "Unit rules applied, but RULES could not be written. Check the destination and classic text encoding.")
                + (result.EventsExported is null ? "" : result.EventsExported == true ? " Event names updated and EVENTS exported." : " Event names updated, but EVENTS could not be written.")
                + (result.Exported == false || result.EventsExported == false ? " Accepted changes remain in the game." : "")
                + (result.HomeBackup ? " Home rules use RULES.BAK; the home rules file was not replaced." : "");
    }
    internal void Cancel()
    {
        if (port.Inspect() is { Open: true } view)
        { var result = port.Apply(new(UnitRuleEditKind.Cancel, view.Revision, view.Session)); if (!result.Receipt.Accepted) { feedback.Text = Message(result.Receipt.Code); return; } }
        Load();
        changed();
        feedback.Text = "Unit rule changes cancelled." + (sounds is null ? "" : " Accepted sound replacements remain.")
            + (images is null ? "" : " Imported unit images remain.");
    }
    private static string Message(string code) => code switch
    {
        "stale_target" or "stale_editor" => "The rule session changed. Reload the draft before continuing.",
        "invalid_choice" => "Check the selected values. Unit names must contain 1–14 characters.",
        "event_media_capture_failed" => "The resulting event sound files could not be captured. Check the files or cancel these changes.",
        "invalid_rules" => "These unit rules cannot be edited here. Check the road multiplier and technology references.",
        _ => "Unit rule editing is unavailable. Complete the current operation and try again."
    };
}
