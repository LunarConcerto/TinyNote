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
    static void Press(TextBox field, Key input, bool handled = true)
    {
        var key = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(field), 0, input)
        { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        field.RaiseEvent(key);
        Require(key.Handled == handled, $"{input} handled={handled}");
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern nint SendMessage(nint hwnd, int msg, nint wparam, nint lparam);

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
        Require(settings.Nav.Items.Count == 5, "settings navigation");
        for (int i = 0; i < 5; i++)
        {
            settings.Nav.SelectedIndex = i;
            Pump();
            settings.UpdateLayout();
            Require(settings.Body.Content is StackPanel && settings.Heading.Text.Length > 0, $"settings page {i}");
            if (i == 1)
            {
                var picker = Controls<ComboBox>(settings.Body).Single();
                Require(picker.Text == "Todo 1", "selected name in appearance picker");
                picker.IsDropDownOpen = true;
                Pump();
                var option = (ComboBoxItem)picker.ItemContainerGenerator.ContainerFromIndex(0);
                Require(Controls<TextBlock>(option).Any(t => t.Text == "记事本 1"), "sticker names in dropdown");
                picker.IsDropDownOpen = false;
            }
            if (i == 3)
            {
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
    [STAThread]
    static int Main()
    {
        var scratch = Directory.CreateTempSubdirectory("TinyNote-");
        try
        {
            Require(App.DataDirectory(scratch.FullName) == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TinyNote"), "installed data path");
            File.WriteAllText(Path.Combine(scratch.FullName, "portable.flag"), "");
            Require(App.DataDirectory(scratch.FullName) == Path.Combine(scratch.FullName, "Data"), "portable data path");
            var app = new App(App.DataDirectory(scratch.FullName), Guid.NewGuid().ToString());
            app.InitializeComponent();
            Pump();
            var menu = (System.Windows.Forms.ToolStripMenuItem)app.Menu.Items[0];
            Require(menu.DropDownItems.Count == 3, "tray submenu");
            foreach (System.Windows.Forms.ToolStripItem child in menu.DropDownItems) child.PerformClick();
            app.Menu.Items[1].PerformClick();
            Pump();
            Require(app.Windows.Count == 5, "tray opens all editors and settings");
            foreach (Window window in app.Windows.Cast<Window>().ToList()) window.Close();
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
            manager.Settings(manager.Notes.Last()); Pump(); manager.Check();
            Require(app.Windows.OfType<SettingsWindow>().Count() == 1, "single settings window");
            var settings = app.Windows.OfType<SettingsWindow>().Single();
            Require(settings.Nav.SelectedIndex == 1, "open selected sticker appearance");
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
            var canvas = Get<InkCanvas>(board, "board");
            Require(canvas.EditingMode == InkCanvasEditingMode.Select, "board tool from menu");
            canvas.Strokes.Add(new Stroke(new StylusPointCollection(new Point[] { new(10, 20), new(30, 40) })));
            Edit(board, false);
            Require(store.Load<Sticker>("notes").Single(s => s.Kind == Kind.Board).Ink.Length > 0, "ink save");
            foreach (Window w in app.Windows.Cast<Window>().ToList()) w.Close();
            using var restored = new WindowManager(store);
            restored.Start(); Pump();
            Require(app.Windows.Count == 3 && Get<InkCanvas>(Find(Kind.Board), "board").Strokes.Count == 1, "restart three windows");
            foreach (Window w in app.Windows.Cast<Window>().ToList()) w.Close();
            app.Menu.Items[3].PerformClick();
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
