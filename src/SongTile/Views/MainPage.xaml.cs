using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SongTile.Core.ViewModels;

namespace SongTile.Views;

public sealed partial class MainPage : Page
{
    private readonly Func<SettingsViewModel> _createSettings;
    private bool _dialogOpen;

    public MainPage(MainViewModel viewModel, Func<SettingsViewModel> createSettings)
    {
        ViewModel = viewModel;
        _createSettings = createSettings;
        InitializeComponent();

        ViewModel.SetupRequested += async (_, _) => await ShowSettingsAsync();
        Loaded += OnFirstLoaded;
    }

    public MainViewModel ViewModel { get; }

    private async void OnFirstLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnFirstLoaded;
        if (ViewModel.NeedsSetup) await ShowSettingsAsync();   // ask on first launch
    }

    private async void OnListenClick(object sender, RoutedEventArgs e) => await ViewModel.ToggleListeningAsync();

    private async void OnSettingsClick(object sender, RoutedEventArgs e) => await ShowSettingsAsync();

    private async Task ShowSettingsAsync()
    {
        if (_dialogOpen) return;   // WinUI allows one dialog at a time
        _dialogOpen = true;
        try
        {
            var dialog = new SettingsDialog(_createSettings()) { XamlRoot = XamlRoot };
            if (await dialog.ShowAsync() == ContentDialogResult.Primary) ViewModel.ClearError();
        }
        finally
        {
            _dialogOpen = false;
        }
    }
}
