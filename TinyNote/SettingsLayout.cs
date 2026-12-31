using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using static TinyNote.Ui;

namespace TinyNote;

internal sealed partial class SettingsWindow : Window
{
    enum Page { Stickers, Appearance, Archive, Shortcuts, About }
    readonly WindowManager manager;
    readonly StackPanel notes = new(), archive = new(), appearance = new();
    readonly ComboBox stickerPicker = new() { DisplayMemberPath = nameof(Sticker.Name), Width = 205 };
    readonly ComboBox source = new() { Width = 164 };
    readonly TextBox query = new();
    readonly StackPanel[] pages;
    readonly string version = typeof(App).Assembly.GetName().Version!.ToString(3);
    const string Repository = "https://github.com/LunarConcerto/TinyNote";

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(nint window, int key, ref int value, int size);

    public SettingsWindow(WindowManager manager)
    {
        this.manager = manager;
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            int dark = 1;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref dark, sizeof(int));
        };
        using var stream = typeof(App).Assembly.GetManifestResourceStream(typeof(App), "TinyNote.ico")!;
        var icon = new IconBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        Icon = Brand.Source = icon.Frames.MaxBy(f => f.PixelWidth);
        Foot.Text = $"v{version}   ·   Windows";
        pages = [Management(), Appearance(), ArchivePage(), ShortcutsPage(), About()];
        Nav.SelectionChanged += (_, _) =>
        {
            StopRecording();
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
        bool divider = false, FrameworkElement? icon = null)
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
        if (detail != null)
        {
            var sub = Label(detail, 12, "#ABB0BC");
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
        page.Children.Add(Card(Setting("TinyNote", Label("v" + version, 15, "#A7C9FF"), "桌面记事本、待办清单与自由绘图板", icon: logo)));
        page.Children.Add(Section("项目信息"));
        Button Link(string title, string url) => ActionButton(title, () =>
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));
        page.Children.Add(Card(
            Setting("作者", Label("LunarConcerto")),
            Setting("开源协议", Link("MIT License  ↗", Repository + "/blob/main/LICENSE"), divider: true),
            Setting("项目主页", Link("GitHub  ↗", Repository), divider: true),
            Setting("问题与建议", Link("提交反馈  ↗", Repository + "/issues"), divider: true)));
        return page;
    }
}
