using System.Windows.Automation;
namespace TinyNote;

internal sealed partial class SettingsWindow
{
    readonly Dictionary<Shortcut, (Button Record, Button Clear, TextBlock Feedback)> shortcutRows = [];
    Shortcut? recording;
    StackPanel ShortcutsPage()
    {
        var page = new StackPanel();
        page.Children.Add(Label(Tr("keys.help"), 13, "#B7BCC7"));
        void Group(string heading, params (Shortcut Action, string Title)[] rows)
        {
            page.Children.Add(Section(heading));
            var group = new StackPanel();
            foreach (var (action, title) in rows)
            {
                var record = ActionButton("", () => Record(action));
                record.Width = 190;
                AutomationProperties.SetName(record, Tr("keys.label", title));
                var clear = ActionButton(Hotkeys.Default(action) == null ? Tr("keys.clear") : Tr("keys.reset"),
                    () => { StopRecording(); Assign(action, null); });
                var feedback = Label("", 13, "#FFBD87");
                feedback.Visibility = Visibility.Collapsed;
                feedback.Margin = new Thickness(0, 0, 0, 10);
                shortcutRows.Add(action, (record, clear, feedback));
                group.Children.Add(Setting(title, Actions(record, clear), divider: group.Children.Count > 0));
                group.Children.Add(feedback);
                RefreshShortcut(action);
            }
            page.Children.Add(Card(group));
        }
        void Reference(string heading, params (string Title, string Keys)[] rows)
        {
            page.Children.Add(Section(Tr("keys.fixed", heading)));
            page.Children.Add(Card(rows.Select((row, i) =>
                Setting(row.Title, Label(row.Keys, 13, "#A7C9FF"), divider: i > 0)).ToArray()));
        }
        Group(Tr("keys.global"), (Shortcut.Note, Tr("tray.note")), (Shortcut.Todo, Tr("tray.todo")),
            (Shortcut.Board, Tr("tray.board")), (Shortcut.Settings, Tr("keys.settings")));
        var tip = Label(Tr("keys.hint"), 12, "#AAB1BE");
        tip.Margin = new Thickness(0, 9, 0, 0);
        page.Children.Add(tip);
        Group(Tr("keys.browse"), (Shortcut.Edit, Tr("keys.edit")), (Shortcut.Collapse, Tr("keys.hide")), (Shortcut.Delete, Tr("keys.delete")));
        Group(Tr("keys.editing"), (Shortcut.Finish, Tr("keys.finish")));
        Group(Tr("keys.cleared"), (Shortcut.UndoClear, Tr("keys.undoClear")));
        Group(Tr("keys.todo"), (Shortcut.AddTask, Tr("keys.add")), (Shortcut.RemoveTask, Tr("keys.remove")));
        Reference(Tr("keys.window"), (Tr("keys.edit"), Tr("keys.doubleClick")), (Tr("keys.zoom"), Tr("keys.wheel")),
            (Tr("keys.hide"), "Alt + F4"), (Tr("keys.menu"), "Shift + F10"));
        Reference(Tr("keys.text"), (Tr("keys.cut"), "Ctrl + X"), (Tr("keys.copy"), "Ctrl + C"), (Tr("keys.paste"), "Ctrl + V"),
            (Tr("keys.all"), "Ctrl + A"), (Tr("keys.undo"), "Ctrl + Z"), (Tr("keys.redo"), "Ctrl + Y"), (Tr("keys.line"), "Enter"));
        Reference(Tr("keys.board"), (Tr("keys.removeSelection"), "Delete"), (Tr("keys.clipboard"), "Ctrl + X / C / V"), (Tr("keys.all"), "Ctrl + A"));
        Reference(Tr("keys.pictures"), (Tr("keys.imageRatio"), Tr("keys.ctrlDrag")), (Tr("keys.imageDelete"), "Delete"));
        Reference(Tr("keys.dialogs"), (Tr("keys.accept"), "Enter"), (Tr("keys.cancel"), "Esc"));
        PreviewKeyDown += CaptureKey;
        return page;
    }
    void RefreshShortcut(Shortcut action)
    {
        var (record, clear, feedback) = shortcutRows[action];
        feedback.Visibility = Visibility.Collapsed;
        var chord = manager.Hotkeys.Binding(action);
        record.Content = chord?.ToString() ?? Tr("keys.none");
        if (manager.Hotkeys.Unavailable(action)) record.Content = Tr("keys.conflict", record.Content);
        record.ClearValue(BackgroundProperty);
        clear.IsEnabled = chord != Hotkeys.Default(action);
    }

    void Record(Shortcut action)
    {
        StopRecording();
        recording = action;
        var button = shortcutRows[action].Record;
        button.Focus();
        button.Background = Ui.Paint("#347EF2");
        button.Content = Tr("keys.record");
        manager.Hotkeys.Recording = chord => Assign(action, chord);
    }

    void CaptureKey(object sender, KeyEventArgs e)
    {
        if (recording is not { } action) return;
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape) { StopRecording(); return; }
        if (e.IsRepeat || key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or
            Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        Assign(action, new KeyChord(Keyboard.Modifiers, key));
    }
    void Assign(Shortcut action, KeyChord? chord)
    {
        var error = manager.Hotkeys.Assign(action, chord);
        if (error != null)
        {
            var feedback = shortcutRows[action].Feedback;
            feedback.Text = error;
            feedback.Visibility = Visibility.Visible;
            feedback.BringIntoView();
            return;
        }
        StopRecording();
        RefreshShortcut(action);
    }
    void StopRecording()
    {
        if (recording is not { } action) return;
        recording = null;
        manager.Hotkeys.Recording = null;
        RefreshShortcut(action);
    }
}
