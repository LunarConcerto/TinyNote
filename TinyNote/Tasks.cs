using static TinyNote.Ui;
namespace TinyNote;

sealed partial class StickerWindow
{
    readonly StackPanel tasks = new() { Margin = new Thickness(8) };

    bool removedOnBackspace;
    void InitTasks()
    {
        surface.Children.Add(new ScrollViewer { Content = tasks, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        RefreshTasks();
    }

    public void BeginNewTask() => Edit(true);

    void FocusTask(int index)
    {
        var row = (Border)tasks.Children[index];
        var field = (TextBox)((DockPanel)row.Child).Children[1];
        field.UpdateLayout();
        field.Focus();
        field.CaretIndex = field.Text.Length;
        field.BringIntoView();
    }

    int TaskAt(Point position)
    {
        for (int i = 0; i < tasks.Children.Count; i++)
        {
            var row = (Border)tasks.Children[i];
            if (row.TranslatePoint(new Point(0, row.ActualHeight), surface).Y >= position.Y)
                return i;
        }
        return Math.Max(0, tasks.Children.Count - 1);
    }

    void InsertTask(TodoItem? after)
    {
        var item = new TodoItem();
        int index = after == null ? note.Tasks.Count : note.Tasks.IndexOf(after) + 1;
        note.Tasks.Insert(index, item);
        int visibleIndex = note.Tasks.Take(index).Count(t => t.Archived == null);
        tasks.Children.Insert(visibleIndex, TaskRow(item, visibleIndex > 0));
        Changed();
        FocusTask(visibleIndex);
    }

    void RemoveEmptyTask(TodoItem item)
    {
        int index = note.Tasks.TakeWhile(t => t != item).Count(t => t.Archived == null);
        if (!note.Tasks.Remove(item)) return;
        tasks.Children.RemoveAt(index);
        Changed();
        if (tasks.Children.Count == 0)
        {
            Edit(false);
            return;
        }
        if (index == 0) ((Border)tasks.Children[0]).BorderThickness = new Thickness(0);
        FocusTask(Math.Max(0, index - 1));
    }

    public void RefreshTasks()
    {
        tasks.Children.Clear();
        foreach (var item in note.Tasks.Where(t => t.Archived == null))
            tasks.Children.Add(TaskRow(item, tasks.Children.Count > 0));
        tasks.Visibility = !editing && Empty() ? Visibility.Collapsed : Visibility.Visible;
        hint.Visibility = !editing && Empty() ? Visibility.Visible : Visibility.Collapsed;
    }

    Border TaskRow(TodoItem item, bool separator)
    {
        var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
        var check = new CheckBox
        {
            IsChecked = item.Completed != null,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4),
            Cursor = Cursors.Hand
        };
        row.Children.Add(check);
        var field = Field(item.Text);
        field.ContextMenu = ContextMenu;
        field.IsReadOnly = !editing;
        field.IsHitTestVisible = editing;
        field.Focusable = editing;
        field.FontSize = 16;
        field.TextWrapping = TextWrapping.Wrap;
        field.TextChanged += (_, _) => { item.Text = field.Text; Changed(); };
        field.PreviewKeyDown += (_, e) =>
        {
            if (!editing) return;
            if (!e.IsRepeat) removedOnBackspace = false;
            if (manager.Hotkeys.Matches(Shortcut.AddTask, e))
            {
                e.Handled = true;
                InsertTask(item);
            }
            else if (manager.Hotkeys.Matches(Shortcut.RemoveTask, e) &&
                     (field.Text.Length == 0 || removedOnBackspace))
            {
                e.Handled = true;
                if (e.IsRepeat) return;
                removedOnBackspace = true;
                RemoveEmptyTask(item);
            }
        };
        void StyleTask()
        {
            field.Opacity = check.IsChecked == true ? .55 : 1;
            field.TextDecorations = check.IsChecked == true ? TextDecorations.Strikethrough : null;
        }
        check.Click += (_, _) =>
        {
            ArchiveService.SetDone(item, check.IsChecked == true, DateTimeOffset.UtcNow);
            StyleTask(); Changed();
        };
        StyleTask();
        row.Children.Add(field);
        return new Border
        {
            BorderBrush = Paint("#30203C3A"),
            BorderThickness = new Thickness(0, separator ? 1 : 0, 0, 0),
            Child = row
        };
    }
}
