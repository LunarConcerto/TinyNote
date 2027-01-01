namespace TinyNote;

sealed class WindowManager(Store store) : IDisposable
{
    public Store Store => store;
    public List<Sticker> Notes { get; } = store.Load<Sticker>("notes").ToList();
    public List<Sticker> Trash { get; } = [];
    public const int RetentionDays = 30;
    public double Hours { get; private set; } = store.Load<double>("settings").DefaultIfEmpty(24).First();
    readonly Dictionary<Guid, StickerWindow> windows = [];
    GroupState groups = store.Load<GroupState>("sticker_groups").FirstOrDefault() ?? new(Guid.Empty, []);
    public IEnumerable<StickerGroup> Groups => groups.Custom.Prepend(StickerGroup.Default);
    public StickerGroup CurrentGroup => GroupById(groups.Selected);
    public StickerGroup GroupById(Guid id) => Groups.FirstOrDefault(g => g.Id == id) ?? StickerGroup.Default;
    public StickerAppearance Defaults { get; } = store.Load<StickerAppearance>("appearance_defaults").SingleOrDefault() ?? new();
    public void SaveDefaults() => store.Write("appearance_defaults", Guid.Empty, Defaults);
    readonly Dictionary<string, string> fonts = store.Load<Dictionary<string, string>>("sticker_fonts").SingleOrDefault() ?? [];
    public string? FontName(Kind? kind) => fonts.GetValueOrDefault(kind?.ToString() ?? "Global");
    public FontFamily FontFor(Kind? kind) => (FontName(kind) ?? FontName(null)) is string name
        ? new FontFamily(name) : SystemFonts.MessageFontFamily;

    public void SetFont(Kind? kind, string? name)
    {
        var key = kind?.ToString() ?? "Global";
        if (name == null) fonts.Remove(key);
        else fonts[key] = name;
        store.Write("sticker_fonts", Guid.Empty, fonts);
        foreach (var window in windows.Values) window.RefreshFont();
    }
    public bool AnyVisible => windows.Count > 0;
    public void ToggleAll()
    {
        switching = true;
        try
        {
            if (AnyVisible)
            {
                foreach (var window in windows.Values.ToArray()) window.CollapseSticker();
            }
            else
            {
                foreach (var note in Notes.Where(n => n.GroupId == groups.Selected)) Open(note);
            }
        }
        finally
        {
            switching = false;
            settings?.RefreshNotes();
        }
    }

    bool switching;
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
    public static string Label(Kind k) => k switch { Kind.Note => Tr("kind.note"), Kind.Board => Tr("kind.board"), _ => Tr("kind.todo") };
    public void Start(bool trayOnly = false)
    {
        _ = Hotkeys;
        groups = groups with { Selected = CurrentGroup.Id };
        foreach (var note in Notes) note.GroupId = GroupById(note.GroupId).Id;
        Trash.AddRange(Notes.Where(n => n.DeletedAt != null));
        Notes.RemoveAll(n => n.DeletedAt != null);
        var firstRun = !store.Load<bool>("initialized").Any();
        if (firstRun && !trayOnly)
        {
            if (Notes.Count == 0 && Trash.Count == 0) Create(Kind.Note);
            store.Write("initialized", Guid.Empty, true);
        }
        Check();
        if (!trayOnly) RestoreCurrentGroup();
    }
    void RestoreCurrentGroup()
    {
        foreach (var note in Notes)
            if (note.GroupId == groups.Selected && store.Position(note.Id)?.Visible != false)
                Open(note);
    }

    public void SwitchGroup(Guid id)
    {
        if (id == groups.Selected || !Groups.Any(g => g.Id == id)) return;
        var next = groups with { Selected = id };
        store.Write("sticker_groups", Guid.Empty, next);
        switching = true;
        try
        {
            // Closing without the user's "收起" flag flushes edits and preserves visibility within the group.
            foreach (var window in windows.Values.ToArray()) window.Close();
            groups = next;
            RestoreCurrentGroup();
        }
        finally
        {
            switching = false;
            settings?.RefreshNotes();
        }
    }

    public string? ValidateGroupName(string name)
    {
        name = name.Trim();
        if (name.Length == 0) return Tr("group.required");
        return Groups.Any(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase))
            ? Tr("group.duplicate") : null;
    }

    public void CreateGroupAndMove(Sticker note, string name)
    {
        if (ValidateGroupName(name) is { } error) throw new ArgumentException(error, nameof(name));
        var group = new StickerGroup(Guid.NewGuid(), name.Trim());
        Move(note, group.Id, groups with { Custom = [.. groups.Custom, group] });
    }

    public void MoveToGroup(Sticker note, Guid id)
    {
        if (id != note.GroupId && Groups.Any(g => g.Id == id)) Move(note, id, groups);
    }

    void Move(Sticker note, Guid id, GroupState next)
    {
        var window = windows.GetValueOrDefault(note.Id);
        window?.Flush();
        var previous = note.GroupId;
        note.GroupId = id;
        try { store.SaveGroupMove(next, note); }
        catch { note.GroupId = previous; throw; }
        groups = next;
        if (id != groups.Selected) window?.Close();
        else if (store.Position(note.Id)?.Visible != false) Open(note);
        settings?.RefreshNotes();
    }

    public void Create(Kind kind)
    {
        var note = new Sticker
        {
            GroupId = groups.Selected,
            Kind = kind,
            Name = NextName(kind),
            Color = Defaults.Color,
            Opacity = Defaults.Opacity,
            Pinned = Defaults.Pinned,
            Blur = Defaults.Blur
        };
        if (kind == Kind.Todo) note.Tasks.Add(new TodoItem());
        store.Save(note);
        Notes.Add(note);
        Open(note);
        if (kind == Kind.Todo) windows[note.Id].BeginNewTask();
        settings?.RefreshLists();
    }
    string NextName(Kind kind)
    {
        var used = Notes.Concat(Trash).Select(n => n.Name).ToHashSet();
        int i = 1;
        while (used.Contains($"{Label(kind)} {i}")) i++;
        return $"{Label(kind)} {i}";
    }

    public void Recycle(Sticker note)
    {
        if (!Notes.Contains(note)) return;
        windows.GetValueOrDefault(note.Id)?.Flush();
        note.DeletedAt = DateTimeOffset.UtcNow;
        try { store.Save(note); }
        catch { note.DeletedAt = null; throw; }
        Notes.Remove(note);
        Trash.Add(note);
        windows.GetValueOrDefault(note.Id)?.Close();
        settings?.RefreshLists();
    }

    public void Restore(Sticker note)
    {
        if (!Trash.Contains(note)) return;
        var deleted = note.DeletedAt;
        note.DeletedAt = null;
        try { store.Save(note); }
        catch { note.DeletedAt = deleted; throw; }
        Trash.Remove(note);
        Notes.Add(note);
        Open(note);
        settings?.RefreshLists();
    }

    public void Purge(Sticker note)
    {
        if (!Trash.Contains(note)) return;
        store.Purge(note);
        Trash.Remove(note);
        settings?.RefreshLists();
    }

    public void Open(Sticker note, bool fallback = false)
    {
        if (note.DeletedAt != null || note.GroupId != groups.Selected) return;
        if (windows.TryGetValue(note.Id, out var existing)) { existing.Activate(); return; }
        var window = new StickerWindow(this, note, fallback);
        windows.Add(note.Id, window);
        window.Closed += (_, _) => { windows.Remove(note.Id); if (!switching) settings?.RefreshNotes(); };
        window.Show();
        if (!switching) settings?.RefreshNotes();
    }
    public void ApplyAppearance(Sticker note)
    {
        store.Save(note);
        windows.GetValueOrDefault(note.Id)?.RefreshAppearance();
    }

    public event Action? LanguageChanged;
    internal void ChangeLanguage(string code)
    {
        if (Choice == code) return;
        store.Write("language", Guid.Empty, code);
        SelectLanguage(code);
        foreach (var window in windows.Values) window.RefreshLanguage();
        LanguageChanged?.Invoke();
        if (settings is not { } previous) return;
        var bounds = previous.RestoreBounds;
        var state = previous.WindowState;
        previous.Close();
        settings = new SettingsWindow(this)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = bounds.Left, Top = bounds.Top, Width = bounds.Width, Height = bounds.Height,
            WindowState = state
        };
        settings.Closed += (_, _) => settings = null;
        settings.ShowLanguagePage();
        settings.Show();
    }

    public void Settings()
    {
        if (settings == null)
        {
            settings = new SettingsWindow(this);
            settings.Closed += (_, _) => settings = null;
            settings.Show();
        }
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
        foreach (var note in Trash.Where(n => n.DeletedAt <= now.AddDays(-RetentionDays)).ToArray())
            Purge(note);
        foreach (var note in Notes)
            if (ArchiveService.Check(note, now, TimeSpan.FromHours(Hours))) TasksChanged(note);
    }
    public void TasksChanged(Sticker note)
    {
        note.UndoClear = null;
        store.Save(note);
        windows.GetValueOrDefault(note.Id)?.RefreshTasks();
        settings?.RefreshLists();
    }
}
