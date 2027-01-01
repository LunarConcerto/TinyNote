using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Documents;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Reflection;
using System.IO;
using TinyNote;
using Localization = TinyNote.Localization;

class Program
{
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    static extern int GetWindowLong(nint hwnd, int index);
    static void CheckEdge(StickerWindow window)
    {
        window.Activate();
        Pump();
        var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        const int nativeFrame = 0x00C00000 | 0x00040000; // WS_CAPTION | WS_THICKFRAME
        Require((GetWindowLong(hwnd, -16) & nativeFrame) == 0, "no active native frame");
        foreach (var x in new[] { 2, window.ActualWidth / 2, window.ActualWidth - 2 })
            foreach (var y in new[] { 2, window.ActualHeight / 2, window.ActualHeight - 2 })
            {
                if (x == window.ActualWidth / 2 && y == window.ActualHeight / 2) continue;
                var hit = window.InputHitTest(new Point(x, y)) as DependencyObject;
                while (hit != null && hit is not System.Windows.Controls.Primitives.Thumb)
                    hit = VisualTreeHelper.GetParent(hit);
                Require(hit != null, $"resize handle at {x},{y}");
            }
        var bounds = ResizeHandles.Resize(new Rect(100, 200, 320, 240), -1, -1, 250, 180, 220, 140);
        Require(bounds == new Rect(200, 300, 220, 140), "opposite corner anchored at minimum size");
    }
    static void Require(bool ok, string test)
    {
        if (!ok) throw new Exception(test);
        Console.WriteLine("PASS " + test);
    }
    static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    static void WaitZoom(StickerWindow w)
    {
        Pump();
        Require(Get<DispatcherOperation>(w, "pendingZoom") == null, "zoom completes");
    }
    static T Get<T>(StickerWindow w, string name) => (T)typeof(StickerWindow)
        .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(w)!;
    static void Edit(StickerWindow w, bool value) => typeof(StickerWindow)
        .GetMethod("Edit", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(w, [value]);
    static void MenuAction(StickerWindow window, string name)
    {
        var menu = window.ContextMenu;
        window.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right)
        { RoutedEvent = UIElement.PreviewMouseRightButtonUpEvent });
        Pump();
        Require(menu.IsOpen, "open menu on right click");
        var item = menu.Items.OfType<MenuItem>().Single(i => i.Header as string == name);
        Require(item.Style == window.FindResource("StickerMenuItem") && item.Icon != null, "styled menu item");
        menu.IsOpen = false;
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Pump();
    }
    static TextBox TaskField(StackPanel rows, int index) =>
        (TextBox)((DockPanel)((Border)rows.Children[index]).Child).Children[1];

    static void Enter(TextBox field) => Press(field, Key.Enter);
    static void Press(UIElement field, Key input, bool handled = true)
    {
        // Synthetic key events still read the real desktop's modifier state.
        for (int i = 0; i < 100 && Keyboard.Modifiers != ModifierKeys.None; i++)
        {
            System.Threading.Thread.Sleep(20);
            Pump();
        }
        Require(Keyboard.Modifiers == ModifierKeys.None, "keyboard modifiers released");
        var key = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(field), 0, input)
        { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        field.RaiseEvent(key);
        Require(key.Handled == handled, $"{input} handled={handled}");
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern nint SendMessage(nint hwnd, int msg, nint wparam, nint lparam);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PostMessage(nint hwnd, int msg, nint wparam, nint lparam);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern nint GetWindow(nint hwnd, uint command);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern nint GetDlgItem(nint hwnd, int id);

    static void CheckFirstDelete(StickerWindow window)
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        var observer = System.Threading.Tasks.Task.Run(() =>
        {
            for (int i = 0; i < 300; i++)
            {
                var popup = GetWindow(hwnd, 6); // GW_ENABLEDPOPUP
                if (popup != 0 && popup != hwnd && GetWindow(popup, 4) == hwnd &&
                    GetDlgItem(popup, 6) != 0 && GetDlgItem(popup, 7) != 0)
                    return PostMessage(popup, 0x111, 7, 0); // Cancel this test window's confirmation with No.
                System.Threading.Thread.Sleep(10);
            }
            return false;
        });
        PostMessage(hwnd, 0x100, 0x2E, 0x01530001);
        PostMessage(hwnd, 0x101, 0x2E, unchecked((int)0xC1530001));
        while (!observer.IsCompleted) { Pump(); System.Threading.Thread.Sleep(10); }
        Pump();
        Require(observer.Result && window.IsVisible, "first queued Delete opens confirmation and No preserves edited sticker");
    }

    static void CheckHotkeys(string root)
    {
        using var store = new Store(Path.Combine(root, "Keys"));
        using var otherStore = new Store(Path.Combine(root, "Busy"));
        using var other = new Hotkeys(otherStore, _ => { });
        var mods = ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift;
        var chord = new KeyChord(mods, Key.F9);
        var busy = new KeyChord(mods, Key.F10);
        Shortcut? invoked = null;
        using (var keys = new Hotkeys(store, action => invoked = action))
        {
            Require(keys.Assign(Shortcut.Note, new KeyChord(ModifierKeys.None, Key.A)) != null, "reject plain keys");
            Require(keys.Assign(Shortcut.Note, chord) == null, "register global shortcut");
            Require(keys.Assign(Shortcut.Todo, chord) != null, "reject duplicate");
            Require(other.Assign(Shortcut.Board, busy) == null && keys.Assign(Shortcut.Note, busy) != null &&
                keys.Binding(Shortcut.Note) == chord, "keep previous shortcut on OS conflict");
            var source = (System.Windows.Interop.HwndSource)typeof(Hotkeys)
                .GetField("source", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(keys)!;
            SendMessage(source.Handle, 0x312, 1, 0);
            Require(invoked == Shortcut.Note, "dispatch registered action");
            invoked = null;
            KeyChord? recorded = null;
            keys.Recording = value => recorded = value;
            SendMessage(source.Handle, 0x312, 1, 0);
            Require(invoked == null && recorded == chord, "record without invoking");
        }
        using var restored = new Hotkeys(store, _ => { });
        Require(restored.Binding(Shortcut.Edit) == restored.Binding(Shortcut.AddTask), "different contexts share Enter");
        Require(restored.Assign(Shortcut.Delete, new KeyChord(ModifierKeys.None, Key.Enter)) != null, "reject local conflict");
        Require(restored.Assign(Shortcut.Edit, new KeyChord(ModifierKeys.None, Key.F2)) == null, "custom local shortcut");
        using (var reload = new Hotkeys(store, _ => { }))
            Require(reload.Binding(Shortcut.Edit)?.Key == Key.F2 && !reload.Unavailable(Shortcut.Edit), "persist local shortcut without global registration");
        Require(restored.Assign(Shortcut.Edit, null) == null && restored.Binding(Shortcut.Edit)?.Key == Key.Enter, "reset local shortcut");
        Require(restored.Binding(Shortcut.Note) == chord && !restored.Unavailable(Shortcut.Note), "restore binding");
        Require(restored.Assign(Shortcut.Note, null) == null && other.Assign(Shortcut.Todo, chord) == null, "clear and release binding");
    }

    static IEnumerable<T> Controls<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) yield return match;
            foreach (var nested in Controls<T>(child)) yield return nested;
        }
    }

    static void CheckSettings(SettingsWindow settings, WindowManager manager)
    {
        Require(settings.Nav.Items.Count == 9, "settings navigation");
        for (int i = 0; i < settings.Nav.Items.Count; i++)
        {
            settings.Nav.SelectedIndex = i;
            Pump();
            settings.UpdateLayout();
            Require(settings.Body.Content is StackPanel && settings.Heading.Text.Length > 0, $"settings page {i}");
            if (i == 0)
                Require(Controls<ComboBox>(settings.Body).Single().Text == "默认", "management group picker");
            if (i == 1)
            {
                Require(!Controls<ComboBox>(settings.Body).Any(), "defaults have no sticker picker");
                var previous = manager.Notes.Select(n => n.Opacity).ToArray();
                Controls<Slider>(settings.Body).Single().Value = .47;
                Require(manager.Defaults.Opacity == .47 && manager.Notes.Select(n => n.Opacity).SequenceEqual(previous),
                    "global opacity leaves existing stickers alone");
            }
            if (i == 2)
            {
                var pickers = Controls<ComboBox>(settings.Body).ToArray();
                Require(pickers.Length == 4 && pickers.All(p => p.Items.Count == Fonts.SystemFontFamilies.Count + 1), "installed font lists");
                Require(pickers[0].Text == "系统默认" && pickers[1].Text == "跟随全局", $"font defaults {pickers[0].Text}");
                pickers[0].Text = "Arial";
                pickers[1].Text = "Consolas";
                Pump();
                Require(manager.FontFor(Kind.Todo).Source == "Arial" && manager.FontFor(Kind.Note).Source == "Consolas", "font overrides");
                var samples = Controls<TextBlock>(settings.Body).Where(t => t.Text == "今天的计划  Aa 123").ToArray();
                Require(samples.Length == 4 && samples[1].FontFamily.Source == "Consolas", "live font samples");
                pickers[1].SelectedIndex = 0;
                Require(manager.FontFor(Kind.Note).Source == "Arial", "restore font inheritance");
                pickers[1].Text = "Consolas";
                pickers[0].IsDropDownOpen = true;
                Pump();
                Require(pickers[0].ItemContainerGenerator.ContainerFromIndex(pickers[0].SelectedIndex) != null, "render font dropdown");
                pickers[0].IsDropDownOpen = false;
            }
            if (i == 5)
            {
                var labels = Controls<TextBlock>(settings.Body).Select(t => t.Text).ToList();
                Require(new[] { "全局热键", "贴纸浏览", "贴纸编辑", "Todo 编辑", "撤销清空", "Ctrl + C", "Backspace" }.All(labels.Contains), "shortcut groups");
                var record = Controls<Button>(settings.Body).First();
                record.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(manager.Hotkeys.Recording != null, "shortcut capture started");
                manager.Hotkeys.Recording!(new KeyChord(ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt, Key.F9));
                Require(manager.Hotkeys.Binding(Shortcut.Note)?.Key == Key.F9 && manager.Hotkeys.Recording == null, "shortcut capture saved");
                Controls<Button>(settings.Body).Skip(1).First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(manager.Hotkeys.Binding(Shortcut.Note) == null, "shortcut cleared from settings");
                Pump();
            }
        }
    }
    static MenuItem MoveMenu(StickerWindow window)
    {
        window.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right)
        { RoutedEvent = UIElement.PreviewMouseRightButtonUpEvent });
        Pump();
        var move = window.ContextMenu.Items.OfType<MenuItem>().Single(i => i.Header as string == "移动到贴纸组");
        move.IsSubmenuOpen = true;
        Pump();
        Require(((MenuItem)move.Items[0]).IsVisible, "group submenu renders");
        return move;
    }

    static void CheckGroupMenus(App app)
    {
        var sticker = app.Windows.OfType<StickerWindow>().First();
        var move = MoveMenu(sticker);
        var create = (MenuItem)move.Items[0];
        sticker.ContextMenu.IsOpen = false;
        var dialogTest = app.Dispatcher.InvokeAsync(() =>
        {
            var dialog = app.Windows.OfType<GroupNameDialog>().Single();
            try
            {
                var input = Controls<TextBox>(dialog).Single();
                var confirm = Controls<Button>(dialog).Single(b => b.IsDefault);
                input.Text = "   ";
                Require(!confirm.IsEnabled, "ignore whitespace group name");
                input.Text = " 默认 ";
                Require(!confirm.IsEnabled, "reject duplicate name");
                input.Text = "  工作  ";
                Require(confirm.IsEnabled, "accept group name");
                confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            finally { if (dialog.IsVisible) dialog.Close(); }
        }, DispatcherPriority.ApplicationIdle);
        create.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        dialogTest.Task.GetAwaiter().GetResult();
        Pump();
        Require(!sticker.IsVisible && app.Windows.OfType<StickerWindow>().Count() == 3, "new group hides moved sticker immediately");
        app.Menu.Show(240, 240);
        Pump();
        var trayGroups = (System.Windows.Forms.ToolStripMenuItem)app.Menu.Items[1];
        void CheckSubmenus()
        {
            foreach (var parent in app.Menu.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Where(x => x.HasDropDownItems))
            {
                parent.ShowDropDown();
                Pump();
                var child = parent.DropDown.Bounds;
                var root = app.Menu.Bounds;
                int gap = Math.Max(child.Left - root.Right, root.Left - child.Right);
                Require(gap >= -2 && gap <= 0, $"adjacent tray submenu {parent.Text} gap {gap}");
                parent.HideDropDown();
            }
        }
        CheckSubmenus();
        app.Menu.Close();
        var screen = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        app.Menu.Show(screen.Right - 4, screen.Top + 80);
        Pump();
        CheckSubmenus();
        var entries = trayGroups.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>().ToArray();
        Require(entries.Length == 2 && entries[0].Checked && entries[1].Text == "工作", "tray shows default and new group");
        app.Menu.Close();
        entries[1].PerformClick();
        Pump();
        var moved = app.Windows.OfType<StickerWindow>().Single();
        Require(moved.Title == sticker.Title, "tray switch shows only selected group");
        System.Windows.Forms.ToolStripItem Toggle(string title)
        {
            app.Menu.Show(240, 240);
            Pump();
            var result = app.Menu.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Single(i => i.Text == title);
            app.Menu.Close();
            return result;
        }
        MenuAction(moved, "收起贴纸");
        Toggle("显示全部").PerformClick();
        Pump();
        Require(app.Windows.OfType<StickerWindow>().Count() == 1, "manual collapse all changes tray action");
        Toggle("收起全部").PerformClick();
        Pump();
        Require(!app.Windows.OfType<StickerWindow>().Any(), "collapse from tray");
        Toggle("显示全部").PerformClick();
        Pump();
        moved = app.Windows.OfType<StickerWindow>().Single();
        var back = MoveMenu(moved).Items.OfType<MenuItem>().Single(i => Equals(i.Tag, Guid.Empty));
        moved.ContextMenu.IsOpen = false;
        back.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Pump();
        Require(!app.Windows.OfType<StickerWindow>().Any(), "move to existing group leaves empty desktop");
        Require(!Toggle("显示全部").Enabled, "empty group disables show all");
        entries[0].PerformClick();
        Pump();
        Require(app.Windows.OfType<StickerWindow>().Count() == 4, "return to default group");
    }

    static void CheckRuledPaper(string root)
    {
        using var store = new Store(Path.Combine(root, "Rules"));
        using var owner = new WindowManager(store);
        owner.Start();
        Pump();
        var window = Application.Current.Windows.OfType<StickerWindow>().Single();
        Edit(window, true);
        var editor = Get<RichTextBox>(window, "editor");
        var rules = Get<NoteRules>(window, "rules");
        double[] Lines()
        {
            window.UpdateLayout();
            Pump();
            return VisualTreeHelper.GetDrawing(rules).Children.OfType<GeometryDrawing>()
                .Select(d => d.Geometry.Bounds.Top).ToArray();
        }
        var initial = Lines();
        Require(initial.Length >= 5, "visible ruled lines");
        editor.AppendText("123\r\n1244\r\n\r\n123");
        Lines();
        Edit(window, false);
        window.Activate();
        Pump();
        // Measure the ink in the second row, excluding the rules behind the editor.
        var shot = new RenderTargetBitmap(100, 80, 96, 96, PixelFormats.Pbgra32);
        shot.Render(editor);
        var pixels = new byte[100 * 80 * 4];
        shot.CopyPixels(pixels, 400, 0);
        var inkRows = Enumerable.Range(30, 24)
            .Where(y => Enumerable.Range(0, 90).Any(x => pixels[(y * 100 + x) * 4 + 3] > 100)).ToArray();
        var inkCenter = (inkRows.First() + inkRows.Last() + 1) / 2d;
        var rowCenter = (initial[0] + initial[1]) / 2;
        Require(Math.Abs(inkCenter - rowCenter) <= 2, $"centered digits ({inkCenter} vs {rowCenter})");
        Keyboard.ClearFocus();
        Require(window.IsActive && !window.IsKeyboardFocusWithin, "active sticker without a focused editor");
        CheckFirstDelete(window);
        Edit(window, true);
        editor.SelectAll();
        editor.Selection.Text = "";
        foreach (var input in new[] { "这是一行文字", "\r\n123451", "\r\n124", "\r\n123", "1", "2", "3", "3", "Abc", "\r\n", new string('W', 33) })
        {
            editor.AppendText(input);
            var drawn = Lines();
            Require(drawn.SequenceEqual(initial), $"stable lines after typing {input.Trim()}");
        }
        editor.SelectAll();
        editor.Selection.Text = "";
        Require(Lines().SequenceEqual(initial), "deleting all text leaves rules in place");
        var image = new Image { Width = 100, Height = 81 };
        var inline = new InlineUIContainer(image, editor.CaretPosition);
        editor.CaretPosition = inline.ElementEnd;
        editor.CaretPosition.InsertTextInRun("图片后面的文字");
        Require(Lines().SequenceEqual(initial), "tall image and adjacent text leave rules in place");
        MenuAction(window, "锁定行高");
        var locked = Lines();
        Require(locked[1] - locked[0] == 30, "locked line spacing");
        editor.AppendText("中英混排 123");
        Require(Lines().SequenceEqual(locked), "typing with locked height");
        editor.AppendText(string.Concat(Enumerable.Repeat("\r\n123", 24)));
        editor.UpdateLayout();
        editor.ScrollToVerticalOffset(37);
        var scrolled = Lines();
        Require(editor.VerticalOffset > 0 && Math.Abs(scrolled[0] + editor.VerticalOffset - locked[0] - 30) < 1,
            "rules follow vertical scroll");
        editor.ScrollToHome();
        Require(Lines().SequenceEqual(locked), "scroll home restores paper");
        window.Close();
    }

    static void CheckGroups(string root)
    {
        using var store = new Store(Path.Combine(root, "Groups"));
        var id = Guid.NewGuid();
        store.Write("notes", id, new { Id = id, Name = "旧记事本" });
        using (var owner = new WindowManager(store))
        {
            owner.Start(); Pump();
            var legacy = owner.Notes.Single();
            Require(owner.CurrentGroup == StickerGroup.Default && owner.IsOpen(legacy), "load pre-group data");
            var w = Application.Current.Windows.OfType<StickerWindow>().Single();
            Edit(w, true);
            Get<RichTextBox>(w, "editor").AppendText("未保存的编辑");
            owner.CreateGroupAndMove(legacy, "旅行");
            Require(!owner.IsOpen(legacy) && legacy.Paragraphs.SelectMany(p => p).Any(t => t.Text.Contains("未保存")), "flush pending edits on move");
            owner.Create(Kind.Board);
            var board = owner.Notes.Last();
            MenuAction(Application.Current.Windows.OfType<StickerWindow>().Single(), "收起贴纸");
            owner.SwitchGroup(legacy.GroupId);
            owner.Open(board);
            Require(!owner.IsOpen(board), "cannot show a sticker from an inactive group");
            owner.Settings(); Pump();
            var settings = Application.Current.Windows.OfType<SettingsWindow>().Single();
            var picker = Controls<ComboBox>(settings.Body).Single();
            picker.SelectedIndex = 0; Pump();
            Require(owner.CurrentGroup.Name == "旅行" && owner.IsOpen(legacy) && !owner.IsOpen(board)
                && Controls<TextBlock>(settings.Body).Any(t => t.Text == board.Name), "filter without switching desktop");
            settings.Close();
            owner.Defaults.Color = "#E4EEFF";
            owner.Defaults.Opacity = .59;
            owner.SaveDefaults();
            owner.Create(Kind.Todo);
            var todo = owner.Notes.Last();
            Require(todo.GroupId == legacy.GroupId && owner.IsOpen(todo) && owner.IsOpen(legacy), "new sticker joins selected group");
            Require(todo.Color == "#E4EEFF" && todo.Opacity == .59, "new sticker inherits defaults");
            var todoWindow = Application.Current.Windows.OfType<StickerWindow>().Single(x => x.Title.StartsWith("Todo"));
            todoWindow.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right)
            { RoutedEvent = UIElement.PreviewMouseRightButtonUpEvent });
            Pump();
            var appearance = todoWindow.ContextMenu.Items.OfType<MenuItem>().Single(i => i.Header as string == "贴纸外观");
            appearance.IsSubmenuOpen = true;
            Pump();
            var control = (StackPanel)appearance.Items.OfType<MenuItem>().Single(i => i.Header is StackPanel).Header;
            var slider = control.Children.OfType<Slider>().Single();
            Require(slider.IsVisible, "opacity slider visible in submenu");
            slider.Value = .77;
            var pink = appearance.Items.OfType<MenuItem>().Single(i => i.Header as string == "樱花粉");
            todoWindow.ContextMenu.IsOpen = false;
            pink.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Require(todo.Color == "#FFE4E9" && todo.Opacity == .77 && owner.Defaults.Opacity == .59,
                "sticker appearance independent of defaults");
            owner.ToggleAll();
            Require(!owner.AnyVisible && store.Position(todo.Id)?.Visible == false, "collapse persisted");
            owner.ToggleAll();
            Require(owner.IsOpen(legacy) && owner.IsOpen(todo) && !owner.IsOpen(board), "show all scoped to desktop");
            owner.SwitchGroup(Guid.Empty);
            Require(!owner.IsOpen(board) && !owner.IsOpen(legacy) && !owner.IsOpen(todo), "manual hiding survives switching");
            owner.SwitchGroup(legacy.GroupId);
            foreach (var window in Application.Current.Windows.OfType<StickerWindow>().ToArray()) window.Close();
        }
        using var restored = new WindowManager(store);
        restored.Start(); Pump();
        var local = restored.Notes.Single(n => n.Kind == Kind.Todo);
        Require(local.Opacity == .77 && local.Color == "#FFE4E9" && restored.Defaults.Opacity == .59 &&
            restored.Defaults.Color == "#E4EEFF", "persist appearance and defaults separately");
        Require(restored.CurrentGroup.Name == "旅行" && restored.Groups.Count() == 2 &&
            restored.Notes.Count(restored.IsOpen) == 2 && restored.IsOpen(restored.Notes.First(n => n.Id == id)), "restart restores selected group and membership");
        foreach (var window in Application.Current.Windows.OfType<StickerWindow>().ToArray()) window.Close();
    }

    static void CheckStartup(string root)
    {
        var folder = Path.Combine(root, "测试 Login Items");
        var exe = Path.Combine(root, "Tiny Note 测试.exe");
        File.WriteAllText(exe, "");
        var link = new StartupShortcut(folder, exe);
        using var store = new Store(Path.Combine(root, "StartupTests"));
        var sticker = new Sticker { Name = "Test" };
        store.Save(sticker);
        store.Write("layouts", sticker.Id, new Layout(50, 50, 301, 221, true));
        using var owner = new WindowManager(store);
        owner.Start(trayOnly: true);
        Require(!owner.AnyVisible && store.Position(sticker.Id)!.Visible, "tray-only keeps saved visibility");
        var settings = new SettingsWindow(owner, link);
        settings.Show();
        settings.Nav.SelectedIndex = 6;
        Pump();
        var toggle = Controls<CheckBox>(settings.Body).Single();
        var behavior = Controls<ComboBox>(settings.Body).Single();
        Require(link.Read() == StartupMode.Off && toggle.IsChecked == false && !behavior.IsEnabled, "startup disabled by default");
        void SetEnabled(bool value)
        {
            toggle.IsChecked = value;
            toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Pump();
        }
        SetEnabled(true);
        Require(link.Read() == StartupMode.Restore && behavior.IsEnabled, "startup shortcut with spaces and Unicode");
        behavior.SelectedIndex = 1;
        Pump();
        Require(new StartupShortcut(folder, exe).Read() == StartupMode.TrayOnly, "tray mode saved to shortcut");
        var other = new StartupShortcut(folder, Path.Combine(root, "Other.exe"));
        Require(other.Read() == StartupMode.OtherCopy, "portable copy detected");
        try { other.Set(StartupMode.Restore); throw new Exception("unexpected replacement"); }
        catch (IOException) { Require(link.Read() == StartupMode.TrayOnly, "protect other copy"); }
        behavior.SelectedIndex = 0;
        Require(link.Read() == StartupMode.Restore, "restore mode removes tray argument");
        SetEnabled(false);
        Require(link.Read() == StartupMode.Off && !Directory.EnumerateFiles(folder).Any(), "disable removes only test shortcut");
        settings.Close();
        using var normal = new WindowManager(store);
        normal.Start();
        Pump();
        Require(normal.AnyVisible, "manual launch after tray-only restores stickers");
        foreach (var w in Application.Current.Windows.OfType<StickerWindow>().ToArray()) w.Close();
    }

    static void CheckLanguages(App app, string root)
    {
        SettingsWindow Settings() => app.Windows.OfType<SettingsWindow>().Single();
        var sticker = app.Windows.OfType<StickerWindow>().First();
        var originalTitle = sticker.Title;
        Settings().ShowLanguagePage();
        Pump();
        void Switch(string name)
        {
            var picker = Controls<ComboBox>(Settings().Body).Single();
            picker.SelectedItem = name;
            Pump();
        }
        Require(Localization.Choice == "" && Settings().Heading.Text == "语言", "system language selection");
        Require(!Localization.Codes.Contains("de-DE"), "skip malformed translation");
        Switch("English");
        var english = Settings();
        Require(english.Heading.Text == "Language" && english.Title.Contains("Settings"), "live settings language");
        Require(app.Menu.Items[0].Text == "New" && ((System.Windows.Forms.ToolStripMenuItem)app.Menu.Items[0]).DropDownItems[0].Text == "New note",
            "live tray menu language");
        Require(Get<TextBlock>(sticker, "hint").Text == "Double-click to edit" && sticker.Title == originalTitle,
            "live hints preserve sticker names");
        Require(StickerGroup.Default.Name == "Default" && StickerAppearance.Palette.First().Name == "Butter yellow", "translated group and colors");
        using (var db = new Store(App.DataDirectory(root)))
            Require(db.Load<string>("language").Single() == "en-US", "save language preference");
        for (int i = 0; i < english.Nav.Items.Count; i++)
        {
            english.Nav.SelectedIndex = i;
            Pump();
            Require(english.Heading.Text.All(c => c < 128), "English page " + english.Heading.Text);
        }
        english.ShowLanguagePage();
        Pump();
        Switch("Français");
        Require(Settings().Heading.Text == "Langue" && Localization.Tr("tray.new") == "New" &&
            Localization.Tr("trash.confirm", "X").Contains("X"), "local language pack with English fallback");
        Switch("简体中文");
        Require(Settings().Heading.Text == "语言" && app.Menu.Items[0].Text == "新建", "restore Chinese");
        Switch("跟随系统");
        Require(Localization.Choice == "", "return to automatic language");
    }

    [STAThread]
    static int Main()
    {
        var scratch = Directory.CreateTempSubdirectory("TinyNote-");
        try
        {
            Require(App.DataDirectory(scratch.FullName) == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TinyNote"), "installed data path");
            File.WriteAllText(Path.Combine(scratch.FullName, "portable.flag"), "");
            Require(App.DataDirectory(scratch.FullName) == Path.Combine(scratch.FullName, "Data"), "portable data path");
            System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("zh-CN");
            var packs = Directory.CreateDirectory(Path.Combine(App.DataDirectory(scratch.FullName), "Languages"));
            File.WriteAllText(Path.Combine(packs.FullName, "fr-FR.json"),
                """{"_name":"Français","nav.language":"Langue","trash.confirm":"{8}","tray.tip":""}""");
            File.WriteAllText(Path.Combine(packs.FullName, "de-DE.json"), "{invalid");
            var app = new App(App.DataDirectory(scratch.FullName), Guid.NewGuid().ToString());
            app.InitializeComponent();
            Pump();
            var menu = (System.Windows.Forms.ToolStripMenuItem)app.Menu.Items[0];
            Require(menu.DropDownItems.Count == 3, "tray submenu");
            foreach (System.Windows.Forms.ToolStripItem child in menu.DropDownItems) child.PerformClick();
            app.Menu.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Single(i => i.Text == "设置中心").PerformClick();
            Pump();
            Require(app.Windows.Count == 5, "tray opens all editors and settings");
            CheckLanguages(app, scratch.FullName);
            CheckGroupMenus(app);
            foreach (Window window in app.Windows.Cast<Window>().ToList()) window.Close();
            CheckGroups(scratch.FullName);
            CheckStartup(scratch.FullName);
            CheckRuledPaper(scratch.FullName);
            var now = DateTimeOffset.UtcNow;
            var task = new TodoItem();
            var todo = new Sticker { Kind = Kind.Todo, Tasks = [task] };
            var delay = TimeSpan.FromHours(24);
            ArchiveService.SetDone(task, true, now);
            Require(!ArchiveService.Check(todo, now.AddHours(24).AddTicks(-1), delay), "before deadline");
            ArchiveService.SetDone(task, false, now);
            Require(!ArchiveService.Check(todo, now.AddDays(2), delay), "cancel completion");
            ArchiveService.SetDone(task, true, now.AddHours(1));
            Require(!ArchiveService.Check(todo, now.AddDays(1), delay), "restart clock");
            Require(ArchiveService.Check(todo, now.AddHours(25), delay), "24h exactly");
            Require(!ArchiveService.Check(todo, now.AddHours(26), delay), "archive once");
            ArchiveService.SetDone(task, false, now);
            Require(task.Completed == null && task.Archived == null, "restore");
            CheckHotkeys(scratch.FullName);
            using var store = new Store(scratch.FullName);
            using var manager = new WindowManager(store);
            StickerWindow Find(Kind k) => app.Windows.OfType<StickerWindow>().Single(w => w.Title.StartsWith(WindowManager.Label(k)));
            manager.Start(); Pump();
            var note = Find(Kind.Note);
            CheckEdge(note);
            Require(note.Topmost, "default topmost");
            Console.WriteLine("Layered fallback: " + note.AllowsTransparency);
            var editor = Get<RichTextBox>(note, "editor");
            Require(editor.ForceCursor && editor.Cursor == Cursors.Arrow, "browse cursor");
            MenuAction(note, "编辑");
            Require(!editor.IsReadOnly && !editor.ForceCursor, "edit from context menu");
            Require(Get<Border>(note, "paper").Child is Grid surface && surface.Children.OfType<NoteRules>().Any(), "ruled paper");
            editor.AppendText("第一行 123\n今天要做的事情\n这是一行需要自动换行的笔记，试试文字和横线能不能对齐。");
            var bitmap = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Gray8, null, new byte[4], 2);
            var id = store.Import(bitmap);
            typeof(StickerWindow).GetMethod("InsertImage", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(note, [id]);
            MenuAction(note, "锁定列宽");
            MenuAction(note, "锁定行高");
            MenuAction(note, "完成编辑");
            Require(editor.IsReadOnly && editor.ForceCursor, "return to browsing");
            note.Width = 403;
            note.Close();
            var record = store.Load<Sticker>("notes").Single();
            Require(record.Paragraphs.SelectMany(p => p).Any(t => t.Text.Contains("第一行")), "text persistence");
            Require(record.Paragraphs.SelectMany(p => p).Any(t => t.Image == id), "image persistence");
            Require(record.ColumnWidth > 0 && record.LineHeight > 0, "layout locks");
            manager.Open(manager.Notes.First(), true); Pump();
            CheckEdge(Find(Kind.Note));
            Require(Find(Kind.Note).AllowsTransparency && Find(Kind.Note).Width == 403, "fallback and layout restore");
            manager.Create(Kind.Todo); Pump();
            var tw = Find(Kind.Todo);
            var rows = Get<StackPanel>(tw, "tasks");
            Require(rows.Children.Count == 1 && !TaskField(rows, 0).IsReadOnly, "one editable task on create");
            var first = TaskField(rows, 0);
            Require(first.IsKeyboardFocused, "first task focus");
            var ime = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(first), 0, Key.ImeProcessed)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            first.RaiseEvent(ime);
            Require(rows.Children.Count == 1 && !ime.Handled, "IME key does not create a task");
            Press(first, Key.Back);
            Require(rows.Children.Count == 0 && manager.Notes.Last().Tasks.Count == 0, "delete only empty task");
            MenuAction(tw, "添加待办");
            first = TaskField(rows, 0);
            Enter(first);
            Press(first, Key.Back);
            first = TaskField(rows, 0);
            Require(first.IsKeyboardFocused && ((Border)rows.Children[0]).BorderThickness.Top == 0, "delete first row and repair separator");
            first.Text = "任务";
            Enter(first);
            Press(TaskField(rows, 1), Key.Back);
            Require(first.IsKeyboardFocused && first.CaretIndex == first.Text.Length && first.Text == "任务", "return to previous task");
            Press(first, Key.Back, false);
            first.Text = "任务";
            Enter(first);
            Require(TaskField(rows, 1).IsKeyboardFocused, "focus next task");
            TaskField(rows, 1).Text = "第三项";
            Enter(first);
            TaskField(rows, 1).Text = "第二项";
            var list = manager.Notes.Last().Tasks;
            Require(list.Select(t => t.Text).SequenceEqual(new[] { "任务", "第二项", "第三项" }), "insert after current task");
            Require(((Border)rows.Children[1]).BorderThickness.Top > 0, "task separators");
            var check = (CheckBox)((DockPanel)((Border)rows.Children[0]).Child).Children[0];
            check.IsChecked = true; check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Edit(tw, false);
            var item = manager.Notes.Last().Tasks.First();
            Require(item.Completed != null, "todo check");
            item.Completed = now.AddDays(-2);
            manager.Settings(); Pump(); manager.Check();
            Require(app.Windows.OfType<SettingsWindow>().Count() == 1, "single settings window");
            var settings = app.Windows.OfType<SettingsWindow>().Single();
            Require(settings.Nav.SelectedIndex == 0, "settings opens management");
            var todoNote = manager.Notes.Last();
            todoNote.Pinned = false; todoNote.Color = "#FFE4E9";
            manager.ApplyAppearance(todoNote); Pump();
            Require(!tw.Topmost && ((SolidColorBrush)Get<Border>(tw, "paper").Background).Color == Color.FromRgb(255, 228, 233), "live appearance");
            Require(item.Archived != null, "settings and catch-up");
            Edit(tw, true);
            Enter(TaskField(rows, 0));
            Press(TaskField(rows, 1), Key.Back);
            Edit(tw, false);
            Require(store.Load<Sticker>("notes").Single(n => n.Kind == Kind.Todo).Tasks
                .Select(t => t.Text).SequenceEqual(new[] { "任务", "第二项", "第三项" }),
                "delete middle row without changing archived records");
            manager.Create(Kind.Board); Pump();
            CheckSettings(settings, manager);
            var board = Find(Kind.Board); MenuAction(board, "选择");
            var originalWidth = board.Width;
            var paper = Get<Border>(board, "paper");
            board.SizeChanged += (_, e) => Require(Math.Abs(paper.Width * paper.RenderTransform.Value.M11 - e.NewSize.Width) <= 1, "board scale and window in sync");
            board.ZoomAt(new Point(45, 35), 120);
            WaitZoom(board);
            board.ZoomAt(new Point(49.5, 38.5), -120);
            WaitZoom(board);
            Require(Math.Abs(board.Width - originalWidth) <= 1, "board zoom round trip");
            var canvas = Get<InkCanvas>(board, "board");
            Require(canvas.EditingMode == InkCanvasEditingMode.Select, "board tool from menu");
            board.Activate();
            MenuAction(board, "文字");
            var draft = (TextBox)board.AddObject(new BoardObject(15, 10, 145, 46, "", null));
            draft.UpdateLayout();
            Require(draft.Focus(), "focus board draft");
            Pump();
            canvas.Focus();
            Pump();
            Require(!canvas.Children.Contains(draft), "discard empty board text on blur");
            board.AddObject(new BoardObject(12, 20, 145, 46, "   ", null));
            Edit(board, false);
            Require(canvas.Children.Count == 0, "discard blank board text on exit");
            MenuAction(board, "图片");
            var pictureId = store.Import(bitmap);
            var picture = (Image)board.AddObject(new BoardObject(200, 80, 100, 100, "", pictureId));
            board.UpdateLayout();
            board.HoverPicture(new Point(240, 120));
            Require(Get<Image>(board, "hoveredPicture") == picture, "hover behind canvas selection adorner");
            Require(board.BeginPictureDrag(new Point(240, 120)), "select board image");
            board.DragPicture(new Point(260, 130), false);
            board.EndPictureDrag(true);
            Require(InkCanvas.GetLeft(picture) == 220 && InkCanvas.GetTop(picture) == 90, "move board image");
            Require(board.BeginPictureDrag(new Point(320, 140)), "hit right edge");
            board.DragPicture(new Point(340, 140), false);
            board.EndPictureDrag(true);
            Require(picture.Width == 120 && picture.Height == 100, "free board resize");
            board.BeginPictureDrag(new Point(340, 140));
            board.DragPicture(new Point(400, 140), true);
            board.EndPictureDrag(true);
            Require(picture.Width == 180 && picture.Height == 150 && InkCanvas.GetTop(picture) == 65,
                "Ctrl edge resize keeps aspect and opposite midpoint");
            var corner = PictureFrame.Resize(new Rect(60, 50, 120, 80), -1, -1, new Vector(-30, -20), true);
            Require(corner == new Rect(30, 30, 150, 100), "proportional top left corner");
            var secondPicture = board.AddObject(new BoardObject(20, 30, 100, 100, "", pictureId));
            board.UpdateLayout();
            board.HoverPicture(new Point(40, 55));
            board.UpdateLayout();
            Require(Get<Image>(board, "hoveredPicture") == secondPicture, "preview another image while selected");
            Require(board.BeginPictureDrag(new Point(40, 55)), "switch image selection");
            board.EndPictureDrag(true);
            Press(Get<Grid>(board, "surface"), Key.Delete);
            Require(board.IsVisible && canvas.Children.OfType<Image>().Single() == picture, "delete image without deleting sticker");
            Edit(board, false);
            Require(!board.BeginPictureDrag(new Point(260, 120)), "browsing ignores image manipulation");
            Edit(board, true);
            var box = (TextBox)board.AddObject(new BoardObject(20, 25, 145, 46, "", null));
            Require(box.FontFamily.Source == "Arial" && TaskField(rows, 0).FontFamily.Source == "Arial"
                && Get<RichTextBox>(Find(Kind.Note), "editor").Document.FontFamily.Source == "Consolas", "font propagation");
            box.Text = "第一行\r\n第二行\r\n第三行需要自动换行显示全部内容";
            board.UpdateLayout();
            Require(box.ActualHeight > 80 && box.ExtentHeight <= box.ViewportHeight, $"multiline height {box.ActualHeight}");
            canvas.Strokes.Add(new Stroke(new StylusPointCollection(new Point[] { new(10, 20), new(30, 40) })));
            Edit(board, false);
            Require(store.Load<Sticker>("notes").Single(s => s.Kind == Kind.Board).Ink.Length > 0, "ink save");
            MenuAction(board, "清空");
            Require(Get<InkCanvas>(board, "board").Strokes.Count == 0, "clear strokes");
            Require(Get<TextBlock>(board, "hint").Text == "双击开始编辑", "common board hint");
            board.UndoClear();
            Require(Get<InkCanvas>(board, "board").Strokes.Count == 1, "undo strokes");
            MenuAction(tw, "清空");
            Require(rows.Children.Count == 0 && todoNote.Tasks.Single().Archived != null, "clear keeps archive");
            Require(Get<TextBlock>(tw, "hint").Text == "双击开始编辑", "common todo hint");
            MenuAction(tw, "撤销清空");
            Require(rows.Children.Count == 2 && todoNote.Tasks.Count == 3, "restore todo list");
            note = Find(Kind.Note);
            Require(note.NeedsConfirmation(), "confirm edited note");
            MenuAction(note, "清空");
            Require(manager.Notes.First().Paragraphs.Count == 0, "clear note");
            Require(Get<TextBlock>(note, "hint").Text == "双击开始编辑", "common note hint");
            note.UndoClear();
            Require(manager.Notes.First().Images().Single() == id, "undo image");
            manager.Hotkeys.Assign(Shortcut.Edit, new KeyChord(ModifierKeys.None, Key.F2));
            Press(note, Key.Enter, false);
            Press(note, Key.F2);
            manager.Hotkeys.Assign(Shortcut.Edit, null);
            Require(!Get<RichTextBox>(note, "editor").IsReadOnly, "enter edits");
            note.Activate();
            var rich = Get<RichTextBox>(note, "editor");
            rich.ScrollToHome();
            note.UpdateLayout();
            var embedded = Controls<Image>(rich).Single();
            Point At(double x, double y) => embedded.TranslatePoint(new Point(x, y), Get<Grid>(note, "surface"));
            note.HoverPicture(At(20, 20));
            Require(Get<Image>(note, "hoveredPicture") == embedded, "inline hover");
            Require(note.BeginPictureDrag(At(20, 20)), "select inline image");
            note.EndPictureDrag(true);
            var edge = At(embedded.ActualWidth, 20);
            note.BeginPictureDrag(edge);
            note.DragPicture(edge - new Vector(40, 0), true);
            note.EndPictureDrag(true);
            Require(embedded.Width == 140 && embedded.Height == 140, "proportional note resize");
            note.BeginPictureDrag(At(20, 20));
            var target = rich.Document.ContentEnd.GetInsertionPosition(LogicalDirection.Backward).GetCharacterRect(LogicalDirection.Backward);
            note.DragPicture(new Point(target.X, target.Top + 4), false);
            note.EndPictureDrag(true);
            note.Flush();
            var parts = manager.Notes.First().Paragraphs.SelectMany(p => p).ToList();
            Require(parts.Count(p => p.Image == id) == 1 && parts.FindIndex(p => p.Image == id) > parts.FindIndex(p => p.Text.Contains("第一行")), "reposition inline image after text");
            note.BeginPictureDrag(new Point(2, 2));
            Press(note, Key.Delete, false);
            Press(note, Key.Escape);
            Require(Get<RichTextBox>(note, "editor").IsReadOnly && note.IsVisible, "first escape exits edit");
            var pivot = new Point(100, 50);
            var before = note.PointToScreen(pivot);
            var logical = Get<Border>(note, "paper").Width;
            var sizes = new List<double>();
            note.SizeChanged += (_, e) =>
            {
                sizes.Add(e.NewSize.Width);
                Require(Math.Abs(Get<Border>(note, "paper").RenderTransform.Value.M11 * logical - e.NewSize.Width) < 1,
                    "content scale matches bounds during native resize");
            };
            note.ZoomAt(pivot, 120);
            note.ZoomAt(pivot, 120);
            WaitZoom(note);
            Require(sizes.Count > 0 && sizes.SequenceEqual(sizes.Order()) && logical == Get<Border>(note, "paper").Width, "monotonic zoom with stable logical page");
            Require((note.PointToScreen(new Point(120, 60)) - before).Length < 1.5, "zoom pivot stable");
            note.ZoomAt(new Point(120, 60), -120);
            WaitZoom(note);
            Require(Math.Abs(note.Width - 403 * 1.1) < 1 && Get<Border>(note, "paper").RenderTransform.Value.M11 == 1.1, $"scale window and paper to {note.Width}");
            Press(note, Key.Escape);
            Require(!note.IsVisible, "second escape collapses");
            manager.Open(manager.Notes.First());
            Pump();
            Require(Get<Border>(Find(Kind.Note), "paper").RenderTransform.Value.M11 == 1.1, "zoom restored");
            manager.Create(Kind.Note); Pump();
            var blank = manager.Notes.Last();
            var fresh = app.Windows.OfType<StickerWindow>().Single(w => w.Title == blank.Name + " · TinyNote");
            var ring = Get<Border>(fresh, "ring");
            Require(ring.IsVisible == fresh.IsActive && !ring.IsHitTestVisible, "selection tracks activation without blocking input");
            Require(!fresh.NeedsConfirmation(), "empty sticker skips confirmation");
            fresh.Activate();
            Pump();
            fresh.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent });
            Require(Keyboard.FocusedElement == Get<Grid>(fresh, "surface"), "single click assigns keyboard focus");
            var hwnd = new System.Windows.Interop.WindowInteropHelper(fresh).Handle;
            SendMessage(hwnd, 0x100, 0x2E, 0x01530001); // WM_KEYDOWN, VK_DELETE, first press
            Pump();
            Require(!fresh.IsVisible && manager.Trash.Single() == blank, "delete to bin");
            settings.Nav.SelectedIndex = 4;
            Pump();
            Controls<Button>(settings.Body).Single(b => Equals(b.Content, "还原")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(manager.IsOpen(blank) && manager.Trash.Count == 0, "restore from settings");
            manager.Recycle(blank);
            foreach (Window w in app.Windows.Cast<Window>().ToList()) w.Close();
            using var restored = new WindowManager(store);
            restored.Start(); Pump();
            Require(app.Windows.Count == 3 && Get<InkCanvas>(Find(Kind.Board), "board").Strokes.Count == 1, "restart three windows");
            var restoredBox = Get<InkCanvas>(Find(Kind.Board), "board").Children.OfType<TextBox>().Single();
            var savedPicture = Get<InkCanvas>(Find(Kind.Board), "board").Children.OfType<Image>().Single();
            Require(savedPicture.Width == 180 && savedPicture.Height == 150 && InkCanvas.GetLeft(savedPicture) == 220,
                "board image dimensions and position survive restart");
            Require(restored.Notes.Single(n => n.Kind == Kind.Note).Paragraphs.SelectMany(p => p).Single(p => p.Image == id).Width == 140,
                "inline image dimensions survive restart");
            Require(restoredBox.FontFamily.Source == "Arial" && restored.FontFor(Kind.Note).Source == "Consolas", "font preferences survive restart");
            Require(restoredBox.ActualHeight > 80 && restoredBox.ExtentHeight <= restoredBox.ViewportHeight, "multiline board text after restart");
            var deleted = restored.Trash.Single();
            Require(deleted.Id == blank.Id && !restored.Notes.Contains(deleted), "bin survives restart");
            deleted.DeletedAt = DateTimeOffset.UtcNow.AddDays(-30);
            restored.Check();
            Require(!restored.Trash.Any() && store.Position(blank.Id) == null &&
                !store.Load<Sticker>("notes").Any(s => s.Id == blank.Id), "expire after 30 days");
            var recycled = restored.Notes.Single(s => s.Kind == Kind.Note);
            restored.Recycle(recycled);
            recycled.DeletedAt = DateTimeOffset.UtcNow.AddDays(-29);
            restored.Check();
            Require(restored.Trash.Contains(recycled) && store.Image(id).Source != null, "retain images before expiry");
            restored.Purge(recycled);
            Require(store.Image(id).Source == null, "purge unshared images");
            foreach (Window w in app.Windows.Cast<Window>().ToList()) w.Close();
            app.Menu.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Single(i => i.Text == "退出 TinyNote").PerformClick();
            Pump();
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            Application.Current?.Shutdown(1);
            Pump();
            return 1;
        }
        finally { scratch.Delete(true); }
    }
}
