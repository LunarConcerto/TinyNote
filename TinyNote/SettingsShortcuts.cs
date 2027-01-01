using System.Windows.Automation;
namespace TinyNote;

internal sealed partial class SettingsWindow
{
    readonly Dictionary<Shortcut, (Button Record, Button Clear, TextBlock Feedback)> shortcutRows = [];
    Shortcut? recording;
    StackPanel ShortcutsPage()
    {
        var page = new StackPanel();
        page.Children.Add(Label("点击按键框录制快捷键，按 Esc 取消。全局热键在其他应用中也有效。", 13, "#B7BCC7"));
        void Group(string heading, params (Shortcut Action, string Title)[] rows)
        {
            page.Children.Add(Section(heading));
            var group = new StackPanel();
            foreach (var (action, title) in rows)
            {
                var record = ActionButton("", () => Record(action));
                record.Width = 190;
                AutomationProperties.SetName(record, title + "热键");
                var clear = ActionButton(Hotkeys.Default(action) == null ? "清除" : "重置",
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
            page.Children.Add(Section(heading + "  ·  固定"));
            page.Children.Add(Card(rows.Select((row, i) =>
                Setting(row.Title, Label(row.Keys, 13, "#A7C9FF"), divider: i > 0)).ToArray()));
        }
        Group("全局热键", (Shortcut.Note, "新建记事本"), (Shortcut.Todo, "新建 Todo"),
            (Shortcut.Board, "新建绘图板"), (Shortcut.Settings, "打开设置中心"));
        var tip = Label("用 Ctrl 或 Alt 搭配字母、数字或 F1–F11，可加 Shift。", 12, "#AAB1BE");
        tip.Margin = new Thickness(0, 9, 0, 0);
        page.Children.Add(tip);
        Group("贴纸浏览", (Shortcut.Edit, "进入编辑"), (Shortcut.Collapse, "收起贴纸"), (Shortcut.Delete, "删除贴纸"));
        Group("贴纸编辑", (Shortcut.Finish, "完成编辑"));
        Group("清空后", (Shortcut.UndoClear, "撤销清空"));
        Group("Todo 编辑", (Shortcut.AddTask, "在当前项下方新增待办"), (Shortcut.RemoveTask, "删除当前空项"));
        Reference("贴纸窗口", ("进入编辑", "双击"), ("选中并悬停时缩放", "鼠标滚轮"),
            ("收起贴纸", "Alt + F4"), ("打开上下文菜单", "Shift + F10"));
        Reference("文本编辑", ("剪切", "Ctrl + X"), ("复制", "Ctrl + C"), ("粘贴", "Ctrl + V"),
            ("全选", "Ctrl + A"), ("撤销输入", "Ctrl + Z"), ("重做", "Ctrl + Y"), ("记事本和绘图板文字换行", "Enter"));
        Reference("绘图板选择", ("删除选中内容", "Delete"), ("剪切、复制、粘贴", "Ctrl + X / C / V"), ("全选", "Ctrl + A"));
        Reference("设置与对话框", ("应用归档时间 / 确认新建贴纸组", "Enter"), ("取消热键录制 / 取消新建贴纸组", "Esc"));
        PreviewKeyDown += CaptureKey;
        return page;
    }
    void RefreshShortcut(Shortcut action)
    {
        var (record, clear, feedback) = shortcutRows[action];
        feedback.Visibility = Visibility.Collapsed;
        var chord = manager.Hotkeys.Binding(action);
        record.Content = chord?.ToString() ?? "未设置";
        if (manager.Hotkeys.Unavailable(action)) record.Content += " · 冲突";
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
