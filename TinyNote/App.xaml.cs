using Forms = System.Windows.Forms;
using Microsoft.Win32;
using System.Threading;

namespace TinyNote;

public partial class App : Application
{
    readonly Mutex instance;
    readonly string path;
    public App() : this(DataDirectory(AppContext.BaseDirectory), @"Local\TinyNote.Desktop") { }
    internal static string DataDirectory(string directory) =>
        File.Exists(Path.Combine(directory, "portable.flag"))
            ? Path.Combine(directory, "Data")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TinyNote");
    internal App(string path, string mutexName)
    {
        this.path = path;
        instance = new Mutex(false, mutexName);
    }
    internal Forms.ContextMenuStrip Menu => tray!.ContextMenuStrip!;
    Forms.NotifyIcon? tray;
    System.Drawing.Icon? trayIcon;
    WindowManager? manager;
    DispatcherTimer? timer;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try { if (!instance.WaitOne(0)) { Shutdown(); return; } }
        catch (AbandonedMutexException) { }

        try { manager = new WindowManager(new Store(path)); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            MessageBox.Show(Tr("data.error") + $"\n{path}\n{error.Message}", "TinyNote");
            Shutdown(1);
            return;
        }
        InitializeLanguages(path, manager.Store);
        static string NewLabel(Kind kind) => kind switch
        {
            Kind.Note => Tr("tray.note"), Kind.Todo => Tr("tray.todo"), _ => Tr("tray.board")
        };
        var menu = new Forms.ContextMenuStrip();
        var create = new Forms.ToolStripMenuItem(Tr("tray.new"));
        foreach (var kind in Enum.GetValues<Kind>())
            create.DropDownItems.Add(NewLabel(kind), null, (_, _) => manager.Create(kind));
        menu.Items.Add(create);
        var groups = new Forms.ToolStripMenuItem(Tr("tray.groups"));
        menu.Items.Add(groups);
        groups.DropDown.MinimumSize = new System.Drawing.Size(162, 0);
        void RefreshGroups()
        {
            var current = manager.CurrentGroup;
            var label = new System.Globalization.StringInfo(current.Name);
            groups.Text = Tr("tray.current", label.LengthInTextElements > 16 ? label.SubstringByTextElements(0, 16) + "…" : current.Name);
            var entries = groups.DropDownItems;
            foreach (var group in manager.Groups)
            {
                var entry = entries.OfType<Forms.ToolStripMenuItem>().FirstOrDefault(item => Equals(item.Tag, group.Id));
                if (entry == null)
                {
                    entry = new Forms.ToolStripMenuItem(group.Name) { Tag = group.Id, ToolTipText = group.Name };
                    entry.Click += (_, _) => manager.SwitchGroup(group.Id);
                    entries.Add(entry);
                    TrayMenuRenderer.Pad(entry, groups.DropDown);
                }
                entry.Text = entry.ToolTipText = group.Name;
                entry.Checked = current.Id == group.Id;
            }
        }
        RefreshGroups();
        var visibility = menu.Items.Add(Tr("tray.hide"), null, (_, _) => manager.ToggleAll());
        menu.Opening += (_, _) =>
        {
            RefreshGroups();
            visibility.Text = manager.AnyVisible ? Tr("tray.hide") : Tr("tray.show");
            visibility.Enabled = manager.Notes.Any(n => n.GroupId == manager.CurrentGroup.Id);
        };
        var settings = menu.Items.Add(Tr("settings.title"), null, (_, _) => manager.Settings());
        menu.Items.Add(new Forms.ToolStripSeparator());
        var exit = menu.Items.Add(Tr("tray.exit"), null, (_, _) => Shutdown());
        TrayMenuRenderer.Apply(menu);
        using var iconStream = typeof(App).Assembly.GetManifestResourceStream(typeof(App), "TinyNote.ico")
            ?? throw new InvalidOperationException("Missing TinyNote.ico");
        trayIcon = new System.Drawing.Icon(iconStream, Forms.SystemInformation.SmallIconSize);
        tray = new Forms.NotifyIcon
        {
            Text = Tr("tray.tip"),
            ContextMenuStrip = menu,
            Icon = trayIcon,
            Visible = true
        };
        tray.MouseDoubleClick += (_, a) => { if (a.Button == Forms.MouseButtons.Left) manager.Create(Kind.Note); };
        manager.LanguageChanged += () =>
        {
            tray.Text = Tr("tray.tip");
            create.Text = Tr("tray.new");
            foreach (var kind in Enum.GetValues<Kind>()) create.DropDownItems[(int)kind].Text = NewLabel(kind);
            settings.Text = Tr("settings.title");
            exit.Text = Tr("tray.exit");
            visibility.Text = manager.AnyVisible ? Tr("tray.hide") : Tr("tray.show");
            RefreshGroups();
        };
        manager.Start(e.Args.Contains(StartupShortcut.TrayArgument, StringComparer.OrdinalIgnoreCase));
        timer = new DispatcherTimer(TimeSpan.FromSeconds(15), DispatcherPriority.Background, (_, _) => manager.Check(), Dispatcher);
        SystemEvents.PowerModeChanged += OnPower;
    }
    void OnPower(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) Dispatcher.InvokeAsync(() => manager?.Check());
    }
    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.PowerModeChanged -= OnPower;
        timer?.Stop();
        tray?.Dispose();
        trayIcon?.Dispose();
        manager?.Dispose();
        manager?.Store.Dispose();
        instance.Dispose();
        base.OnExit(e);
    }
}
