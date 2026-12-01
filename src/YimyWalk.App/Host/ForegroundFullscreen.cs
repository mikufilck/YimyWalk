using System.Runtime.InteropServices;
using System.Text;
using YimyWalk.App.Windows;

namespace YimyWalk.App.Host;

internal static class ForegroundFullscreen
{
    public static bool IsFullscreen(IntPtr window)
    {
        if (!NativeMethods.IsWindowVisible(window) || NativeMethods.IsIconic(window)
            || window == NativeMethods.GetShellWindow()) return false;

        var style = NativeMethods.GetWindowLongPtr(window, NativeMethods.GWL_STYLE).ToInt64();
        if ((style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION) return false;

        var monitor = Screen.FromHandle(window).Bounds;
        if (NativeMethods.DwmGetWindowAttribute(window, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
                out var bounds, Marshal.SizeOf<NativeMethods.Rect>()) != 0
            && !NativeMethods.GetWindowRect(window, out bounds)) return false;

        const int tolerance = 2;
        if (Math.Abs(bounds.Left - monitor.Left) > tolerance || Math.Abs(bounds.Top - monitor.Top) > tolerance
            || Math.Abs(bounds.Right - monitor.Right) > tolerance || Math.Abs(bounds.Bottom - monitor.Bottom) > tolerance)
            return false;

        var className = new StringBuilder(64);
        if (NativeMethods.GetClassName(window, className, className.Capacity) == 0) return false;
        return className.ToString() is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd");
    }
}
