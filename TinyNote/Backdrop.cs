using System.Runtime.InteropServices;
using System.Windows.Interop;
using Microsoft.Win32;

namespace TinyNote;

static class Backdrop
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [DllImport("dwmapi.dll")]
    static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);
    [StructLayout(LayoutKind.Sequential)]
    struct Margins { public int Left, Right, Top, Bottom; }

    public static bool Available => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621)
        && !SystemParameters.HighContrast &&
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "EnableTransparency", 1) is 1;

    public static bool Apply(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        HwndSource.FromHwnd(hwnd).CompositionTarget.BackgroundColor = Colors.Transparent;
        var glass = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        // DWMWA_BORDER_COLOR / DWMWA_COLOR_NONE. Keep resizing and the acrylic backdrop.
        int noBorder = unchecked((int)0xFFFFFFFE);
        if (DwmSetWindowAttribute(hwnd, 34, ref noBorder, sizeof(int)) != 0) return false;
        int acrylic = 3; // DWMSBT_TRANSIENTWINDOW
        return DwmExtendFrameIntoClientArea(hwnd, ref glass) == 0 &&
               DwmSetWindowAttribute(hwnd, 38, ref acrylic, sizeof(int)) == 0;
    }
}
