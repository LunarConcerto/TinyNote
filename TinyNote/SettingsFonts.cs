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
        page.Children.Add(Label("字体更改会立即应用到已有和新建的贴纸。", 13, "#B7BCC7"));

        Border RowFor(Kind? kind, string title, bool divider = false)
        {
            var initial = kind == null ? "系统默认" : "跟随全局";
            var options = installed.Prepend(new FontOption(initial, SystemFonts.MessageFontFamily, null)).ToList();
            var saved = manager.FontName(kind);
            var selected = options.FirstOrDefault(f => f.Source == saved);
            if (selected == null)
            {
                selected = new FontOption(saved + "（未安装）", SystemFonts.MessageFontFamily, saved);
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
            AutomationProperties.SetName(picker, title + "字体");
            var sample = Label("今天的计划  Aa 123", 16, "#BFD8FF");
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

        page.Children.Add(Section("全局字体"));
        page.Children.Add(Card(RowFor(null, "所有贴纸")));
        page.Children.Add(Section("按类型设置"));
        page.Children.Add(Card(RowFor(Kind.Note, "记事本"), RowFor(Kind.Todo, "Todo", true), RowFor(Kind.Board, "绘图板", true)));
        var footer = Label($"已检测到 {installed.Length} 个字体系列。选择「跟随全局」可取消单独设置。", 12, "#ABB0BC");
        footer.Margin = new Thickness(0, 12, 0, 0);
        page.Children.Add(footer);
    }
}
