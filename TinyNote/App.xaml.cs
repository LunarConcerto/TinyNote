using Forms = System.Windows.Forms;
using Microsoft.Win32;
using System.Threading;

namespace TinyNote;

public partial class App : Application
{
    readonly Mutex instance;
    readonly string path;
    public App() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TinyNote"), @"Local\TinyNote.Desktop") { }
    internal App(string path, string mutexName)
    {
        this.path = path;
        instance = new Mutex(false, mutexName);
    }
    internal Forms.ContextMenuStrip Menu => tray!.ContextMenuStrip!;
    Forms.NotifyIcon? tray;
    WindowManager? manager;
    DispatcherTimer? timer;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try { if (!instance.WaitOne(0)) { Shutdown(); return; } }
        catch (AbandonedMutexException) { }

        manager = new WindowManager(new Store(path));
        var menu = new Forms.ContextMenuStrip();
        var create = new Forms.ToolStripMenuItem("新建");
        foreach (var kind in Enum.GetValues<Kind>())
            create.DropDownItems.Add("新建" + WindowManager.Label(kind), null, (_, _) => manager.Create(kind));
        menu.Items.Add(create);
        menu.Items.Add("设置中心", null, (_, _) => manager.Settings());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出 TinyNote", null, (_, _) => Shutdown());
        tray = new Forms.NotifyIcon
        {
            Text = "TinyNote · 双击新建记事本",
            ContextMenuStrip = menu,
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application,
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
        manager?.Store.Dispose();
        instance.Dispose();
        base.OnExit(e);
    }
}
