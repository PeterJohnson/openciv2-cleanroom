using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO;

internal static partial class DesktopEditorChecks
{
    internal static void PackageMedia(SinglePlayerDesktopGame game, string storage, bool open, Action<bool, string> require)
    {
        var picker = new AssetPicker();
        var sound = new SoundPicker();
        var player = new SoundPreviewMedia();
        var panel = new UnitRuleEditorPanel(game.UnitRuleEditor!, () => { }, game.UnitSoundEditor, sound, player,
            assetPort: game.UnitAssetImporter, assetPicker: picker);
        var window = new Window { Width = 800, Height = 700, Content = new ScrollViewer { Content = panel } };
        window.Show(); Dispatcher.UIThread.RunJobs();
        panel.Load(); panel.Refresh(true);
        void Press(string key)
        {
            Dispatcher.UIThread.RunJobs();
            var button = (Button)panel.Controls[key];
            if (!button.IsEffectivelyEnabled || !button.IsEffectivelyVisible) throw new InvalidOperationException("Unavailable media control " + key);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        }
        Press("begin");
        if (!open)
        {
            string sheet = Path.Combine(storage, "UNITS.BMP");
            File.WriteAllBytes(sheet, AssetSheet(13).EncodeBmp());
            Press("images");
            picker.Next = Task.FromResult<ClassicAssetSelection?>(new("UNITS.BMP", new(AssetSheet(42).EncodeBmp())));
            Press("images.choose"); Press("images.import-all"); Press("images.confirm"); Press("images.close");
            File.Delete(sheet);
        }
        require(game.Graphics!.Family("UNITS")?.OpenFamily().Sprite(ClassicAssetKind.Unit, 0).Pixel(0, 0) == 42,
            "accepted graphic available without the source sheet");
        ((ComboBox)panel.Controls["unit"]).SelectedIndex = 29;
        ((ComboBox)panel.Controls["domain"]).SelectedIndex = 1;
        ((TextBox)panel.Controls["attack"]).Text = "2";
        ((TextBox)panel.Controls["range"]).Text = "0";
        Dispatcher.UIThread.RunJobs();
        if (panel.Controls["stage"].IsEnabled) Press("stage");
        Press("abilities");
        for (int i = 0; i < 15; ++i) ((CheckBox)panel.Controls["ability-" + i]).IsChecked = false;
        Press("abilities-accept"); Press("sounds");
        if (!open)
        {
            Directory.CreateDirectory(Path.Combine(storage, "SOUND"));
            var wave = EventWave(); wave[^1] = 140;
            sound.Next = Task.FromResult<StoredDocument?>(new("workshop.wav", wave));
            Press("sounds.attack-choose"); Press("sounds.replace");
            File.Delete(Path.Combine(storage, "SOUND", "HELISHOT.WAV"));
        }
        Press("sounds.attack-preview");
        require(player.Last?.Audio?.Samples[1] == 12 / 128f, "accepted sound preview uses owned samples after source removal");
        Press("sounds.close"); Press("cancel");
        window.Close(); Dispatcher.UIThread.RunJobs();
    }
}
