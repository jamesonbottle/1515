using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using SongTile.Core.Library;
using SongTile.ViewModels;
using Windows.System;
using Windows.UI.Core;

namespace SongTile.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsPage()
    {
        ViewModel = App.Get<SettingsViewModel>();
        InitializeComponent();
        Unloaded += (_, _) => ViewModel.CancelRecording();
    }

    public SettingsViewModel ViewModel { get; }

    private void OnHotkeyLostFocus(object sender, RoutedEventArgs e) => ViewModel.CancelRecording();

    // Preview, so that Enter and Space are recorded or ignored instead of pressing the button.
    private async void OnHotkeyKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!ViewModel.IsRecording || e.Key == VirtualKey.Tab) return;
        e.Handled = true;
        if (e.Key == VirtualKey.Escape)
        {
            ViewModel.CancelRecording();
            return;
        }
        if (e.Key is VirtualKey.Control or VirtualKey.Shift or VirtualKey.Menu
            or VirtualKey.LeftWindows or VirtualKey.RightWindows) return;

        var modifiers = HotkeyModifiers.None;
        if (IsDown(VirtualKey.Control)) modifiers |= HotkeyModifiers.Control;
        if (IsDown(VirtualKey.Menu)) modifiers |= HotkeyModifiers.Alt;
        if (IsDown(VirtualKey.Shift)) modifiers |= HotkeyModifiers.Shift;
        if (IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows)) modifiers |= HotkeyModifiers.Windows;
        await ViewModel.RecordAsync(new Hotkey(modifiers, (int)e.Key));
    }

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
}
