using System.Windows.Automation;
using static TinyNote.Ui;
namespace TinyNote;

internal sealed partial class SettingsWindow
{
    readonly TextBlock currentGroupTitle = Section("我的贴纸");
    StackPanel Management()
    {
        var create = Actions(Enum.GetValues<Kind>().Select(kind =>
            ActionButton("＋ " + WindowManager.Label(kind), () => manager.Create(kind))).ToArray());
        var page = new StackPanel();
        page.Children.Add(Card(Setting("新建贴纸", create, "加入当前贴纸组")));
        page.Children.Add(currentGroupTitle);
        page.Children.Add(Card(notes));
        return page;
    }

    public void RefreshNotes()
    {
        currentGroupTitle.Text = $"我的贴纸   ·   当前组：{manager.CurrentGroup.Name}";
        currentGroupTitle.TextTrimming = TextTrimming.CharacterEllipsis;
        currentGroupTitle.ToolTip = manager.CurrentGroup.Name;
        notes.Children.Clear();
        foreach (var note in manager.Notes)
        {
            var icon = note.Kind switch
            {
                Kind.Note => Symbol("\uE70B", "#FFCF73", "#473B2B"),
                Kind.Todo => Symbol("\uE73A", "#76DABB", "#203F3D"),
                _ => Symbol("\uED63", "#93B6FF", "#283954")
            };
            var open = manager.IsOpen(note);
            var group = manager.GroupById(note.GroupId);
            bool current = group.Id == manager.CurrentGroup.Id;
            var actions = Actions(ActionButton("外观", () => SelectSticker(note)),
                ActionButton(!current ? "切换并打开" : open ? "定位" : "打开", () =>
                {
                    if (!current) manager.SwitchGroup(note.GroupId);
                    manager.Open(note);
                }));
            var status = !current ? "未选中" : open ? "已显示" : "已收起";
            notes.Children.Add(Setting(note.Name, actions, $"{group.Name}  ·  {status}", notes.Children.Count != 0, icon));
        }
    }

    public void RefreshLists()
    {
        var previous = stickerPicker.SelectedItem as Sticker;
        stickerPicker.ItemsSource = manager.Notes.ToArray();
        stickerPicker.SelectedItem = previous ?? manager.Notes.FirstOrDefault();
        RefreshNotes();
        int index = source.SelectedIndex;
        source.Items.Clear();
        source.Items.Add("全部贴纸");
        foreach (var note in manager.Notes.Where(n => n.Kind == Kind.Todo)) source.Items.Add(note.Name);
        source.SelectedIndex = Math.Clamp(index, 0, source.Items.Count - 1);
        Filter();
    }

    StackPanel Appearance()
    {
        var page = new StackPanel();
        stickerPicker.SelectionChanged += (_, _) => ShowAppearance();
        AutomationProperties.SetName(stickerPicker, "选择贴纸");
        page.Children.Add(Card(Setting("选择贴纸", stickerPicker, "修改仅应用于当前贴纸")));
        page.Children.Add(Section("窗口与背景"));
        page.Children.Add(Card(appearance));
        return page;
    }
    public void SelectSticker(Sticker note)
    {
        stickerPicker.SelectedItem = note;
        Nav.SelectedIndex = (int)Page.Appearance;
    }

    void ShowAppearance()
    {
        appearance.Children.Clear();
        if (stickerPicker.SelectedItem is not Sticker note) return;
        void Toggle(string label, bool value, Action<bool> apply)
        {
            var box = new CheckBox { IsChecked = value };
            AutomationProperties.SetName(box, label);
            box.Click += (_, _) =>
            {
                apply(box.IsChecked == true);
                manager.ApplyAppearance(note);
                Activate();
            };
            appearance.Children.Add(Setting(label, box, divider: appearance.Children.Count > 0));
        }
        Toggle("始终置顶", note.Pinned, v => note.Pinned = v);
        Toggle("毛玻璃背景", note.Blur, v => note.Blur = v);
        var palette = Row();
        foreach (var (name, color) in new[] { ("奶油黄", "#FFF1C7"), ("薄荷绿", "#D9F5E6"),
            ("晴空蓝", "#E4EEFF"), ("樱花粉", "#FFE4E9"), ("雾白", "#F5F6F7") })
        {
            var swatch = new RadioButton
            {
                Background = Paint(color),
                IsChecked = note.Color == color,
                Style = (Style)FindResource("Swatch"),
                ToolTip = name
            };
            AutomationProperties.SetName(swatch, name);
            swatch.Checked += (_, _) => { note.Color = color; manager.ApplyAppearance(note); };
            palette.Children.Add(swatch);
        }
        appearance.Children.Add(Setting("背景颜色", palette, divider: true));
        var percent = Label($"{note.Opacity:P0}");
        percent.Width = 48;
        percent.TextAlignment = TextAlignment.Right;
        var slider = new Slider
        {
            Minimum = .08,
            Maximum = 1,
            Value = note.Opacity,
            Width = 164,
            IsMoveToPointEnabled = true,
            SmallChange = .01
        };
        AutomationProperties.SetName(slider, "背景不透明度");
        slider.ValueChanged += (_, _) =>
        {
            note.Opacity = slider.Value;
            percent.Text = $"{note.Opacity:P0}";
            manager.ApplyAppearance(note);
        };
        appearance.Children.Add(Setting("背景不透明度", Actions(slider, percent), divider: true));
    }

    StackPanel ArchivePage()
    {
        var hours = new TextBox { Text = manager.Hours.ToString(), Width = 78 };
        AutomationProperties.SetName(hours, "自动归档等待小时数");
        var status = Label("", 12, "#89B9FF");
        status.Visibility = Visibility.Collapsed;
        status.Margin = new Thickness(0, 0, 0, 12);
        void Apply()
        {
            status.Visibility = Visibility.Visible;
            if (!double.TryParse(hours.Text, out var n) || !(n >= .01 && n <= 87600))
            {
                status.Text = "请输入 0.01 到 87600 之间的小时数";
                hours.SelectAll();
                return;
            }
            manager.SetHours(n);
            status.Text = "已保存";
        }
        hours.KeyDown += (_, e) => { if (e.Key == Key.Enter) Apply(); };
        hours.TextChanged += (_, _) => status.Visibility = Visibility.Collapsed;
        var page = new StackPanel();
        page.Children.Add(Card(Setting("自动归档", Actions(hours, Label("小时"), ActionButton("应用", Apply, true)), "从勾选完成时开始计时"), status));
        page.Children.Add(Section("已归档的待办"));
        var filter = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(source, Dock.Right);
        filter.Children.Add(source);
        filter.Children.Add(Label("搜索"));
        query.Margin = new Thickness(12, 0, 12, 0);
        AutomationProperties.SetName(query, "搜索归档记录");
        filter.Children.Add(query);
        query.TextChanged += (_, _) => Filter();
        source.SelectionChanged += (_, _) => Filter();
        page.Children.Add(filter);
        page.Children.Add(Card(archive));
        return page;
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
            var restore = ActionButton("恢复", () =>
            {
                ArchiveService.SetDone(t, false, DateTimeOffset.UtcNow);
                manager.TasksChanged(s);
            });
            archive.Children.Add(Setting(t.Text, restore, $"{s.Name}   ·   {t.Archived?.LocalDateTime:g}", archive.Children.Count != 0));
        }
        if (archive.Children.Count == 0)
        {
            var empty = Label("暂无匹配的归档记录", 14, "#ABB0BC");
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Margin = new Thickness(0, 36, 0, 36);
            archive.Children.Add(empty);
        }
    }
}
