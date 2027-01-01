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
            MessageBox.Show($"无法打开数据目录，请确认目录可写。\n{path}\n{error.Message}", "TinyNote");
            Shutdown(1);
            return;
        }
        var menu = new Forms.ContextMenuStrip();
        var create = new Forms.ToolStripMenuItem("新建");
        foreach (var kind in Enum.GetValues<Kind>())
            create.DropDownItems.Add("新建" + WindowManager.Label(kind), null, (_, _) => manager.Create(kind));
        menu.Items.Add(create);
        var groups = new Forms.ToolStripMenuItem("切换贴纸组");
        menu.Items.Add(groups);
        groups.DropDown.MinimumSize = new System.Drawing.Size(162, 0);
        void RefreshGroups()
        {
            var current = manager.CurrentGroup;
            var label = new System.Globalization.StringInfo(current.Name);
            groups.Text = "贴纸组 · " + (label.LengthInTextElements > 16 ? label.SubstringByTextElements(0, 16) + "…" : current.Name);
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
                entry.Checked = current.Id == group.Id;
            }
        }
        RefreshGroups();
        var visibility = menu.Items.Add("收起全部", null, (_, _) => manager.ToggleAll());
        menu.Opening += (_, _) =>
        {
            RefreshGroups();
            visibility.Text = manager.AnyVisible ? "收起全部" : "显示全部";
            visibility.Enabled = manager.Notes.Any(n => n.GroupId == manager.CurrentGroup.Id);
        };
        menu.Items.Add("设置中心", null, (_, _) => manager.Settings());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出 TinyNote", null, (_, _) => Shutdown());
        TrayMenuRenderer.Apply(menu);
        using var iconStream = typeof(App).Assembly.GetManifestResourceStream(typeof(App), "TinyNote.ico")
            ?? throw new InvalidOperationException("Missing TinyNote.ico");
        trayIcon = new System.Drawing.Icon(iconStream, Forms.SystemInformation.SmallIconSize);
        tray = new Forms.NotifyIcon
        {
            Text = "TinyNote · 双击新建记事本",
            ContextMenuStrip = menu,
            Icon = trayIcon,
            Visible = true
        };
        tray.MouseDoubleClick += (_, a) => { if (a.Button == Forms.MouseButtons.Left) manager.Create(Kind.Note); };
        manager.Start();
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
