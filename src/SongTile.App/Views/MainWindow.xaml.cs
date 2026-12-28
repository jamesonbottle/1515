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
    private static readonly TimeSpan MinimizeAnimation = TimeSpan.FromMilliseconds(300);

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

    /// <summary>Minimizes, then leaves the taskbar, as KeePassXC does on close.</summary>
    public void HideToTray()
    {
        this.Minimize();
        _ = HideOnceMinimizedAsync();
    }

    /// <summary>Hides the minimized window after its animation; hiding at once would cut that off.</summary>
    public async Task HideOnceMinimizedAsync()
    {
        await Task.Delay(MinimizeAnimation);
        if (WindowState == WindowState.Minimized) AppWindow.Hide();   // not if reopened meanwhile
    }

    private void UpdateTitleBarIcon() => AppTitleBar.IconSource =
        new ImageIconSource { ImageSource = new BitmapImage(ThemeIcons.TitleBarImage(Root.ActualTheme)) };

    private void OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        sender.Header = Strings.Get(args.IsSettingsSelected ? "PageSettings" : "PageHome");
        PageFrame.Navigate(args.IsSettingsSelected ? typeof(SettingsPage) : typeof(MainPage));
    }
}
