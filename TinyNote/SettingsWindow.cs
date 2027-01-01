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
        AutomationProperties.SetName(groupPicker, Tr("manage.group"));
        groupPicker.SelectionChanged += (_, _) => RenderNotes();
        page.Children.Add(Card(Setting(Tr("manage.create"), create), desktopGroup));
        page.Children.Add(Section(Tr("manage.list")));
        page.Children.Add(Card(Setting(Tr("manage.group"), groupPicker, Tr("manage.filter")), notes));
        return page;
    }

    public void RefreshNotes()
    {
        var active = manager.CurrentGroup;
        desktopGroup.Text = Tr("manage.destination", active.Name);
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
            var actions = Actions(ActionButton(!current ? Tr("manage.switch") : open ? Tr("manage.find") : Tr("manage.open"), () =>
                {
                    if (!current) manager.SwitchGroup(note.GroupId);
                    manager.Open(note);
                }));
            var status = !current ? Tr("manage.other") : open ? Tr("manage.visible") : Tr("manage.hidden");
            notes.Children.Add(Setting(note.Name, actions, $"{selected.Name}  ·  {status}", true, icon));
        }
        if (notes.Children.Count == 0)
            notes.Children.Add(new TextBlock
            {
                Text = Tr("manage.empty"),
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
        source.Items.Add(Tr("archive.all"));
        foreach (var note in manager.Notes.Where(n => n.Kind == Kind.Todo)) source.Items.Add(note.Name);
        source.SelectedIndex = Math.Clamp(index, 0, source.Items.Count - 1);
        Filter();
    }

    readonly StackPanel trash = new();
    StackPanel TrashPage()
    {
        var page = new StackPanel();
        page.Children.Add(Label(Tr("trash.help", WindowManager.RetentionDays), 13, "#B7BCC7"));
        page.Children.Add(Section(Tr("trash.list")));
        page.Children.Add(Card(trash));
        return page;
    }

    void RefreshTrash()
    {
        trash.Children.Clear();
        foreach (var note in manager.Trash.OrderByDescending(n => n.DeletedAt))
        {
            var restore = ActionButton(Tr("trash.restore"), () => manager.Restore(note), true);
            var purge = ActionButton(Tr("trash.purge"), () =>
            {
                if (MessageBox.Show(this, Tr("trash.confirm", note.Name), "TinyNote",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
                    manager.Purge(note);
            });
            var expiry = note.DeletedAt!.Value.AddDays(WindowManager.RetentionDays).LocalDateTime;
            trash.Children.Add(Setting(note.Name, Actions(restore, purge),
                Tr("trash.expiry", manager.GroupById(note.GroupId).Name, expiry.ToString("g")), trash.Children.Count > 0));
        }
        if (trash.Children.Count == 0)
        {
            var empty = Label(Tr("trash.empty"), 14, "#ABB0BC");
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Margin = new Thickness(0, 36, 0, 36);
            trash.Children.Add(empty);
        }
    }

    StackPanel Appearance()
    {
        var page = new StackPanel();
        page.Children.Add(Label(Tr("look.help"), 13, "#B7BCC7"));
        page.Children.Add(Section(Tr("look.defaults")));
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
        Toggle(Tr("look.pin"), defaults.Pinned, v => defaults.Pinned = v);
        Toggle(Tr("look.blur"), defaults.Blur, v => defaults.Blur = v);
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
        appearance.Children.Add(Setting(Tr("look.color"), palette, divider: true));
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
        AutomationProperties.SetName(slider, Tr("look.opacity"));
        slider.ValueChanged += (_, _) =>
        {
            defaults.Opacity = slider.Value;
            percent.Text = $"{defaults.Opacity:P0}";
            manager.SaveDefaults();
        };
        appearance.Children.Add(Setting(Tr("look.opacity"), Actions(slider, percent), divider: true));
        return page;
    }

    StackPanel ArchivePage()
    {
        var hours = new TextBox { Text = manager.Hours.ToString(), Width = 78 };
        AutomationProperties.SetName(hours, Tr("archive.delay"));
        var status = Label("", 12, "#89B9FF");
        status.Visibility = Visibility.Collapsed;
        status.Margin = new Thickness(0, 0, 0, 12);
        void Apply()
        {
            status.Visibility = Visibility.Visible;
            if (!double.TryParse(hours.Text, out var n) || !(n >= .01 && n <= 87600))
            {
                status.Text = Tr("archive.range");
                hours.SelectAll();
                return;
            }
            manager.SetHours(n);
            status.Text = Tr("archive.saved");
        }
        hours.KeyDown += (_, e) => { if (e.Key == Key.Enter) Apply(); };
        hours.TextChanged += (_, _) => status.Visibility = Visibility.Collapsed;
        var page = new StackPanel();
        page.Children.Add(Card(Setting(Tr("archive.auto"), Actions(hours, Label(Tr("archive.hours")), ActionButton(Tr("archive.apply"), Apply, true)), Tr("archive.help")), status));
        page.Children.Add(Section(Tr("archive.list")));
        var filter = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(source, Dock.Right);
        filter.Children.Add(source);
        filter.Children.Add(Label(Tr("archive.search")));
        query.Margin = new Thickness(12, 0, 12, 0);
        AutomationProperties.SetName(query, Tr("archive.query"));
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
            var restore = ActionButton(Tr("archive.restore"), () =>
            {
                ArchiveService.SetDone(t, false, DateTimeOffset.UtcNow);
                manager.TasksChanged(s);
            });
            archive.Children.Add(Setting(t.Text, restore, $"{s.Name}   ·   {t.Archived?.LocalDateTime:g}", archive.Children.Count != 0));
        }
        if (archive.Children.Count == 0)
        {
            var empty = Label(Tr("archive.empty"), 14, "#ABB0BC");
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Margin = new Thickness(0, 36, 0, 36);
            archive.Children.Add(empty);
        }
    }
}
