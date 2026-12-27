using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SongTile.Core.ViewModels;

namespace SongTile.Views;

/// <summary>The hamburger menu and the page chosen in it.</summary>
public sealed partial class ShellPage : Page
{
    private readonly MainViewModel _viewModel;
    private readonly Func<SettingsViewModel> _createSettings;
    private readonly HomePage _home;

    public ShellPage(MainViewModel viewModel, Func<SettingsViewModel> createSettings)
    {
        _viewModel = viewModel;
        _createSettings = createSettings;
        _home = new HomePage(viewModel);
        InitializeComponent();

        viewModel.SetupRequested += (_, _) => Navigation.SelectedItem = Navigation.SettingsItem;
        Loaded += OnFirstLoaded;
    }

    private void OnFirstLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnFirstLoaded;
        // On first launch there is nothing to do but fill in the settings.
        Navigation.SelectedItem = _viewModel.NeedsSetup ? Navigation.SettingsItem : HomeItem;
    }

    private void OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        sender.Header = args.IsSettingsSelected ? "Settings" : "Home";
        PageHost.Content = args.IsSettingsSelected
            ? new SettingsPage(_createSettings(), _viewModel.ClearError)   // reload what is saved
            : _home;
    }
}
