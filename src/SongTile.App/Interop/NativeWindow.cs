using System.Drawing;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace SongTile.Interop;

/// <summary>The Win32 calls behind the overlay; WinUI has no API for these yet.</summary>
internal static class NativeWindow
{
    private const byte Opaque = byte.MaxValue;
    private const nuint SubclassId = 1;
    private const double DefaultDpi = 96.0;

    // Held in a field so the delegate outlives the windows that call it.
    private static readonly SUBCLASSPROC EraseToTransparent = HandleMessage;

    /// <summary>Strips the frame and makes the window see-through and click-through.</summary>
    public static unsafe void MakeOverlay(nint handle)
    {
        var window = (HWND)handle;
        _ = PInvoke.SetWindowLongPtr(window, WINDOW_LONG_PTR_INDEX.GWL_STYLE,
            unchecked((nint)(int)WINDOW_STYLE.WS_POPUP));

        var extended = WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT
            | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE;
        var current = PInvoke.GetWindowLongPtr(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        _ = PInvoke.SetWindowLongPtr(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, current | (nint)(uint)extended);
        _ = PInvoke.SetLayeredWindowAttributes(
            window, new COLORREF(0), Opaque, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);
        _ = PInvoke.SetWindowPos(window, HWND.Null, 0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED | SET_WINDOW_POS_FLAGS.SWP_NOSIZE
            | SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER
            | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);

        // Blur-behind over an empty region makes DWM honour the window's per-pixel alpha.
        var region = PInvoke.CreateRectRgn(-2, -2, -1, -1);
        var blur = new DWM_BLURBEHIND
        {
            dwFlags = PInvoke.DWM_BB_ENABLE | PInvoke.DWM_BB_BLURREGION,
            fEnable = true,
            hRgnBlur = region,
        };
        _ = PInvoke.DwmEnableBlurBehindWindow(window, in blur);
        _ = PInvoke.DeleteObject(region);
        _ = PInvoke.SetWindowSubclass(window, EraseToTransparent, SubclassId, 0);

        // Windows 11 would otherwise outline the window; older versions ignore these.
        var noBorder = PInvoke.DWMWA_COLOR_NONE;
        _ = PInvoke.DwmSetWindowAttribute(
            window, DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, &noBorder, sizeof(uint));
        var corners = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_DONOTROUND;
        _ = PInvoke.DwmSetWindowAttribute(
            window, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, &corners,
            sizeof(DWM_WINDOW_CORNER_PREFERENCE));
    }

    /// <summary>1.0 at 96 DPI, 1.5 at 150 % scaling, and so on.</summary>
    public static double PrimaryScreenScale()
    {
        var primary = PInvoke.MonitorFromPoint(default(Point), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        return PInvoke.GetDpiForMonitor(primary, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpi, out _).Succeeded
            ? dpi / DefaultDpi
            : 1.0;
    }

    // Under blur-behind, black is transparent.
    private static unsafe LRESULT HandleMessage(
        HWND window, uint message, WPARAM wParam, LPARAM lParam, nuint id, nuint data)
    {
        if (message != PInvoke.WM_ERASEBKGND) return PInvoke.DefSubclassProc(window, message, wParam, lParam);
        _ = PInvoke.GetClientRect(window, out var area);
        var black = PInvoke.GetStockObject(GET_STOCK_OBJECT_FLAGS.BLACK_BRUSH);
        _ = PInvoke.FillRect(new HDC((nint)wParam.Value), in area, new HBRUSH((nint)black.Value));
        return new LRESULT(1);
    }
}
