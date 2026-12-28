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
    private HICON _handle;
    private string _file = "";

    public event EventHandler? ListenRequested;

    public event EventHandler? OpenRequested;

    public event EventHandler? QuitRequested;

    public void Show()
    {
        _file = ThemeIcons.TaskbarIcon;
        _handle = Load(_file);
        _icon = new TrayIcon(Id, IdOf(_handle), Strings.Get("AppName"));
        _icon.ContextMenu += (_, e) => e.Flyout = CreateMenu();
        _icon.LeftDoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        _icon.IsVisible = true;
    }

    /// <summary>Swaps the icon if the taskbar's theme has changed.</summary>
    public void RefreshIcon()
    {
        var file = ThemeIcons.TaskbarIcon;
        if (_icon is null || file == _file) return;
        var previous = _handle;
        _file = file;
        _handle = Load(file);
        _icon.SetIcon(IdOf(_handle));
        _ = PInvoke.DestroyIcon(previous);
    }

    public void Dispose()
    {
        if (_icon is null) return;
        _icon.Dispose();
        _icon = null;
        _ = PInvoke.DestroyIcon(_handle);
    }

    // Loaded at the tray's own size, so Windows picks that image from the file instead of scaling one.
    private static unsafe HICON Load(string file)
    {
        fixed (char* name = file)
        {
            var handle = PInvoke.LoadImage(
                HINSTANCE.Null,
                name,
                GDI_IMAGE_TYPE.IMAGE_ICON,
                PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXSMICON),
                PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CYSMICON),
                IMAGE_FLAGS.LR_LOADFROMFILE);
            return new HICON((nint)handle.Value);
        }
    }

    private static unsafe IconId IdOf(HICON handle) => Win32Interop.GetIconIdFromIcon((nint)handle.Value);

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
