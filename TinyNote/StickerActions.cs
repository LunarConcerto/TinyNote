using System.Windows.Media.Effects;
using static TinyNote.Ui;

namespace TinyNote;

sealed partial class StickerWindow
{
    double zoom;
    bool reloading;

    readonly Border ring = new()
    {
        IsHitTestVisible = false,
        BorderThickness = new Thickness(2),
        BorderBrush = Paint("#287BFF"),
        Effect = new DropShadowEffect
        {
            ShadowDepth = 0, BlurRadius = 10, Opacity = .95, Color = Color.FromRgb(31, 119, 255)
        }
    };

    void SetScale(double value)
    {
        zoom = Math.Clamp(value, .5, 3);
        MinWidth = 220 * zoom;
        MinHeight = 140 * zoom;
        paper.LayoutTransform = new ScaleTransform(zoom, zoom);
        ring.CornerRadius = new CornerRadius(AllowsTransparency ? 12 * zoom : 8);
    }

    void ZoomWheel(object sender, MouseWheelEventArgs e)
    {
        if (!IsActive || !IsMouseOver || moving || ContextMenu.IsOpen || Mouse.Captured != null) return;
        e.Handled = true;
        ZoomAt(e.GetPosition(this), e.Delta);
    }

    internal void ZoomAt(Point pivot, int delta)
    {
        var next = Math.Clamp(zoom + delta / 1200d, .5, 3);
        if (next == zoom) return;
        var factor = next / zoom;
        var width = Width * factor;
        var height = Height * factor;
        SetScale(next);
        Width = width;
        Height = height;
        Left += pivot.X * (1 - factor);
        Top += pivot.Y * (1 - factor);
        Schedule();
    }

    void StickerKeyDown(object sender, KeyEventArgs e)
    {
        if (ContextMenu.IsOpen || dialog) return;
        if (e.Key == Key.System && e.SystemKey == Key.F4) hidden = true;
        if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && note.UndoClear != null)
        {
            e.Handled = true;
            UndoClear();
            return;
        }
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        if (editing && e.Key != Key.Escape) return;
        if (e.Key is not (Key.Enter or Key.Escape or Key.Delete)) return;
        e.Handled = true;
        if (e.IsRepeat) return;
        if (editing) Edit(false);
        else if (e.Key == Key.Enter) Edit(true);
        else if (e.Key == Key.Escape) CollapseSticker();
        else DeleteSticker();
    }

    internal bool NeedsConfirmation() => note.ContentEdited || (note.Kind == Kind.Todo
        ? note.Tasks.Count > 1 || note.Tasks.Any(t => t.Text.Length > 0 || t.Completed != null || t.Archived != null)
        : !Empty());

    void DeleteSticker()
    {
        if (NeedsConfirmation() && MessageBox.Show(this,
            $"将「{note.Name}」移入回收站？可在 {WindowManager.RetentionDays} 天内还原。", "删除贴纸",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        manager.Recycle(note);
    }

    void ClearContent()
    {
        Edit(false);
        Flush();
        if (Empty()) return;
        note.ClearedImages.UnionWith(note.Images());
        note.UndoClear = new(note.Paragraphs, note.Tasks, note.Objects, note.Ink);
        note.Paragraphs = [];
        note.Tasks = note.Tasks.Where(t => t.Archived != null).ToList();
        note.Objects = [];
        note.Ink = [];
        ReloadContent();
    }

    internal void UndoClear()
    {
        if (note.UndoClear is not { } snapshot) return;
        Edit(false);
        note.UndoClear = null;
        note.Paragraphs = snapshot.Paragraphs;
        note.Tasks = snapshot.Tasks;
        note.Objects = snapshot.Objects;
        note.Ink = snapshot.Ink;
        ReloadContent();
    }

    void ReloadContent()
    {
        reloading = true;
        try
        {
            note.ContentEdited = true;
            Store.Save(note);
            if (note.Kind == Kind.Todo) RefreshTasks();
            else
            {
                surface.Children.Clear();
                if (note.Kind == Kind.Note) InitNote();
                else InitBoard();
                surface.Children.Add(hint);
            }
            hint.Visibility = Empty() ? Visibility.Visible : Visibility.Collapsed;
            Focus();
        }
        finally { reloading = false; }
    }
}
