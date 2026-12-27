using Microsoft.UI;
using Microsoft.UI.Xaml.Controls;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using WinUIEx;

namespace SongTile.Services;

public sealed class TrayService : IDisposable
{
    private const uint Id = 1;
    private TrayIcon? _icon;

    public event EventHandler? ListenRequested;

    public event EventHandler? OpenRequested;

    public event EventHandler? QuitRequested;

    public unsafe void Show()
    {
        // Loaded at the tray's own size, so Windows picks that image from the file instead of scaling one.
        var file = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        HANDLE handle;
        fixed (char* name = file)
        {
            handle = PInvoke.LoadImage(
                HINSTANCE.Null,
                name,
                GDI_IMAGE_TYPE.IMAGE_ICON,
                PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXSMICON),
                PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CYSMICON),
                IMAGE_FLAGS.LR_LOADFROMFILE);
        }

        _icon = new TrayIcon(Id, Win32Interop.GetIconIdFromIcon((nint)handle.Value), Strings.Get("AppName"));
        _icon.ContextMenu += (_, e) => e.Flyout = CreateMenu();
        _icon.LeftDoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        _icon.IsVisible = true;
    }

    public void Dispose()
    {
        _icon?.Dispose();
        _icon = null;
    }

    private MenuFlyout CreateMenu()
    {
        var menu = new MenuFlyout();
        Add(menu, "TrayListen", () => ListenRequested?.Invoke(this, EventArgs.Empty));
        Add(menu, "TrayOpen", () => OpenRequested?.Invoke(this, EventArgs.Empty));
        Add(menu, "TrayQuit", () => QuitRequested?.Invoke(this, EventArgs.Empty));
        return menu;
    }

    private static void Add(MenuFlyout menu, string textName, Action action)
    {
        var item = new MenuFlyoutItem { Text = Strings.Get(textName) };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }
}
