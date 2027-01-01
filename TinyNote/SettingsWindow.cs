using System.Windows.Automation;
using static TinyNote.Ui;
namespace TinyNote;

internal sealed partial class SettingsWindow
{
    Guid? lastDesktop;
    readonly TextBlock desktopGroup = Label("", 12, "#ABB0BC");
    StackPanel Management()
    {
        var create = Actions(Enum.GetValues<Kind>().Select(kind =>
            ActionButton("＋ " + WindowManager.Label(kind), () => manager.Create(kind))).ToArray());
        var page = new StackPanel();
        AutomationProperties.SetName(groupPicker, "当前组");
        groupPicker.SelectionChanged += (_, _) => RenderNotes();
        page.Children.Add(Card(Setting("新建贴纸", create), desktopGroup));
        page.Children.Add(Section("我的贴纸"));
        page.Children.Add(Card(Setting("当前组", groupPicker, "仅筛选下方列表，不切换桌面"), notes));
        return page;
    }

    public void RefreshNotes()
    {
        var active = manager.CurrentGroup;
        desktopGroup.Text = $"新贴纸将加入桌面组「{active.Name}」";
        desktopGroup.Margin = new Thickness(0, 0, 0, 12);
        var selected = lastDesktop == active.Id ? groupPicker.SelectedItem as StickerGroup : active;
        lastDesktop = active.Id;
        var groups = manager.Groups.ToArray();
        if (groupPicker.Items.Count != groups.Length) groupPicker.ItemsSource = groups;
        groupPicker.SelectedItem = selected ?? active;
        RenderNotes();
    }

    void RenderNotes()
    {
        notes.Children.Clear();
        if (groupPicker.SelectedItem is not StickerGroup selected) return;
        foreach (var note in manager.Notes.Where(note => note.GroupId == selected.Id))
        {
            var icon = note.Kind switch
            {
                Kind.Note => Symbol("\uE70B", "#FFCF73", "#473B2B"),
                Kind.Todo => Symbol("\uE73A", "#76DABB", "#203F3D"),
                _ => Symbol("\uED63", "#93B6FF", "#283954")
            };
            var open = manager.IsOpen(note);
            bool current = selected.Id == manager.CurrentGroup.Id;
            var actions = Actions(ActionButton(!current ? "切换并打开" : open ? "定位" : "打开", () =>
                {
                    if (!current) manager.SwitchGroup(note.GroupId);
                    manager.Open(note);
                }));
            var status = !current ? "非桌面组" : open ? "已显示" : "已收起";
            notes.Children.Add(Setting(note.Name, actions, $"{selected.Name}  ·  {status}", true, icon));
        }
        if (notes.Children.Count == 0)
            notes.Children.Add(new TextBlock
            {
                Text = "该组暂无贴纸",
                Margin = new Thickness(0, 20, 0, 20),
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = Paint("#ABB0BC")
            });
    }

    public void RefreshLists()
    {
        RefreshNotes();
        RefreshTrash();
        int index = source.SelectedIndex;
        source.Items.Clear();
        source.Items.Add("全部贴纸");
        foreach (var note in manager.Notes.Where(n => n.Kind == Kind.Todo)) source.Items.Add(note.Name);
        source.SelectedIndex = Math.Clamp(index, 0, source.Items.Count - 1);
        Filter();
    }

    readonly StackPanel trash = new();
    StackPanel TrashPage()
    {
        var page = new StackPanel();
        page.Children.Add(Label($"删除的贴纸保留 {WindowManager.RetentionDays} 天。还原后会回到原贴纸组。", 13, "#B7BCC7"));
        page.Children.Add(Section("已删除的贴纸"));
        page.Children.Add(Card(trash));
        return page;
    }

    void RefreshTrash()
    {
        trash.Children.Clear();
        foreach (var note in manager.Trash.OrderByDescending(n => n.DeletedAt))
        {
            var restore = ActionButton("还原", () => manager.Restore(note), true);
            var purge = ActionButton("彻底删除", () =>
            {
                if (MessageBox.Show(this, $"彻底删除「{note.Name}」？此操作无法撤销。", "TinyNote",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
                    manager.Purge(note);
            });
            var expiry = note.DeletedAt!.Value.AddDays(WindowManager.RetentionDays).LocalDateTime;
            trash.Children.Add(Setting(note.Name, Actions(restore, purge),
                $"{manager.GroupById(note.GroupId).Name}  ·  {expiry:g} 到期", trash.Children.Count > 0));
        }
        if (trash.Children.Count == 0)
        {
            var empty = Label("回收站为空", 14, "#ABB0BC");
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Margin = new Thickness(0, 36, 0, 36);
            trash.Children.Add(empty);
        }
    }

    StackPanel Appearance()
    {
        var page = new StackPanel();
        page.Children.Add(Label("以下设置仅用于新建贴纸，不改变已有贴纸。", 13, "#B7BCC7"));
        page.Children.Add(Section("初始外观"));
        page.Children.Add(Card(appearance));
        var defaults = manager.Defaults;
        void Toggle(string label, bool value, Action<bool> apply)
        {
            var box = new CheckBox { IsChecked = value };
            AutomationProperties.SetName(box, label);
            box.Click += (_, _) =>
            {
                apply(box.IsChecked == true);
                manager.SaveDefaults();
            };
            appearance.Children.Add(Setting(label, box, divider: appearance.Children.Count > 0));
        }
        Toggle("始终置顶", defaults.Pinned, v => defaults.Pinned = v);
        Toggle("毛玻璃背景", defaults.Blur, v => defaults.Blur = v);
        var palette = Row();
        foreach (var (name, color) in StickerAppearance.Palette)
        {
            var swatch = new RadioButton
            {
                Background = Paint(color),
                IsChecked = defaults.Color == color,
                Style = (Style)FindResource("Swatch"),
                ToolTip = name
            };
            AutomationProperties.SetName(swatch, name);
            swatch.Checked += (_, _) => { defaults.Color = color; manager.SaveDefaults(); };
            palette.Children.Add(swatch);
        }
        appearance.Children.Add(Setting("背景颜色", palette, divider: true));
        var percent = Label($"{defaults.Opacity:P0}");
        percent.Width = 48;
        percent.TextAlignment = TextAlignment.Right;
        var slider = new Slider
        {
            Minimum = .08,
            Maximum = 1,
            Value = defaults.Opacity,
            Width = 164,
            IsMoveToPointEnabled = true,
            SmallChange = .01
        };
        AutomationProperties.SetName(slider, "背景不透明度");
        slider.ValueChanged += (_, _) =>
        {
            defaults.Opacity = slider.Value;
            percent.Text = $"{defaults.Opacity:P0}";
            manager.SaveDefaults();
        };
        appearance.Children.Add(Setting("背景不透明度", Actions(slider, percent), divider: true));
        return page;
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
