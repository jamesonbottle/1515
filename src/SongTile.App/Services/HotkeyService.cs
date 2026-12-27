using Microsoft.UI.Xaml;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using WinUIEx;
using WinUIEx.Messaging;

namespace SongTile.Services;

/// <summary>The global shortcut, Alt+X.</summary>
public sealed class HotkeyService : IDisposable
{
    private const int Id = 1;
    private const HOT_KEY_MODIFIERS Modifiers = HOT_KEY_MODIFIERS.MOD_ALT | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
    private const uint Key = 'X';

    private WindowManager? _manager;
    private HWND _window;
    private bool _registered;

    public event EventHandler? Pressed;

    /// <summary>False when another program already owns the shortcut.</summary>
    public bool Register(Window window)
    {
        _window = (HWND)window.GetWindowHandle();
        _manager = WindowManager.Get(window);
        _manager.WindowMessageReceived += OnMessage;
        return _registered = PInvoke.RegisterHotKey(_window, Id, Modifiers, Key);
    }

    public void Dispose()
    {
        if (_manager is not null) _manager.WindowMessageReceived -= OnMessage;
        _manager = null;
        if (_registered) PInvoke.UnregisterHotKey(_window, Id);
        _registered = false;
    }

    private void OnMessage(object? sender, WindowMessageEventArgs e)
    {
        if (e.Message.MessageId != PInvoke.WM_HOTKEY || e.Message.WParam != Id) return;
        e.Handled = true;
        Pressed?.Invoke(this, EventArgs.Empty);
    }
}
