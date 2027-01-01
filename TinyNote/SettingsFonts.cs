using System.Globalization;
using System.Windows.Automation;

namespace TinyNote;

internal sealed partial class SettingsWindow
{
    sealed record FontOption(string Name, FontFamily Family, string? Source)
    {
        public override string ToString() => Name;
    }

    void PopulateFonts(StackPanel page)
    {
        var language = System.Windows.Markup.XmlLanguage.GetLanguage(CultureInfo.CurrentUICulture.IetfLanguageTag);
        var installed = Fonts.SystemFontFamilies.Select(f =>
        {
            var name = f.FamilyNames.TryGetValue(language, out var local) ? local : f.Source;
            return new FontOption(name, f, f.Source);
        }).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        var samples = new List<(Kind? Kind, TextBlock Sample)>();
        page.Children.Add(Label(Tr("fonts.help"), 13, "#B7BCC7"));

        Border RowFor(Kind? kind, string title, bool divider = false)
        {
            var initial = kind == null ? Tr("fonts.default") : Tr("fonts.inherit");
            var options = installed.Prepend(new FontOption(initial, SystemFonts.MessageFontFamily, null)).ToList();
            var saved = manager.FontName(kind);
            var selected = options.FirstOrDefault(f => f.Source == saved);
            if (selected == null)
            {
                selected = new FontOption(Tr("fonts.missing", saved!), SystemFonts.MessageFontFamily, saved);
                options.Insert(1, selected);
            }
            var picker = new ComboBox
            {
                Width = 300,
                ItemsPanel = (ItemsPanelTemplate)FindResource("FontPanel"),
                ItemTemplate = (DataTemplate)FindResource("FontOption"),
                ItemsSource = options
            };
            TextSearch.SetTextPath(picker, nameof(FontOption.Name));
            picker.SelectedItem = selected;
            VirtualizingPanel.SetVirtualizationMode(picker, VirtualizationMode.Recycling);
            AutomationProperties.SetName(picker, Tr("fonts.label", title));
            var sample = Label(Tr("fonts.sample"), 16, "#BFD8FF");
            var row = Setting(title, picker, divider: divider, preview: sample);
            sample.FontFamily = manager.FontFor(kind);
            samples.Add((kind, sample));
            picker.SelectionChanged += (_, _) =>
            {
                if (picker.SelectedItem is not FontOption choice) return;
                manager.SetFont(kind, choice.Source);
                foreach (var (type, text) in samples) text.FontFamily = manager.FontFor(type);
            };
            return row;
        }

        page.Children.Add(Section(Tr("fonts.global")));
        page.Children.Add(Card(RowFor(null, Tr("fonts.all"))));
        page.Children.Add(Section(Tr("fonts.category")));
        page.Children.Add(Card(RowFor(Kind.Note, Tr("kind.note")), RowFor(Kind.Todo, Tr("kind.todo"), true), RowFor(Kind.Board, Tr("kind.board"), true)));
        var footer = Label(Tr("fonts.footer", installed.Length), 12, "#ABB0BC");
        footer.Margin = new Thickness(0, 12, 0, 0);
        page.Children.Add(footer);
    }
}
