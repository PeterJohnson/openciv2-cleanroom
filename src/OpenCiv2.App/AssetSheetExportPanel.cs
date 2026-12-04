using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

/// <summary>A separate confirmed output operation; preview selections remain unaccepted.</summary>
internal sealed class AssetSheetExportPanel : StackPanel
{
    private readonly IRuleAssetExporter? port;
    private readonly Func<RuleAssetInspection?> current;
    private readonly Action changed, stateChanged;
    private readonly Button begin, confirm, cancel;
    private readonly TextBlock question = new() { TextWrapping = TextWrapping.Wrap }, feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel confirmation = new() { Spacing = 8, IsVisible = false };
    private RuleAssetInspection? selected;
    internal bool Pending => confirmation.IsVisible;
    internal Dictionary<string, Control> Controls { get; } = [];
    internal AssetSheetExportPanel(object owner, Func<RuleAssetInspection?> current, Action changed, Action stateChanged, string id)
    {
        port = owner as IRuleAssetExporter;
        this.current = current;
        this.changed = changed;
        this.stateChanged = stateChanged;
        Spacing = 8;
        begin = Button("begin", "Export accepted images…", () =>
        {
            selected = current();
            if (selected is null)
            {
                return;
            }

            question.Text = $"Replace {ClassicAssetLayout.SheetName(selected.Target.Kind)}.BMP in {selected.Files.Scenario} with accepted images? Unsubmitted previews are excluded.";
            feedback.Text = "";
            confirmation.IsVisible = true;
            stateChanged();
        });
        confirm = Button("confirm", "Export BMP now", Apply);
        cancel = Button("cancel", "Cancel export", () => { confirmation.IsVisible = false; selected = null; stateChanged(); });
        confirmation.Children.Add(question);
        confirmation.Children.Add(confirm);
        confirmation.Children.Add(cancel);
        Controls.Add("confirmation", confirmation);
        Controls.Add("feedback", feedback);
        AutomationProperties.SetAutomationId(confirmation, id + ".export.confirmation");
        Children.Add(begin);
        Children.Add(confirmation);
        Children.Add(feedback);
        IsVisible = port is not null;
        Button Button(string key, string text, Action action)
        {
            var control = new Button { Content = text };
            Controls.Add(key, control);
            AutomationProperties.SetAutomationId(control, id + ".export." + key);
            control.Click += (_, _) => action();
            return control;
        }
    }
    internal void Refresh(bool ready)
    {
        begin.IsEnabled = ready && !Pending && current() is not null;
        confirm.IsEnabled = ready;
        cancel.IsEnabled = true;
    }
    internal void Clear() { selected = null; confirmation.IsVisible = false; feedback.Text = ""; }
    private void Apply()
    {
        if (port is null || selected is not { } selection || !Pending)
        {
            return;
        }

        var result = port.Export(new(selection.Request, true));
        confirmation.IsVisible = false;
        selected = null;
        if (result.Receipt.Accepted)
        {
            changed();
        }

        feedback.Text = result.Exported == true ? "BMP exported. Accepted images remain in the game."
            : result.Receipt.Code switch
            {
                "stale_editor" or "stale_target" => "The editor selection changed. Reopen the image editor before exporting.",
                "asset_source_failed" => "The current accepted image family could not be loaded.",
                "asset_output_failed" => "BMP export failed. Check the source sheet, EDITORPT.GIF backdrop and destination access. Accepted images were retained.",
                _ => "Image export is unavailable."
            };
        stateChanged();
    }
}
