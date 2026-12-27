using Microsoft.UI.Xaml;
using SongTile.Core.Library;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using WinUIEx;
using WinUIEx.Messaging;

namespace SongTile.Services;

public interface IHotkeyService
{
    /// <summary>False, keeping the old shortcut, when another program owns the new one.</summary>
    bool TryChange(Hotkey hotkey);

    /// <summary>Releases the shortcut, so that a new one can be typed.</summary>
    void Release();

    void Restore();
}

/// <summary>The global shortcut.</summary>
public sealed class HotkeyService : IHotkeyService, IDisposable
{
    private const int Id = 1;

    private WindowManager? _manager;
    private HWND _window;
    private Hotkey _hotkey = Hotkey.Default;
    private bool _registered;

    public event EventHandler? Pressed;

    /// <summary>False when another program already owns the shortcut.</summary>
    public bool Register(Window window, Hotkey hotkey)
    {
        _window = (HWND)window.GetWindowHandle();
        _manager = WindowManager.Get(window);
        _manager.WindowMessageReceived += OnMessage;
        _hotkey = hotkey;
        return Take(hotkey);
    }

    public bool TryChange(Hotkey hotkey)
    {
        Release();
        if (Take(hotkey))
        {
            _hotkey = hotkey;
            return true;
        }
        Restore();
        return false;
    }

    public void Release()
    {
        if (_registered) PInvoke.UnregisterHotKey(_window, Id);
        _registered = false;
    }

    public void Restore()
    {
        if (!_registered && _manager is not null) Take(_hotkey);
    }

    public void Dispose()
    {
        Release();
        if (_manager is not null) _manager.WindowMessageReceived -= OnMessage;
        _manager = null;
    }

    private bool Take(Hotkey hotkey) => _registered = PInvoke.RegisterHotKey(
        _window, Id, (HOT_KEY_MODIFIERS)hotkey.Modifiers | HOT_KEY_MODIFIERS.MOD_NOREPEAT, (uint)hotkey.Key);

    private void OnMessage(object? sender, WindowMessageEventArgs e)
    {
        if (e.Message.MessageId != PInvoke.WM_HOTKEY || e.Message.WParam != Id) return;
        e.Handled = true;
        Pressed?.Invoke(this, EventArgs.Empty);
    }
}
