namespace TinyNote;

sealed class WindowManager(Store store) : IDisposable
{
    public Store Store => store;
    public List<Sticker> Notes { get; } = store.Load<Sticker>("notes").ToList();
    public double Hours { get; private set; } = store.Load<double>("settings").DefaultIfEmpty(24).First();
    readonly Dictionary<Guid, StickerWindow> windows = [];
    SettingsWindow? settings;
    Hotkeys? hotkeys;
    public Hotkeys Hotkeys => hotkeys ??= new Hotkeys(store, RunShortcut);
    public bool IsOpen(Sticker note) => windows.ContainsKey(note.Id);
    public void Dispose() => hotkeys?.Dispose();
    void RunShortcut(Shortcut action)
    {
        switch (action)
        {
            case Shortcut.Note: Create(Kind.Note); break;
            case Shortcut.Todo: Create(Kind.Todo); break;
            case Shortcut.Board: Create(Kind.Board); break;
            case Shortcut.Settings: Settings(); break;
        }
    }
    public static string Label(Kind k) => k switch { Kind.Note => "记事本", Kind.Board => "绘图板", _ => "Todo" };
    public void Start()
    {
        _ = Hotkeys;
        Check();
        foreach (var note in Notes)
            if (store.Position(note.Id)?.Visible != false) Open(note);
        if (Notes.Count == 0) Create(Kind.Note);
    }
    public void Create(Kind kind)
    {
        var note = new Sticker
        {
            Kind = kind,
            Name = $"{Label(kind)} {1 + Notes.Count(n => n.Kind == kind)}",
            Color = kind switch { Kind.Board => "#E4EEFF", Kind.Todo => "#D9F5E6", _ => "#FFF1C7" }
        };
        if (kind == Kind.Todo) note.Tasks.Add(new TodoItem());
        store.Save(note);
        Notes.Add(note);
        Open(note);
        if (kind == Kind.Todo) windows[note.Id].BeginNewTask();
        settings?.RefreshLists();
    }
    public void Open(Sticker note, bool fallback = false)
    {
        if (windows.TryGetValue(note.Id, out var existing)) { existing.Activate(); return; }
        var window = new StickerWindow(this, note, fallback);
        windows.Add(note.Id, window);
        window.Closed += (_, _) => { windows.Remove(note.Id); settings?.RefreshNotes(); };
        window.Show();
        settings?.RefreshNotes();
    }
    public void ApplyAppearance(Sticker note)
    {
        store.Save(note);
        windows.GetValueOrDefault(note.Id)?.RefreshAppearance();
    }

    public void Settings(Sticker? selected = null)
    {
        if (settings == null)
        {
            settings = new SettingsWindow(this);
            settings.Closed += (_, _) => settings = null;
            settings.Show();
        }
        if (selected != null) settings.SelectSticker(selected);
        if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal;
        settings.Activate();
    }
    public void SetHours(double hours)
    {
        store.Write("settings", Guid.Empty, hours);
        Hours = hours;
        Check();
    }
    public void Check()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var note in Notes)
            if (ArchiveService.Check(note, now, TimeSpan.FromHours(Hours))) TasksChanged(note);
    }
    public void TasksChanged(Sticker note)
    {
        store.Save(note);
        windows.GetValueOrDefault(note.Id)?.RefreshTasks();
        settings?.RefreshLists();
    }
}
