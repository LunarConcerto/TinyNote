using System;
using System.Linq;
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
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern nint SendMessage(nint hwnd, int msg, nint wparam, nint lparam);
    static void CheckEdge(StickerWindow window)
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        var p = window.PointToScreen(new Point(2, window.ActualHeight / 2));
        var hit = SendMessage(hwnd, 0x84, 0, ((int)p.Y << 16) | ((int)p.X & 65535));
        Require(hit == 10, "resize left edge, hit=" + hit);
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
            using var store = new Store(scratch.FullName);
            var manager = new WindowManager(store);
            StickerWindow Find(Kind k) => app.Windows.OfType<StickerWindow>().Single(w => w.Title.StartsWith(WindowManager.Label(k)));
            manager.Start(); Pump();
            var note = Find(Kind.Note);
            CheckEdge(note);
            Require(note.Topmost, "default topmost");
            Console.WriteLine("Layered fallback: " + note.AllowsTransparency);
            Edit(note, true);
            Require(Get<StackPanel>(note, "toolbar").Visibility == Visibility.Visible, "edit toolbar");
            var editor = Get<RichTextBox>(note, "editor");
            editor.AppendText("第一行 123");
            var bitmap = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Gray8, null, new byte[4], 2);
            var id = store.Import(bitmap);
            typeof(StickerWindow).GetMethod("InsertImage", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(note, [id]);
            foreach (var b in Get<WrapPanel>(note, "tools").Children.OfType<Button>().Skip(1))
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Edit(note, false);
            Require(Get<StackPanel>(note, "toolbar").Visibility == Visibility.Collapsed, "hidden toolbar");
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
            var tw = Find(Kind.Todo); Edit(tw, true);
            ((Button)Get<WrapPanel>(tw, "tools").Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var row = (DockPanel)Get<StackPanel>(tw, "tasks").Children[0];
            ((TextBox)row.Children[1]).Text = "任务";
            var check = (CheckBox)row.Children[0];
            check.IsChecked = true; check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Edit(tw, false);
            var item = manager.Notes.Last().Tasks.Single();
            Require(item.Completed != null, "todo check");
            item.Completed = now.AddDays(-2);
            manager.Settings(); Pump(); manager.Check();
            Require(item.Archived != null, "settings and catch-up");
            manager.Create(Kind.Board); Pump();
            var board = Find(Kind.Board); Edit(board, true);
            var canvas = Get<InkCanvas>(board, "board");
            canvas.Strokes.Add(new Stroke(new StylusPointCollection(new Point[] { new(10, 20), new(30, 40) })));
            Edit(board, false);
            Require(store.Load<Sticker>("notes").Single(s => s.Kind == Kind.Board).Ink.Length > 0, "ink save");
            foreach (Window w in app.Windows.Cast<Window>().ToList()) w.Close();
            var restored = new WindowManager(store);
            restored.Start(); Pump();
            Require(app.Windows.Count == 3 && Get<InkCanvas>(Find(Kind.Board), "board").Strokes.Count == 1, "restart three windows");
            foreach (Window w in app.Windows.Cast<Window>().ToList()) w.Close();
            app.Menu.Items[3].PerformClick();
            Pump();
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { scratch.Delete(true); }
    }
}
