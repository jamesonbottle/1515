using Microsoft.UI;
using Microsoft.UI.Xaml.Controls;
using Windows.Win32;
using Windows.Win32.Foundation;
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
        // The default application icon.
        var handle = PInvoke.LoadIcon(HINSTANCE.Null, PInvoke.IDI_APPLICATION);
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
