using System.Windows.Automation;
namespace TinyNote;

internal sealed partial class SettingsWindow
{
    readonly Dictionary<Shortcut, (Button Record, Button Clear)> shortcutRows = [];
    readonly TextBlock feedback = Label("", 13, "#FFBD87");
    Shortcut? recording;
    StackPanel ShortcutsPage()
    {
        var page = new StackPanel();
        var help = Label("点击右侧按键框，再按下组合键。TinyNote 在托盘运行时，热键在其他应用中也有效。", 13, "#B7BCC7");
        help.Margin = new Thickness(0, 0, 0, 16);
        page.Children.Add(help);
        var group = new StackPanel();
        foreach (var (action, title) in new[] { (Shortcut.Note, "新建记事本"), (Shortcut.Todo, "新建 Todo"),
            (Shortcut.Board, "新建绘图板"), (Shortcut.Settings, "打开设置中心") })
        {
            var record = ActionButton("", () => Record(action));
            record.Width = 190;
            AutomationProperties.SetName(record, title + "热键");
            var clear = ActionButton("清除", () => { StopRecording(); Assign(action, null); });
            shortcutRows.Add(action, (record, clear));
            group.Children.Add(Setting(title, Actions(record, clear), divider: group.Children.Count > 0));
            RefreshShortcut(action);
        }
        page.Children.Add(Card(group));
        feedback.Margin = new Thickness(0, 12, 0, 8);
        page.Children.Add(feedback);
        page.Children.Add(Label("用 Ctrl 或 Alt 搭配字母、数字或 F1–F11，可加 Shift。按 Esc 取消录制。", 12, "#AAB1BE"));
        PreviewKeyDown += CaptureKey;
        return page;
    }
    void RefreshShortcut(Shortcut action)
    {
        var (record, clear) = shortcutRows[action];
        var chord = manager.Hotkeys.Binding(action);
        record.Content = chord?.ToString() ?? "未设置";
        if (manager.Hotkeys.Unavailable(action)) record.Content += " · 冲突";
        record.ClearValue(BackgroundProperty);
        clear.IsEnabled = chord.HasValue;
    }

    void Record(Shortcut action)
    {
        StopRecording();
        feedback.Text = "";
        recording = action;
        var button = shortcutRows[action].Record;
        button.Focus();
        button.Background = Ui.Paint("#347EF2");
        button.Content = "请按下组合键…";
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
        if (error != null) { feedback.Text = error; return; }
        StopRecording();
        RefreshShortcut(action);
    }
    void StopRecording()
    {
        if (recording is not { } action) return;
        recording = null;
        manager.Hotkeys.Recording = null;
        feedback.Text = "";
        RefreshShortcut(action);
    }
}
