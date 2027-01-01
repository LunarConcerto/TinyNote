using System.Diagnostics;
using System.Windows.Media.Imaging;
using static TinyNote.Ui;

namespace TinyNote;

internal sealed partial class SettingsWindow : Window
{
    enum Page { Stickers, Appearance, Fonts, Archive, Trash, Shortcuts, SystemSettings, Language, About }
    readonly WindowManager manager;
    readonly StackPanel notes = new(), archive = new(), appearance = new();
    readonly ComboBox groupPicker = new() { DisplayMemberPath = nameof(StickerGroup.Name), Width = 205 };
    readonly ComboBox source = new() { Width = 164 };
    readonly TextBox query = new();
    readonly StackPanel[] pages;
    readonly string version = typeof(App).Assembly.GetName().Version!.ToString(3);
    const string Repository = "https://github.com/LunarConcerto/TinyNote";

    public SettingsWindow(WindowManager manager, StartupShortcut? startup = null)
    {
        this.manager = manager;
        InitializeComponent();
        Title = "TinyNote  ·  " + Tr("settings.title");
        Resources["FontSample"] = Tr("fonts.short");
        foreach (ListBoxItem item in Nav.Items) item.Content = Tr((string)item.Content);
        SourceInitialized += (_, _) => Backdrop.DarkTitle(this);
        using var stream = typeof(App).Assembly.GetManifestResourceStream(typeof(App), "TinyNote.ico")!;
        var icon = new IconBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        Icon = Brand.Source = icon.Frames.MaxBy(f => f.PixelWidth);
        Foot.Text = $"v{version}   ·   Windows";
        pages = [Management(), Appearance(), new StackPanel(), ArchivePage(), TrashPage(), ShortcutsPage(),
            SystemPage(startup ?? StartupShortcut.Current()), LanguagePage(), About()];
        Nav.SelectionChanged += (_, _) =>
        {
            StopRecording();
            if (Nav.SelectedIndex == (int)Page.Fonts && pages[Nav.SelectedIndex].Children.Count == 0)
                PopulateFonts(pages[Nav.SelectedIndex]);
            Heading.Text = ((ListBoxItem)Nav.SelectedItem).Content.ToString();
            Body.Content = pages[Nav.SelectedIndex];
            Scroll.ScrollToTop();
        };
        Deactivated += (_, _) => StopRecording();
        Closed += (_, _) => StopRecording();
        RefreshLists();
        Nav.SelectedIndex = 0;
    }

    static TextBlock Label(string text, double size = 14, string color = "#F1F3F6") => new()
    {
        Text = text,
        FontSize = size,
        Foreground = Paint(color),
        VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.Wrap
    };
    static TextBlock Section(string text) => new()
    {
        Text = text,
        FontSize = 15,
        FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(0, 22, 0, 11)
    };
    static Button ActionButton(string label, Action click, bool primary = false)
    {
        var button = new Button { Content = label };
        if (primary) button.Background = Paint("#347EF2");
        button.Click += (_, _) => click();
        return button;
    }
    static StackPanel Actions(params FrameworkElement[] controls)
    {
        var row = Row();
        foreach (var control in controls)
        {
            if (row.Children.Count != 0) control.Margin = new Thickness(9, 0, 0, 0);
            control.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(control);
        }
        return row;
    }
    static Border Card(params UIElement[] rows)
    {
        var list = new StackPanel();
        foreach (var row in rows) list.Children.Add(row);
        return new Border
        {
            Background = Paint("#24262B"),
            CornerRadius = new CornerRadius(11),
            Child = list,
            Padding = new Thickness(18, 2, 18, 2)
        };
    }
    static Border Setting(string title, FrameworkElement control, string? detail = null,
        bool divider = false, FrameworkElement? icon = null, TextBlock? preview = null)
    {
        var panel = new DockPanel { MinHeight = 36 };
        DockPanel.SetDock(control, Dock.Right);
        control.VerticalAlignment = VerticalAlignment.Center;
        panel.Children.Add(control);
        if (icon != null)
        {
            icon.Margin = new Thickness(0, 0, 13, 0);
            panel.Children.Add(icon);
        }
        var caption = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        caption.Children.Add(Label(title));
        if (detail != null || preview != null)
        {
            var sub = preview ?? Label(detail!, 12, "#ABB0BC");
            sub.Margin = new Thickness(0, 4, 0, 0);
            caption.Children.Add(sub);
        }
        panel.Children.Add(caption);
        return new Border
        {
            Child = panel,
            Padding = new Thickness(0, 13, 0, 13),
            BorderBrush = Paint("#393B42"),
            BorderThickness = new Thickness(0, divider ? 1 : 0, 0, 0)
        };
    }
    static Border Symbol(string glyph, string color, string background)
    {
        var icon = Label(glyph, 17, color);
        icon.FontFamily = new FontFamily("Segoe MDL2 Assets");
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border
        {
            Child = icon,
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(9),
            Background = Paint(background),
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    internal void ShowLanguagePage() => Nav.SelectedIndex = (int)Page.Language;

    StackPanel LanguagePage()
    {
        var page = new StackPanel();
        var codes = Codes.Prepend("").ToArray();
        var names = codes.Select(LanguageName).ToArray();
        var picker = new ComboBox
        {
            Width = 225,
            ItemsSource = names.Select((name, index) => names.Count(n => n == name) > 1 ? $"{name} ({codes[index]})" : name).ToArray(),
            SelectedIndex = Array.FindIndex(codes, c => c.Equals(Choice, StringComparison.OrdinalIgnoreCase))
        };
        System.Windows.Automation.AutomationProperties.SetName(picker, Tr("language.label"));
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedIndex < 0) return;
            var code = codes[picker.SelectedIndex];
            Dispatcher.InvokeAsync(() => { if (IsLoaded) manager.ChangeLanguage(code); });
        };
        page.Children.Add(Card(Setting(Tr("language.label"), picker, Tr("language.help"))));
        page.Children.Add(Section(Tr("language.contribute")));
        var guide = ActionButton(Tr("language.open"), () => Process.Start(
            new ProcessStartInfo(Repository + "/tree/main/Languages") { UseShellExecute = true }));
        var folder = ActionButton(Tr("language.browse"), () =>
            Process.Start(new ProcessStartInfo(Directory.CreateDirectory(Folder).FullName) { UseShellExecute = true }));
        page.Children.Add(Card(Setting("GitHub", guide, Tr("language.guide")),
            Setting(Tr("language.folder"), folder, Tr("language.preview"), true)));
        return page;
    }

    StackPanel About()
    {
        var page = new StackPanel();
        var logo = new Border
        {
            Width = 62,
            Height = 62,
            CornerRadius = new CornerRadius(14),
            Background = Paint("#347EF2"),
            Child = new Image { Source = Brand.Source, Width = 41, Height = 41 }
        };
        page.Children.Add(Card(Setting("TinyNote", Label("v" + version, 15, "#A7C9FF"), Tr("about.summary"), icon: logo)));
        page.Children.Add(Section(Tr("about.project")));
        Button Link(string title, string url) => ActionButton(title, () =>
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));
        page.Children.Add(Card(
            Setting(Tr("about.author"), Label("LunarConcerto")),
            Setting(Tr("about.license"), Link("MIT License  ↗", Repository + "/blob/main/LICENSE"), divider: true),
            Setting(Tr("about.home"), Link("GitHub  ↗", Repository), divider: true),
            Setting(Tr("about.issues"), Link(Tr("about.feedback"), Repository + "/issues"), divider: true)));
        return page;
    }
}
