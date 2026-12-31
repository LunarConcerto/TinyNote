using System.Windows.Shell;
using System.Windows.Controls.Primitives;
using static TinyNote.Ui;

namespace TinyNote;

sealed partial class StickerWindow : Window
{
    readonly WindowManager manager;
    readonly Sticker note;
    readonly Border paper = new() { BorderThickness = new Thickness(1), BorderBrush = Paint("#60FFFFFF") };
    readonly Grid surface = new();
    readonly StackPanel toolbar = new();
    readonly WrapPanel tools = new();
    readonly TextBlock hint;
    readonly DispatcherTimer debounce = new() { Interval = TimeSpan.FromMilliseconds(380) };
    readonly StickerViewModel model;
    bool editing => model.Editing;
    bool dirty, moving, hidden, dialog, loaded;
    Point? start;
    Store Store => manager.Store;
    public StickerWindow(WindowManager manager, Sticker note, bool fallback)
    {
        this.manager = manager; this.note = note;
        DataContext = model = new StickerViewModel(note, Changed);
        SetBinding(TitleProperty, nameof(model.Title));
        SetBinding(TopmostProperty, nameof(model.Pinned));
        paper.SetBinding(Border.BackgroundProperty, nameof(model.Background));
        ShowInTaskbar = false;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = fallback || !note.Blur || !Backdrop.Available;
        Background = Brushes.Transparent;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(6),
            CornerRadius = new CornerRadius(0),
            GlassFrameThickness = new Thickness(AllowsTransparency ? 0 : -1),
            UseAeroCaptionButtons = false
        });
        if (AllowsTransparency) paper.CornerRadius = new CornerRadius(12);
        else SourceInitialized += (_, _) =>
        {
            if (!Backdrop.Apply(this)) Dispatcher.InvokeAsync(() => Reopen(true));
        };
        MinWidth = 220; MinHeight = 140;
        var layout = Store.Position(note.Id);
        var work = SystemParameters.WorkArea;
        Width = layout?.Width ?? (note.Kind == Kind.Board ? 520 : 345);
        Height = layout?.Height ?? (note.Kind == Kind.Board ? 400 : 276);
        var offset = (manager.Notes.IndexOf(note) % 7) * 26;
        Left = layout?.X ?? work.Right - Width - 44 - offset;
        Top = layout?.Y ?? work.Top + 65 + offset;
        if (Left + Width < SystemParameters.VirtualScreenLeft + 50 || Left > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 50 ||
            Top < SystemParameters.VirtualScreenTop || Top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 50)
        { Left = work.Left + 40; Top = work.Top + 40; }
        Content = paper;
        var panel = new DockPanel { Margin = new Thickness(8) };
        paper.Child = panel;
        toolbar.SetBinding(VisibilityProperty, nameof(model.Toolbar));
        DockPanel.SetDock(toolbar, Dock.Top);
        panel.Children.Add(toolbar); panel.Children.Add(surface);
        var bar = new DockPanel { Background = Brushes.Transparent };
        bar.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        toolbar.Children.Add(bar);
        toolbar.Children.Add(tools);
        var actions = Row();
        DockPanel.SetDock(actions, Dock.Right);
        bar.Children.Add(actions);
        var label = Text("⠿  " + note.Name, 12);
        label.TextTrimming = TextTrimming.CharacterEllipsis; label.Cursor = Cursors.SizeAll;
        bar.Children.Add(label);
        actions.Children.Add(Button("外观", Appearance));
        actions.Children.Add(Button("收起", () => { hidden = true; Close(); }, "可从设置中心重新打开"));
        actions.Children.Add(Button("完成", () => Edit(false)));
        hint = Text(note.Kind switch { Kind.Board => "双击开始绘图", Kind.Todo => "双击添加待办", _ => "双击开始记录" }, 15);
        hint.HorizontalAlignment = HorizontalAlignment.Center; hint.Opacity = .57; hint.IsHitTestVisible = false;
        switch (note.Kind)
        {
            case Kind.Note: InitNote(); break;
            case Kind.Todo: InitTasks(); break;
            case Kind.Board: InitBoard(); break;
        }
        surface.Children.Add(hint);

        surface.Background = Brushes.Transparent;
        surface.PreviewMouseLeftButtonDown += Down;
        surface.PreviewMouseLeftButtonUp += (_, _) => start = null;
        surface.PreviewMouseMove += MovePointer;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && editing) { Edit(false); e.Handled = true; }
            if (e.Key == Key.F4 && Keyboard.Modifiers == ModifierKeys.Alt) hidden = true;
        };
        Deactivated += (_, _) => { if (!dialog && IsLoaded) Edit(false); };
        debounce.Tick += (_, _) => Flush();
        Loaded += (_, _) => { loaded = true; Flush(); };
        LocationChanged += (_, _) => Schedule();
        SizeChanged += (_, _) => Schedule();
        Closing += (_, _) => { Flush(); loaded = false; };
    }
    void Reopen(bool fallback)
    {
        if (!IsLoaded) return;
        Close();
        manager.Open(note, fallback);
    }
    void Appearance()
    {
        var menu = new ContextMenu();
        void Add(string title, Action run)
        {
            var item = new MenuItem { Header = title };
            item.Click += (_, _) => run(); menu.Items.Add(item);
        }
        Add(Topmost ? "取消置顶" : "置顶", () => { model.Pinned = !model.Pinned; });
        Add(note.Blur ? "关闭毛玻璃" : "开启毛玻璃", () => { note.Blur = !note.Blur; Changed(); Reopen(false); });
        menu.Items.Add(new Separator());
        foreach (var (name, color) in new[] { ("奶油黄", "#FFF1C7"), ("薄荷绿", "#D9F5E6"), ("晴空蓝", "#E4EEFF"), ("樱花粉", "#FFE4E9"), ("雾白", "#F5F6F7") })
            Add(name, () => { model.SetTint(color, note.Opacity); });
        menu.Items.Add(Text("背景不透明度", 12));
        var slider = new Slider { Minimum = .08, Maximum = 1, Width = 145, Value = note.Opacity, Margin = new Thickness(10) };
        slider.ValueChanged += (_, _) => { model.SetTint(note.Color, slider.Value); };
        menu.Items.Add(slider);
        menu.PlacementTarget = toolbar;
        menu.IsOpen = true;
    }
    void Down(object sender, MouseButtonEventArgs e)
    {
        if (editing || e.Source is CheckBox || e.Source is ScrollBar) return;
        for (var child = e.OriginalSource as Visual; child != null; child = VisualTreeHelper.GetParent(child) as Visual)
            if (child is CheckBox or ScrollBar) return;
        e.Handled = true;
        if (e.ClickCount == 2) { start = null; Edit(true); }
        else start = e.GetPosition(this);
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
        model.SetEditing(value);

        if (note.Kind == Kind.Note)
        {
            editor.IsReadOnly = !value;
            if (value) editor.Focus();
        }
        if (note.Kind == Kind.Todo) RefreshTasks();
        if (note.Kind == Kind.Board) { board.IsHitTestVisible = value; Choose(Tool.Pen); }
        hint.Visibility = !value && Empty() ? Visibility.Visible : Visibility.Collapsed;
        if (!value) Flush();
    }
    bool Empty() => note.Kind switch
    {
        Kind.Todo => !note.Tasks.Any(t => t.Archived == null),
        Kind.Board => board.Children.Count == 0 && board.Strokes.Count == 0,
        _ => !HasText()
    };
    void Schedule()
    {
        if (!loaded) return;
        debounce.Stop(); debounce.Start();
    }
    void Changed() { dirty = true; Schedule(); }
    void Flush()
    {
        debounce.Stop();
        if (!loaded) return;
        if (dirty)
        {
            if (note.Kind == Kind.Note) CaptureNote();
            if (note.Kind == Kind.Board) CaptureBoard();
            Store.Save(note);
            dirty = false;
        }
        Store.Write("layouts", note.Id, new Layout(Left, Top, Width, Height, !hidden));
        if (!editing) hint.Visibility = Empty() ? Visibility.Visible : Visibility.Collapsed;
    }
}
