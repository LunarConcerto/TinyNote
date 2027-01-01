using System.Windows.Media.Effects;
using System.Windows.Interop;
using static TinyNote.Ui;

namespace TinyNote;

sealed partial class StickerWindow
{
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

    // An activated sticker can have no WPF keyboard target while focus is
    // transferring from another window. Handle plain Delete before WPF/IME routing.
    void FilterDelete(ref MSG message, ref bool handled)
    {
        const int keyDown = 0x0100, delete = 0x2E;
        if (handled || message.message != keyDown || message.wParam != delete ||
            !IsActive || !IsEnabled || editing || dialog || ContextMenu.IsOpen ||
            message.hwnd != new WindowInteropHelper(this).Handle ||
            Keyboard.Modifiers != ModifierKeys.None ||
            manager.Hotkeys.Binding(Shortcut.Delete) != new KeyChord(ModifierKeys.None, Key.Delete)) return;

        handled = true;
        // Bit 30 distinguishes a held key from the first keydown.
        if ((message.lParam.ToInt64() & (1L << 30)) == 0) DeleteSticker();
    }

    void StickerKeyDown(object sender, KeyEventArgs e)
    {
        if (ContextMenu.IsOpen || dialog) return;
        if (e.Key == Key.System && e.SystemKey == Key.F4) hidden = true;
        var keys = manager.Hotkeys;
        if (note.UndoClear != null && keys.Matches(Shortcut.UndoClear, e))
        {
            e.Handled = true;
            UndoClear();
            return;
        }
        Action action;
        if (editing)
        {
            if (selectedPicture != null && e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None)
            {
                e.Handled = true;
                if (!e.IsRepeat) DeletePicture();
                return;
            }
            if (!keys.Matches(Shortcut.Finish, e)) return;
            action = () => Edit(false);
        }
        else if (keys.Matches(Shortcut.Edit, e)) action = () => Edit(true);
        else if (keys.Matches(Shortcut.Collapse, e)) action = CollapseSticker;
        else if (keys.Matches(Shortcut.Delete, e)) action = DeleteSticker;
        else return;
        e.Handled = true;
        if (!e.IsRepeat) action();
    }

    internal bool NeedsConfirmation() => note.ContentEdited || (note.Kind == Kind.Todo
        ? note.Tasks.Count > 1 || note.Tasks.Any(t => t.Text.Length > 0 || t.Completed != null || t.Archived != null)
        : !Empty());

    void DeleteSticker()
    {
        if (NeedsConfirmation() && MessageBox.Show(this,
            Tr("sticker.confirm", note.Name, WindowManager.RetentionDays), Tr("keys.delete"),
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        manager.Recycle(note);
    }

    void ClearContent()
    {
        Edit(false);
        Flush();
        if (note.Kind == Kind.Todo ? tasks.Children.Count == 0 : Empty()) return;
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
                surface.Children.Add(pictureFrame);
            }
            hint.Visibility = Empty() ? Visibility.Visible : Visibility.Collapsed;
            FocusSticker();
        }
        finally { reloading = false; }
    }
}
