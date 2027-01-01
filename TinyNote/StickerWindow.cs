using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using static TinyNote.Ui;

namespace TinyNote;

sealed partial class StickerWindow : Window
{
    readonly WindowManager manager;
    readonly Sticker note;
    readonly Border paper = new() { Padding = new Thickness(8) };
    readonly Grid surface = new();
    readonly TextBlock hint;
    readonly DispatcherTimer debounce = new() { Interval = TimeSpan.FromMilliseconds(380) };
    readonly StickerViewModel model;
    bool editing => model.Editing;
    bool blurRequested;
    bool dirty, appearanceDirty, moving, hidden, dialog, loaded;
    Point? start;
    Store Store => manager.Store;
    internal void RefreshLanguage() => hint.Text = Tr("sticker.hint");
    public StickerWindow(WindowManager manager, Sticker note, bool fallback)
    {
        this.manager = manager; this.note = note;
        FontFamily = manager.FontFor(note.Kind);
        DataContext = model = new StickerViewModel(note);
        SetBinding(TitleProperty, nameof(model.Title));
        SetBinding(TopmostProperty, nameof(model.Pinned));
        paper.SetBinding(Border.BackgroundProperty, nameof(model.Background));
        ShowInTaskbar = false;
        WindowStyle = WindowStyle.None;
        blurRequested = note.Blur;
        AllowsTransparency = fallback || !blurRequested || !Backdrop.Available;
        Background = Brushes.Transparent;
        // A native resize frame can paint an active caption line even on a captionless window.
        ResizeMode = ResizeMode.NoResize;
        FocusVisualStyle = null;
        Focusable = true;
        if (AllowsTransparency) paper.CornerRadius = new CornerRadius(12);
        else
        {
            SourceInitialized += (_, _) =>
            {
                if (!Backdrop.Apply(this)) Dispatcher.InvokeAsync(() => Reopen(true));
            };
            Activated += (_, _) => Backdrop.HideBorder(this);
            Deactivated += (_, _) => Backdrop.HideBorder(this);
        }
        var layout = Store.Position(note.Id);
        SetScale(layout?.Zoom ?? 1);
        var work = SystemParameters.WorkArea;
        Width = layout?.Width ?? (note.Kind == Kind.Board ? 520 : 345);
        Height = layout?.Height ?? (note.Kind == Kind.Board ? 400 : 276);
        var offset = (manager.Notes.IndexOf(note) % 7) * 26;
        Left = layout?.X ?? work.Right - Width - 44 - offset;
        Top = layout?.Y ?? work.Top + 65 + offset;
        if (Left + Width < SystemParameters.VirtualScreenLeft + 50 || Left > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 50 ||
            Top + Height < SystemParameters.VirtualScreenTop + 50 || Top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 50)
        { Left = work.Left + 40; Top = work.Top + 40; }
        ring.SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(IsActive))
        {
            Source = this, Converter = new BooleanToVisibilityConverter()
        });
        var root = new Grid { Children = { new Canvas { Children = { paper } }, ring } };
        root.SizeChanged += (_, e) =>
        {
            if (!applyingZoom) SizePaper(e.NewSize);
        };
        ResizeHandles.Attach(this, root);
        Content = root;
        paper.Child = surface;
        ContextMenu = new ContextMenu { Style = (Style)FindResource("StickerMenu") };
        PreviewMouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowMenu();
        };
        ContextMenuOpening += (_, e) =>
        {
            e.Handled = true;
            if (!ContextMenu.IsOpen) ShowMenu();
        };
        hint = Text(Tr("sticker.hint"), 15);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        hint.Opacity = .57;
        hint.IsHitTestVisible = false;
        if (note.Kind == Kind.Note)
        {
            hint.HorizontalAlignment = HorizontalAlignment.Left;
            hint.VerticalAlignment = VerticalAlignment.Top;
            hint.Margin = new Thickness(6, 3, 0, 0);
        }
        switch (note.Kind)
        {
            case Kind.Note: InitNote(); break;
            case Kind.Todo: InitTasks(); break;
            case Kind.Board: InitBoard(); break;
        }
        surface.Children.Add(hint);

        surface.Background = Brushes.Transparent;
        surface.Focusable = true;
        surface.FocusVisualStyle = null;
        if (note.Kind != Kind.Todo) InitPictures();
        PreviewMouseLeftButtonDown += (_, _) => FinishZoom();
        PreviewMouseLeftButtonDown += Down;
        PreviewMouseLeftButtonUp += (_, _) => start = null;
        PreviewMouseMove += MovePointer;
        PreviewKeyDown += StickerKeyDown;
        PreviewMouseWheel += ZoomWheel;
        Activated += (_, _) =>
        {
            ComponentDispatcher.ThreadFilterMessage += FilterDelete;
            FocusSticker();
        };
        Deactivated += (_, _) =>
        {
            ComponentDispatcher.ThreadFilterMessage -= FilterDelete;
            if (!dialog && IsLoaded) Edit(false);
        };
        Closed += (_, _) => ComponentDispatcher.ThreadFilterMessage -= FilterDelete;
        debounce.Tick += (_, _) => Flush();
        Loaded += (_, _) => { loaded = true; FocusSticker(); Flush(); };
        LocationChanged += (_, _) => Schedule();
        SizeChanged += (_, _) => Schedule();
        Closing += (_, _) => { FinishZoom(); Flush(); loaded = false; };
    }
    void Reopen(bool fallback)
    {
        if (!IsLoaded) return;
        Close();
        manager.Open(note, fallback);
    }
    public void RefreshFont()
    {
        var family = manager.FontFor(note.Kind);
        if (family.Equals(FontFamily)) return;
        FontFamily = family;
        if (note.Kind != Kind.Note) return;
        reloading = true;
        try
        {
            editor.Document.FontFamily = family;
            rules.InvalidateVisual();
        }
        finally { reloading = false; }
    }

    public void RefreshAppearance()
    {
        model.RefreshAppearance();
        if (blurRequested == note.Blur) return;
        blurRequested = note.Blur;
        bool needsLayeredWindow = !blurRequested || !Backdrop.Available;
        if (AllowsTransparency != needsLayeredWindow) Reopen(false);
    }

    static FrameworkElement MenuIcon(string icon)
    {
        if (icon is "width" or "height")
        {
            var path = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M1,2 V14 M15,2 V14 M3,8 H13 M6,5 L3,8 6,11 M10,5 L13,8 10,11"),
                StrokeThickness = 1.25,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 16,
                Height = 16,
                RenderTransformOrigin = new Point(.5, .5),
                RenderTransform = new RotateTransform(icon == "height" ? 90 : 0)
            };
            path.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding
            {
                Path = new PropertyPath(TextBlock.ForegroundProperty),
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(MenuItem), 1)
            });
            return path;
        }
        return new TextBlock { Text = icon, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 15 };
    }

    void ShowMenu()
    {
        var menu = ContextMenu;
        if (menu.IsOpen) return;
        menu.PlacementTarget = this;
        menu.Placement = PlacementMode.MousePoint;
        menu.Items.Clear();
        void Divide() => menu.Items.Add(new Separator { Style = (Style)FindResource("MenuDivider") });
        MenuItem Item(string title, string icon, string shortcut = "")
        {
            var item = new MenuItem
            {
                Header = title,
                Icon = MenuIcon(icon),
                InputGestureText = shortcut,
                Style = (Style)FindResource("StickerMenuItem")
            };
            menu.Items.Add(item);
            return item;
        }
        void Add(string title, string icon, Action action, bool selected = false, string shortcut = "")
        {
            var item = Item(title, icon, shortcut);
            item.IsChecked = selected;
            item.Click += (_, _) => action();
        }
        string KeyLabel(Shortcut action) => manager.Hotkeys.Binding(action)?.ToString() ?? "";
        Add(editing ? Tr("keys.finish") : Tr("sticker.edit"), editing ? "\uE73E" : "\uE70F", () => Edit(!editing),
            shortcut: KeyLabel(editing ? Shortcut.Finish : Shortcut.Edit));
        Divide();
        switch (note.Kind)
        {
            case Kind.Note:
                Add(Tr("sticker.insert"), "\uEB9F", () => { Edit(true); PickImage(InsertImage); });
                Add(Tr("sticker.width"), "width", ToggleWidth, note.ColumnWidth != null);
                Add(Tr("sticker.height"), "height", ToggleHeight, note.LineHeight != null);
                break;
            case Kind.Todo:
                Add(Tr("sticker.task"), "\uE710", () =>
                {
                    bool createOnEdit = !editing && tasks.Children.Count == 0;
                    Edit(true);
                    if (!createOnEdit) InsertTask(null);
                }, shortcut: editing ? KeyLabel(Shortcut.AddTask) : "");
                break;
            case Kind.Board:
                foreach (var (name, icon, mode) in new[] { (Tr("board.pen"), "\uED63", Tool.Pen), (Tr("board.line"), "\uE738", Tool.Line),
                    (Tr("board.text"), "\uE8D2", Tool.Text), (Tr("board.image"), "\uEB9F", Tool.Image),
                    (Tr("board.select"), "\uE8B0", Tool.Select), (Tr("board.erase"), "\uE75C", Tool.Erase) })
                    Add(name, icon, () => { Edit(true); Choose(mode); }, editing && tool == mode);
                break;
        }
        if (editing && Keyboard.FocusedElement is TextBoxBase target)
        {
            Divide();
            foreach (var (label, icon, key, command) in new[] {
                (Tr("keys.cut"), "\uE8C6", "Ctrl+X", ApplicationCommands.Cut),
                (Tr("keys.copy"), "\uE8C8", "Ctrl+C", ApplicationCommands.Copy),
                (Tr("keys.paste"), "\uE77F", "Ctrl+V", ApplicationCommands.Paste),
                (Tr("keys.all"), "\uE8B3", "Ctrl+A", ApplicationCommands.SelectAll) })
            {
                var item = Item(label, icon, key);
                item.Command = command;
                item.CommandTarget = target;
            }
        }
        Divide();
        AddAppearanceMenu(Item(Tr("nav.look"), "\uE790"));
        var move = Item(Tr("sticker.move"), "\uE8DE");
        var create = new MenuItem
        {
            Header = Tr("sticker.newGroup"),
            Icon = MenuIcon("\uE710"),
            Style = move.Style
        };
        create.Click += (_, _) =>
        {
            var prompt = new GroupNameDialog(manager) { Owner = this };
            if (prompt.ShowDialog() == true)
                manager.CreateGroupAndMove(note, prompt.GroupName);
        };
        move.Items.Add(create);
        move.Items.Add(new Separator { Style = (Style)FindResource("MenuDivider") });
        foreach (var group in manager.Groups)
        {
            var destination = new MenuItem
            {
                Header = new TextBlock { Text = group.Name, MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis },
                Icon = MenuIcon("\uE8B7"),
                Style = move.Style,
                IsChecked = group.Id == note.GroupId,
                ToolTip = group.Name,
                Tag = group.Id
            };
            destination.Click += (_, _) => manager.MoveToGroup(note, group.Id);
            move.Items.Add(destination);
        }
        Add(Tr("sticker.settings"), "\uE713", manager.Settings);
        Divide();
        Add(Tr("sticker.clear"), "\uE75C", ClearContent);
        if (note.UndoClear != null) Add(Tr("keys.undoClear"), "\uE7A7", UndoClear, shortcut: KeyLabel(Shortcut.UndoClear));
        Add(Tr("keys.hide"), "\uE74A", CollapseSticker, shortcut: editing ? "" : KeyLabel(Shortcut.Collapse));
        Add(Tr("keys.delete"), "\uE74D", DeleteSticker, shortcut: editing ? "" : KeyLabel(Shortcut.Delete));
        menu.IsOpen = true;
    }
    internal void CollapseSticker()
    {
        hidden = true;
        Close();
    }

    void AddAppearanceMenu(MenuItem parent)
    {
        void Toggle(string title, string icon, bool value, Action<bool> set)
        {
            var entry = new MenuItem { Header = title, Icon = MenuIcon(icon), Style = parent.Style, IsChecked = value };
            entry.Click += (_, _) => { set(!value); manager.ApplyAppearance(note); };
            parent.Items.Add(entry);
        }
        Toggle(Tr("look.pin"), "\uE718", note.Pinned, v => note.Pinned = v);
        Toggle(Tr("look.blur"), "\uE81E", note.Blur, v => note.Blur = v);
        parent.Items.Add(new Separator { Style = (Style)FindResource("MenuDivider") });
        foreach (var (name, color) in StickerAppearance.Palette)
        {
            var entry = new MenuItem
            {
                Header = name,
                Style = parent.Style,
                IsChecked = note.Color == color,
                Icon = new System.Windows.Shapes.Ellipse
                {
                    Width = 16,
                    Height = 16,
                    Fill = Paint(color),
                    Stroke = Paint("#35233B38")
                }
            };
            entry.Click += (_, _) => { note.Color = color; manager.ApplyAppearance(note); };
            parent.Items.Add(entry);
        }
        parent.Items.Add(new Separator { Style = (Style)FindResource("MenuDivider") });
        var label = new TextBlock { Text = Tr("look.opacity") + $"   {note.Opacity:P0}", Foreground = Paint("#233B38") };
        var slider = new Slider
        {
            Width = 172,
            Minimum = .08,
            Maximum = 1,
            Value = note.Opacity,
            SmallChange = .01,
            IsMoveToPointEnabled = true,
            Margin = new Thickness(0, 5, 0, 0)
        };
        System.Windows.Automation.AutomationProperties.SetName(slider, Tr("look.opacity"));
        slider.ValueChanged += (_, _) =>
        {
            note.Opacity = slider.Value;
            label.Text = Tr("look.opacity") + $"   {note.Opacity:P0}";
            model.RefreshAppearance();
            appearanceDirty = true;
            Schedule();
        };
        parent.Items.Add(new MenuItem
        {
            Header = new StackPanel { Children = { label, slider } },
            StaysOpenOnClick = true,
            Style = (Style)FindResource("MenuSlider")
        });
    }

    void FocusSticker()
    {
        // A Window is a focus scope and can restore its last editor instead of
        // taking keyboard focus. Give browsing commands a concrete input target.
        if (IsActive && !editing && !ContextMenu.IsOpen) Keyboard.Focus(surface);
    }

    void Down(object sender, MouseButtonEventArgs e)
    {
        if (editing && note.Kind == Kind.Board) DiscardEmptyText(e.OriginalSource as DependencyObject);
        if (editing || e.Source is CheckBox or ScrollBar or Thumb) return;
        for (var child = e.OriginalSource as Visual; child != null; child = VisualTreeHelper.GetParent(child) as Visual)
            if (child is CheckBox or ScrollBar or Thumb) return;
        e.Handled = true;
        if (e.ClickCount == 2)
        {
            start = null;
            var position = e.GetPosition(surface);
            int row = note.Kind == Kind.Todo ? TaskAt(position) : 0;
            Edit(true);
            if (row > 0) FocusTask(row);
            if (note.Kind == Kind.Note && editor.GetPositionFromPoint(position, true) is { } caret)
                editor.CaretPosition = caret;
        }
        else { FocusSticker(); start = e.GetPosition(this); }
    }
    void MovePointer(object sender, MouseEventArgs e)
    {
        if (editing || moving || start is not { } p || e.LeftButton != MouseButtonState.Pressed) return;
        var delta = e.GetPosition(this) - p;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        start = null; moving = true;
        try { DragMove(); } finally { moving = false; }
    }
    void Edit(bool value)
    {
        if (editing == value) return;
        ResetPictures();
        model.SetEditing(value);

        if (note.Kind == Kind.Note)
        {
            editor.IsReadOnly = !value;
            editor.Focusable = value;
            editor.ForceCursor = !value;
            editor.Cursor = value ? Cursors.IBeam : Cursors.Arrow;
            if (value) editor.Focus();
        }
        if (note.Kind == Kind.Todo)
        {
            RefreshTasks();
            if (value)
            {
                if (tasks.Children.Count == 0) InsertTask(null);
                else FocusTask(0);
            }
        }
        if (note.Kind == Kind.Board) { board.IsHitTestVisible = value; Choose(Tool.Pen); }
        hint.Visibility = !value && Empty() ? Visibility.Visible : Visibility.Collapsed;
        if (!value)
        {
            FocusSticker();
            Flush();
        }
    }
    bool Empty() => note.Kind switch
    {
        Kind.Todo => !note.Tasks.Any(t => t.Archived == null && (t.Text.Length > 0 || t.Completed != null))
            && note.Tasks.Count(t => t.Archived == null) <= 1,
        Kind.Board => board.Children.Count == 0 && board.Strokes.Count == 0,
        _ => !HasText()
    };
    void Schedule()
    {
        if (!loaded) return;
        debounce.Stop(); debounce.Start();
    }
    void Changed()
    {
        if (!loaded || reloading) return;
        note.ContentEdited = true;
        note.UndoClear = null;
        dirty = true;
        Schedule();
    }
    internal void Flush()
    {
        debounce.Stop();
        if (!loaded) return;
        if (dirty)
        {
            if (note.Kind == Kind.Note) CaptureNote();
            if (note.Kind == Kind.Board) CaptureBoard();
        }
        if (dirty || appearanceDirty)
        {
            Store.Save(note);
            dirty = appearanceDirty = false;
        }
        Store.Write("layouts", note.Id, new Layout(Left, Top, Width, Height, !hidden, zoom));
        if (!editing) hint.Visibility = Empty() ? Visibility.Visible : Visibility.Collapsed;
    }
}
