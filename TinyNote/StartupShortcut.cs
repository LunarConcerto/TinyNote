using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace TinyNote;

enum StartupMode { Off, Restore, TrayOnly, OtherCopy, Conflict }

sealed class StartupShortcut(string folder, string executable)
{
    public const string TrayArgument = "--tray-only";
    const string Marker = "TinyNote - Start at sign-in";

    public static StartupShortcut Current() => new(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup, Environment.SpecialFolderOption.DoNotVerify),
        Environment.ProcessPath ?? "");

    string LinkPath => Path.Combine(folder, "TinyNote.lnk");

    // Use the current user's Startup folder. The shortcut is the source of truth,
    // including when it has been moved or removed outside TinyNote.
    public StartupMode Read()
    {
        if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(executable))
            throw new IOException(Tr("system.unavailable"));
        if (!File.Exists(LinkPath)) return StartupMode.Off;
        var link = (IShellLinkW)new ShellLink();
        try
        {
            ((IPersistFile)link).Load(LinkPath, 0);
            var text = new StringBuilder(32768);
            link.GetDescription(text, text.Capacity);
            if (text.ToString() != Marker) return StartupMode.Conflict;
            link.GetPath(text, text.Capacity, 0, 4); // SLGP_RAWPATH
            if (!string.Equals(text.ToString(), executable, StringComparison.OrdinalIgnoreCase))
                return StartupMode.OtherCopy;
            link.GetArguments(text, text.Capacity);
            return text.ToString() == TrayArgument ? StartupMode.TrayOnly : StartupMode.Restore;
        }
        finally { Marshal.FinalReleaseComObject(link); }
    }

    public void Set(StartupMode mode, bool replace = false)
    {
        var current = Read();
        if (current == mode) return;
        if (current == StartupMode.Conflict || current == StartupMode.OtherCopy && !replace)
            throw new IOException(Tr("system.conflict"));
        if (mode == StartupMode.Off)
        {
            File.Delete(LinkPath);
            return;
        }
        if (mode is not (StartupMode.Restore or StartupMode.TrayOnly))
            throw new ArgumentOutOfRangeException(nameof(mode));
        Directory.CreateDirectory(folder);
        var link = (IShellLinkW)new ShellLink();
        try
        {
            link.SetPath(executable);
            link.SetWorkingDirectory(Path.GetDirectoryName(executable)!);
            link.SetArguments(mode == StartupMode.TrayOnly ? TrayArgument : "");
            link.SetDescription(Marker);
            ((IPersistFile)link).Save(LinkPath, true);
        }
        finally { Marshal.FinalReleaseComObject(link); }
        if (Read() != mode) throw new IOException(Tr("system.unavailable"));
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink { }

    // Keep the native IShellLinkW vtable order, including unused methods.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, nint data, uint flags);
        void GetIDList(out nint list);
        void SetIDList(nint list);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetHotkey(out ushort value);
        void SetHotkey(ushort value);
        void GetShowCmd(out int command);
        void SetShowCmd(int command);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(nint owner, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
}
