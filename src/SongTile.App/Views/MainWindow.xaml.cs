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
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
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
        // Home's heading lines up with the artwork, which sits inside its card; Settings' with its page.
        sender.Header = new TextBlock
        {
            Text = Strings.Get(args.IsSettingsSelected ? "PageSettings" : "PageHome"),
            Margin = args.IsSettingsSelected ? default : (Thickness)Application.Current.Resources["ArtworkInset"],
        };
        PageFrame.Navigate(args.IsSettingsSelected ? typeof(SettingsPage) : typeof(MainPage));
    }
}
