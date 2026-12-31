using static TinyNote.Ui;
namespace TinyNote;

sealed class SettingsWindow : Window
{
    readonly WindowManager manager;
    readonly StackPanel notes = new(), archive = new();
    readonly ComboBox source = new() { MinWidth = 126, Margin = new Thickness(4) };
    readonly TextBox query = Field();
    public SettingsWindow(WindowManager manager)
    {
        this.manager = manager;
        Title = "TinyNote  ·  设置中心";
        Width = 540; Height = 560; MinWidth = 440; MinHeight = 350;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Paint("#F3F7F6");
        var panel = new DockPanel { Margin = new Thickness(22) };
        Content = panel;
        void Add(UIElement e) { DockPanel.SetDock(e, Dock.Top); panel.Children.Add(e); }
        Add(Text("设置中心", 23));
        var row = Row();
        row.Margin = new Thickness(0, 14, 0, 14);
        row.Children.Add(Text("完成后"));
        var hours = Field(manager.Hours.ToString());
        hours.Width = 70; hours.Background = Brushes.White;
        row.Children.Add(hours);
        row.Children.Add(Text("小时自动归档"));
        row.Children.Add(Button("应用", () =>
        {
            if (double.TryParse(hours.Text, out var n) && n >= .01 && n <= 87600)
            {
                manager.SetHours(n);
                hours.Text = manager.Hours.ToString();
                hours.SelectAll();
            }
            else MessageBox.Show(this, "请输入 0.01 到 87600 之间的小时数。");
        }));
        Add(row);
        var tabs = new TabControl { Padding = new Thickness(12), BorderThickness = new Thickness(0) };
        panel.Children.Add(tabs);
        tabs.Items.Add(new TabItem { Header = "  贴纸管理  ", Content = new ScrollViewer { Content = notes } });
        var body = new DockPanel();
        tabs.Items.Add(new TabItem { Header = "  归档记录  ", Content = body });
        var filter = new DockPanel();
        DockPanel.SetDock(filter, Dock.Top); body.Children.Add(filter);
        filter.Children.Add(Text("搜索")); filter.Children.Add(source);
        query.Background = Paint("#F3F7F6");
        filter.Children.Add(query);
        body.Children.Add(new ScrollViewer { Content = archive });
        query.TextChanged += (_, _) => Filter();
        source.SelectionChanged += (_, _) => Filter();
        RefreshLists();
    }
    public void RefreshLists()
    {
        notes.Children.Clear();
        var index = source.SelectedIndex;
        source.Items.Clear(); source.Items.Add("全部贴纸");
        foreach (var s in manager.Notes)
        {
            if (s.Kind == Kind.Todo) source.Items.Add(s.Name);
            var row = new DockPanel();
            var open = Button("打开", () => manager.Open(s));
            DockPanel.SetDock(open, Dock.Right);
            row.Children.Add(open); row.Children.Add(Text(s.Name));
            notes.Children.Add(row);
        }
        source.SelectedIndex = Math.Clamp(index, 0, source.Items.Count - 1);
        Filter();
    }
    void Filter()
    {
        archive.Children.Clear();
        var todos = manager.Notes.Where(s => s.Kind == Kind.Todo).ToList();
        var selected = source.SelectedIndex > 0 ? todos[source.SelectedIndex - 1] : null;
        var results = from s in todos
                      where selected == null || s == selected
                      from t in s.Tasks
                      where t.Archived != null && t.Text.Contains(query.Text, StringComparison.CurrentCultureIgnoreCase)
                      orderby t.Archived descending
                      select (s, t);
        foreach (var (s, t) in results)
        {
            var row = new DockPanel();
            var restore = Button("恢复", () =>
            {
                ArchiveService.SetDone(t, false, DateTimeOffset.UtcNow);
                manager.TasksChanged(s);
            });
            DockPanel.SetDock(restore, Dock.Right);
            row.Children.Add(restore);
            var label = Text($"{t.Text}\n{s.Name}   ·   {t.Archived?.LocalDateTime:g}");
            label.TextWrapping = TextWrapping.Wrap;
            row.Children.Add(label);
            archive.Children.Add(row);
        }
        if (archive.Children.Count == 0) archive.Children.Add(Text("暂无匹配的归档记录"));
    }
}
