using System.Runtime.InteropServices;

namespace SongTile.Interop;

/// <summary>The Win32 calls behind the overlay; WinUI has no API for these yet.</summary>
internal static class NativeWindow
{
    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;
    private const nint WsPopup = unchecked((int)0x80000000);
    private const nint WsExTransparent = 0x20;        // clicks pass through (with WS_EX_LAYERED)
    private const nint WsExToolWindow = 0x80;
    private const nint WsExLayered = 0x80000;
    private const nint WsExNoActivate = 0x08000000;
    private const uint WmEraseBackground = 0x14;
    private const uint LwaAlpha = 0x2;
    private const uint SwpFrameChangedOnly = 0x37;    // no size, move, z-order or activation
    private const int BlackBrush = 4;

    // Held in a field so the delegate outlives the windows that call it.
    private static readonly SubclassProc EraseToTransparent = HandleMessage;

    /// <summary>Strips the frame and makes the window see-through and click-through.</summary>
    public static void MakeOverlay(nint window)
    {
        SetWindowLongPtr(window, GwlStyle, WsPopup);
        SetWindowLongPtr(window, GwlExStyle,
            GetWindowLongPtr(window, GwlExStyle) | WsExLayered | WsExTransparent | WsExToolWindow | WsExNoActivate);
        SetLayeredWindowAttributes(window, 0, 255, LwaAlpha);
        SetWindowPos(window, 0, 0, 0, 0, 0, SwpFrameChangedOnly);

        // Blur-behind over an empty region makes DWM honour the window's per-pixel alpha.
        var region = CreateRectRgn(-2, -2, -1, -1);
        var blur = new BlurBehind { Flags = 0x1 | 0x2, Enable = 1, Region = region };
        DwmEnableBlurBehindWindow(window, ref blur);
        DeleteObject(region);
        SetWindowSubclass(window, EraseToTransparent, 1, 0);

        // Windows 11 would otherwise outline the window; older versions ignore these.
        var noBorder = unchecked((int)0xFFFFFFFE);
        DwmSetWindowAttribute(window, 34, ref noBorder, sizeof(int));
        var squareCorners = 1;
        DwmSetWindowAttribute(window, 33, ref squareCorners, sizeof(int));
    }

    /// <summary>1.0 at 96 DPI, 1.5 at 150 % scaling, and so on.</summary>
    public static double PrimaryScreenScale()
    {
        var primary = MonitorFromPoint(default, 1);
        return GetDpiForMonitor(primary, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1.0;
    }

    // Under blur-behind, black is transparent.
    private static nint HandleMessage(nint window, uint message, nint wParam, nint lParam, nuint id, nint data)
    {
        if (message != WmEraseBackground) return DefSubclassProc(window, message, wParam, lParam);
        GetClientRect(window, out var area);
        FillRect(wParam, ref area, GetStockObject(BlackBrush));
        return 1;
    }

    private delegate nint SubclassProc(nint window, uint message, nint wParam, nint lParam, nuint id, nint data);

    [StructLayout(LayoutKind.Sequential)]
    private struct BlurBehind
    {
        public uint Flags;
        public int Enable;
        public nint Region;
        public int TransitionOnMaximized;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [DllImport("user32.dll")]
    private static extern int SetLayeredWindowAttributes(nint window, uint colorKey, byte alpha, uint flags);

    [DllImport("user32.dll")]
    private static extern int SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern int GetClientRect(nint window, out Rect area);

    [DllImport("user32.dll")]
    private static extern int FillRect(nint deviceContext, ref Rect area, nint brush);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Point point, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int type, out uint dpiX, out uint dpiY);

    [DllImport("gdi32.dll")]
    private static extern nint CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    private static extern int DeleteObject(nint handle);

    [DllImport("gdi32.dll")]
    private static extern nint GetStockObject(int index);

    [DllImport("dwmapi.dll")]
    private static extern int DwmEnableBlurBehindWindow(nint window, ref BlurBehind blur);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    [DllImport("comctl32.dll")]
    private static extern int SetWindowSubclass(nint window, SubclassProc procedure, nuint id, nint data);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint window, uint message, nint wParam, nint lParam);
}
