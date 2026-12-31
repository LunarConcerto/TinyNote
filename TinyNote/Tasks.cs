using static TinyNote.Ui;
namespace TinyNote;

sealed partial class StickerWindow
{
    readonly StackPanel tasks = new() { Margin = new Thickness(8) };
    void InitTasks()
    {
        surface.Children.Add(new ScrollViewer { Content = tasks, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        tools.Children.Add(Button("＋ 添加待办", () =>
        {
            note.Tasks.Add(new TodoItem());
            RefreshTasks();
            Changed();
            var field = (TextBox)((DockPanel)tasks.Children[tasks.Children.Count - 1]).Children[1];
            field.Focus(); field.BringIntoView();
        }));
        RefreshTasks();
    }
    public void RefreshTasks()
    {
        tasks.Children.Clear();
        foreach (var item in note.Tasks.Where(t => t.Archived == null))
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
            field.IsReadOnly = !editing;
            field.IsHitTestVisible = editing;
            field.Focusable = editing;
            field.FontSize = 16;
            field.TextWrapping = TextWrapping.Wrap;
            field.TextChanged += (_, _) => { item.Text = field.Text; Changed(); };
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
            tasks.Children.Add(row);
        }
        hint.Visibility = !editing && Empty() ? Visibility.Visible : Visibility.Collapsed;
    }
}
