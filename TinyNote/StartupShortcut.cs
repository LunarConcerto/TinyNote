using System.Runtime.InteropServices;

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
        return WithLink(LinkPath, link =>
        {
            if ((string)link.Description != Marker) return StartupMode.Conflict;
            if (!string.Equals((string)link.TargetPath, executable, StringComparison.OrdinalIgnoreCase))
                return StartupMode.OtherCopy;
            return (string)link.Arguments == TrayArgument ? StartupMode.TrayOnly : StartupMode.Restore;
        });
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
        WithLink(LinkPath, link =>
        {
            link.TargetPath = executable;
            link.WorkingDirectory = Path.GetDirectoryName(executable);
            link.Arguments = mode == StartupMode.TrayOnly ? TrayArgument : "";
            link.Description = Marker;
            link.Save();
            return mode;
        });
        if (Read() != mode) throw new IOException(Tr("system.unavailable"));
    }

    static StartupMode WithLink(string path, Func<dynamic, StartupMode> action)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell") ?? throw new IOException(Tr("system.unavailable"));
        dynamic shell = Activator.CreateInstance(type)!;
        try
        {
            dynamic link = shell.CreateShortcut(path);
            try { return action(link); }
            finally { Marshal.FinalReleaseComObject(link); }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }
}
