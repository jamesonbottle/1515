using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Serilog;
using SongTile.Core;
using SongTile.Views;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;
using WinUIEx;

namespace SongTile.Services;

/// <summary>
/// Shows the "Searching" box while a search runs: top right of the foreground window's monitor,
/// above other windows, click-through and never focused. Exclusive fullscreen hides it.
/// </summary>
public sealed class OverlayService
{
    private const nint Popup = unchecked((int)0x80000000);
    private const uint NoBorderColor = 0xFFFFFFFE;
    private const double DefaultDpi = 96;

    private OverlayWindow? _window;

    public void Attach(RecognitionController controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        controller.StateChanged += (_, _) => Update(controller.IsBusy);
    }

    public void Close()
    {
        _window?.Close();
        _window = null;
    }

    private void Update(bool show)
    {
        try
        {
            if (!show) _window?.AppWindow.Hide();
            else if (_window is not { AppWindow.IsVisible: true }) Show();
        }
        catch (Exception ex)   // the overlay is a nicety: never lose a search over it
        {
            Log.Warning(ex, "Couldn't update the overlay");
        }
    }

    private void Show()
    {
        var window = _window ??= Create();

        // Twice: arriving on a monitor with another scale makes Windows resize the window.
        Place(window);
        Place(window);
        window.AppWindow.Show(false);
    }

    private static unsafe OverlayWindow Create()
    {
        var window = new OverlayWindow { Title = Strings.Get("AppName") };

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(false, false);
        window.AppWindow.SetPresenter(presenter);
        window.AppWindow.IsShownInSwitchers = false;

        var handle = (HWND)window.GetWindowHandle();

        // A popup may be smaller than the minimum size of an ordinary window.
        PInvoke.SetWindowLongPtr(handle, WINDOW_LONG_PTR_INDEX.GWL_STYLE, Popup);
        var extended = PInvoke.GetWindowLongPtr(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        extended |= (nint)(WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT
            | WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW);
        PInvoke.SetWindowLongPtr(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, extended);
        PInvoke.SetLayeredWindowAttributes(handle, new COLORREF(0), 255, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);
        PInvoke.SetWindowPos(handle, default, 0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED | SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE
            | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);

        // Square corners, no border, no shadow. Older Windows ignores what it doesn't know.
        var corners = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_DONOTROUND;
        PInvoke.DwmSetWindowAttribute(handle, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, &corners, sizeof(DWM_WINDOW_CORNER_PREFERENCE));
        var border = NoBorderColor;
        PInvoke.DwmSetWindowAttribute(handle, DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, &border, sizeof(uint));
        var rendering = DWMNCRENDERINGPOLICY.DWMNCRP_DISABLED;
        PInvoke.DwmSetWindowAttribute(handle, DWMWINDOWATTRIBUTE.DWMWA_NCRENDERING_POLICY, &rendering, sizeof(DWMNCRENDERINGPOLICY));
        return window;
    }

    private static void Place(OverlayWindow window)
    {
        var monitor = PInvoke.MonitorFromWindow(PInvoke.GetForegroundWindow(), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
        if (!PInvoke.GetMonitorInfo(monitor, ref info)) return;
        var scale = PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpi, out _).Succeeded
            ? dpi / DefaultDpi
            : 1;

        // The sizes are XAML resources, in DIPs; AppWindow works in physical pixels.
        var root = (FrameworkElement)window.Content;
        double Resource(string key) => (double)root.Resources[key];
        int Pixels(double dips) => (int)Math.Ceiling(dips * scale);

        root.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var width = Pixels(Math.Max(Resource("OverlayMinWidth"), root.DesiredSize.Width));
        var height = Pixels(Math.Max(Resource("OverlayHeight"), root.DesiredSize.Height));

        window.AppWindow.MoveAndResize(new RectInt32(
            info.rcMonitor.right - Pixels(Resource("OverlayRightMargin")) - width,
            info.rcMonitor.top + Pixels(Resource("OverlayTopMargin")),
            width,
            height));
    }
}
