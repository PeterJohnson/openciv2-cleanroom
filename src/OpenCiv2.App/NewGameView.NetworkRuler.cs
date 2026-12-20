using Avalonia.Controls;
using Avalonia.Layout;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class NewGameView
{
    private sealed class NetworkRuler
    {
        private readonly NetworkStart setup;
        private readonly StackPanel panel = new() { Spacing = 5, IsVisible = false };
        private readonly TextBox name = new() { MaxLength = 23, Width = 225 };
        private readonly ComboBox gender = new() { ItemsSource = new[] { "Male", "Female" }, Width = 117 };
        private readonly ComboBox style = new() { ItemsSource = new[] { "Style 1", "Style 2", "Style 3", "Style 4" }, Width = 130 };
        private readonly StackPanel styleField;
        private readonly CheckBox custom = new() { Content = "Customize civilization names and titles" };
        private readonly TextBox plural = new() { MaxLength = 23, Width = 215 };
        private readonly TextBox adjective = new() { MaxLength = 23, Width = 215 };
        private readonly TextBox[] titles = new TextBox[7];
        private readonly TextBlock error = new() { IsVisible = false };
        private int selected = -1;

        public NetworkRuler(NewGameView page, NetworkStart setup)
        {
            this.setup = setup;
            static StackPanel Row() => new() { Orientation = Orientation.Horizontal, Spacing = 10 };
            StackPanel Field(string id, string label, Control field)
            {
                page.Register("network-" + id, field);
                return new() { Spacing = 2, Children = { new TextBlock { Text = label }, field } };
            }
            var row = Row();
            row.Children.Add(Field("ruler", "Ruler name", name));
            row.Children.Add(Field("gender", "Gender", gender));
            styleField = Field("style", "City style", style);
            row.Children.Add(styleField);
            panel.Children.Add(row);
            page.Register("network-custom-names", custom);
            panel.Children.Add(custom);
            var extra = new StackPanel { Spacing = 4, IsVisible = false };
            row = Row();
            row.Children.Add(Field("plural", "Plural", plural));
            row.Children.Add(Field("adjective", "Adjective", adjective));
            extra.Children.Add(row);
            string[] governments = ["Anarchy", "Despotism", "Monarchy", "Communism", "Fundamentalism", "Republic", "Democracy"];
            for (int i = 0; i < titles.Length; i++)
            {
                if (i % 3 == 0)
                {
                    row = Row();
                    extra.Children.Add(row);
                }
                titles[i] = new() { Width = 155, MaxLength = 23 };
                row.Children.Add(Field($"title-{i}", governments[i], titles[i]));
            }
            panel.Children.Add(extra);
            panel.Children.Add(error);
            page.body.Children.Add(panel);
            custom.IsCheckedChanged += (_, _) => extra.IsVisible = custom.IsChecked == true;
            gender.SelectionChanged += (_, _) => RefreshDefaults();
        }

        public void Select(int choice)
        {
            panel.IsVisible = choice >= 0;
            if (choice < 0 || selected == choice)
            { return; }
            selected = choice;
            var info = setup.RulerDefaults(choice);
            name.Text = info.Name;
            gender.SelectedIndex = info.Gender;
            style.SelectedIndex = info.Style;
            styleField.IsVisible = custom.IsVisible = !setup.Restored;
            RefreshDefaults();
        }

        private void RefreshDefaults()
        {
            if (selected < 0 || gender.SelectedIndex < 0 || setup.Restored)
            { return; }
            var info = setup.RulerDefaults(selected, gender.SelectedIndex == 1, true);
            if (name.Text == setup.RulerDefaults(selected, gender.SelectedIndex == 0).Name)
            { name.Text = info.Name; }
            plural.PlaceholderText = info.Plural;
            adjective.PlaceholderText = info.Adjective;
            for (int i = 0; i < titles.Length; i++)
            { titles[i].PlaceholderText = info.Titles![i]; }
        }

        public void Confirm(int choice)
        {
            Select(choice);
            static string Value(TextBox input) => string.IsNullOrWhiteSpace(input.Text) ? input.PlaceholderText! : input.Text.Trim();
            var info = setup.RulerDefaults(choice, gender.SelectedIndex == 1);
            if (custom.IsChecked == true && !setup.Restored)
            {
                info = info with
                {
                    Plural = Value(plural),
                    Adjective = Value(adjective),
                    Titles = titles.Any(t => !string.IsNullOrWhiteSpace(t.Text)) ? new(titles.Select(Value)) : null
                };
            }
            try
            {
                setup.ChooseRuler(choice, info with { Name = name.Text?.Trim() ?? "", Style = setup.Restored ? info.Style : style.SelectedIndex });
                error.IsVisible = false;
            }
            catch (ArgumentException)
            {
                error.Text = "Enter a ruler name. Use up to 23 classic characters per field.";
                error.IsVisible = true;
            }
        }
    }
}
