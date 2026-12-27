using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SongTile.Services;
using Windows.Win32;
using Windows.Win32.Foundation;
using WinUIEx;

namespace SongTile.Views;

public sealed partial class MainWindow : WindowEx
{
    public MainWindow()
    {
        InitializeComponent();
        Title = Strings.Get("AppName");
        AppTitleBar.Title = Title;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
        Navigation.SelectedItem = HomeItem;

        // Hiding or leaving the window must not leave the shortcut released.
        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated && PageFrame.Content is SettingsPage page)
                page.ViewModel.CancelRecording();
        };
    }

    public void ShowSettings() => Navigation.SelectedItem = Navigation.SettingsItem;

    public void ShowToUser()
    {
        AppWindow.Show();
        this.Restore();
        Activate();
        PInvoke.SetForegroundWindow((HWND)this.GetWindowHandle());
    }

    private void OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        sender.Header = Strings.Get(args.IsSettingsSelected ? "PageSettings" : "PageHome");
        PageFrame.Navigate(args.IsSettingsSelected ? typeof(SettingsPage) : typeof(MainPage));
    }
}
