using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace TinyNote;

enum Shortcut { Note, Todo, Board, Settings, Edit, Collapse, Delete, UndoClear, Finish, AddTask, RemoveTask }

readonly record struct KeyChord(ModifierKeys Modifiers, Key Key)
{
    public bool Valid => (Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0
        && (Modifiers & ModifierKeys.Windows) == 0
        && Key is >= Key.A and <= Key.Z or >= Key.D0 and <= Key.D9 or >= Key.F1 and <= Key.F11;

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(Key switch
        {
            Key.Enter => "Enter", Key.Escape => "Esc", Key.Back => "Backspace",
            >= Key.D0 and <= Key.D9 => (Key - Key.D0).ToString(), _ => Key.ToString()
        });
        return string.Join(" + ", parts);
    }
}

// A message-only window keeps shortcuts working while all stickers and settings are closed.
sealed class Hotkeys : IDisposable
{
    public static KeyChord? Default(Shortcut action) => action switch
    {
        Shortcut.Edit or Shortcut.AddTask => new(ModifierKeys.None, Key.Enter),
        Shortcut.Collapse or Shortcut.Finish => new(ModifierKeys.None, Key.Escape),
        Shortcut.Delete => new(ModifierKeys.None, Key.Delete),
        Shortcut.RemoveTask => new(ModifierKeys.None, Key.Back),
        Shortcut.UndoClear => new(ModifierKeys.Control, Key.Z),
        _ => null
    };

    static bool WhileEditing(Shortcut action) => action is Shortcut.Finish or Shortcut.AddTask or Shortcut.RemoveTask;
    static bool Overlaps(Shortcut a, Shortcut b) =>
        Default(a) == null || Default(b) == null || a == Shortcut.UndoClear || b == Shortcut.UndoClear ||
        WhileEditing(a) == WhileEditing(b);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(nint hwnd, int id);

    const int HotkeyMessage = 0x0312;
    const uint NoRepeat = 0x4000;
    readonly HwndSource source;
    readonly Store store;
    readonly Action<Shortcut> execute;
    readonly Dictionary<Shortcut, KeyChord> bindings;
    readonly Dictionary<Shortcut, int> registered = [];
    public Action<KeyChord>? Recording { get; set; }

    public Hotkeys(Store store, Action<Shortcut> execute)
    {
        this.store = store;
        this.execute = execute;
        bindings = store.Load<Dictionary<Shortcut, KeyChord>>("hotkeys").FirstOrDefault() ?? [];
        source = new HwndSource(new HwndSourceParameters("TinyNote.Hotkeys")
        {
            ParentWindow = new IntPtr(-3),
            WindowStyle = 0
        });
        source.AddHook(Handle);
        foreach (var (action, chord) in bindings)
            if (Default(action) == null && chord.Valid && Register(chord, (int)action + 1))
                registered[action] = (int)action + 1;
    }

    bool Register(KeyChord chord, int id) => RegisterHotKey(source.Handle, id,
        (uint)chord.Modifiers | NoRepeat, (uint)KeyInterop.VirtualKeyFromKey(chord.Key));

    public KeyChord? Binding(Shortcut action) => bindings.TryGetValue(action, out var key) ? key : Default(action);
    public bool Unavailable(Shortcut action) => Default(action) == null && bindings.ContainsKey(action) && !registered.ContainsKey(action);
    public bool Matches(Shortcut action, KeyEventArgs e) =>
        Binding(action) == new KeyChord(Keyboard.Modifiers, e.Key == Key.System ? e.SystemKey : e.Key);

    public string? Assign(Shortcut action, KeyChord? chord)
    {
        if (chord is { Modifiers: ModifierKeys.Control, Key: Key.A or Key.X or Key.C or Key.V or Key.Y }
            or { Modifiers: ModifierKeys.Alt, Key: Key.F4 })
            return "此组合已用于系统或文本编辑。";
        if (chord != null && Enum.GetValues<Shortcut>().Any(other => other != action && Overlaps(action, other)
            && (Binding(other) == chord || Default(other) == chord)))
            return "这个组合已分配给其他操作，请换一个。";
        if (Default(action) is { } standard)
        {
            if (chord == null || chord == standard) bindings.Remove(action);
            else
            {
                var local = chord.Value;
                if (!local.Valid && !(local.Modifiers == ModifierKeys.None &&
                    local.Key is >= Key.F1 and <= Key.F12 or Key.Enter or Key.Back or Key.Delete))
                    return "请使用功能键、Enter、Backspace、Delete 或 Ctrl / Alt 组合键。";
                if (action == Shortcut.Finish && local.Key is Key.Delete or Key.Back)
                    return "请保留文本编辑所需的删除键。";
                bindings[action] = local;
            }
            store.Write("hotkeys", Guid.Empty, bindings);
            return null;
        }
        registered.TryGetValue(action, out int oldId);
        // Reserve the replacement before releasing the old shortcut, even on conflicts.
        int nextId = (int)action + 1;
        if (nextId == oldId) nextId += 100;
        if (chord is { } key)
        {
            if (!key.Valid) return "请按修饰键和字母、数字或 F1–F11。";
            if (Binding(action) == key && oldId != 0) return null;
            if (!Register(key, nextId)) return "该热键已被占用或由系统保留，请换一个。";
        }
        if (oldId != 0) UnregisterHotKey(source.Handle, oldId);
        if (chord.HasValue)
        {
            bindings[action] = chord.Value;
            registered[action] = nextId;
        }
        else
        {
            registered.Remove(action);
            bindings.Remove(action);
        }
        store.Write("hotkeys", Guid.Empty, bindings);
        return null;
    }

    nint Handle(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != HotkeyMessage) return 0;
        foreach (var (action, id) in registered)
        {
            if (id != (int)wParam) continue;
            handled = true;
            if (Recording is { } record) record(bindings[action]);
            else execute(action);
            break;
        }
        return 0;
    }

    public void Dispose()
    {
        foreach (int id in registered.Values) UnregisterHotKey(source.Handle, id);
        source.Dispose();
    }
}
