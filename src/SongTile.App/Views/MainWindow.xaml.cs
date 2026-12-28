using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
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
        AppWindow.SetIcon(ThemeIcons.TaskbarIcon);
        Root.Loaded += (_, _) => UpdateTitleBarIcon();
        Root.ActualThemeChanged += (_, _) => UpdateTitleBarIcon();
        // A hidden window still receives this, so the tray stays right.
        WindowManager.Get(this).WindowMessageReceived += (_, e) =>
        {
            if (e.Message.MessageId != PInvoke.WM_SETTINGCHANGE) return;
            AppWindow.SetIcon(ThemeIcons.TaskbarIcon);
            TaskbarThemeMayHaveChanged?.Invoke(this, EventArgs.Empty);
        };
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

    public event EventHandler? TaskbarThemeMayHaveChanged;

    public void ShowSettings() => Navigation.SelectedItem = Navigation.SettingsItem;

    public void ShowToUser()
    {
        AppWindow.Show();
        this.Restore();
        Activate();
        PInvoke.SetForegroundWindow((HWND)this.GetWindowHandle());
    }

    private void UpdateTitleBarIcon() => AppTitleBar.IconSource =
        new ImageIconSource { ImageSource = new BitmapImage(ThemeIcons.TitleBarImage(Root.ActualTheme)) };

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
