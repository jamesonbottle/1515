using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SongTile.Core.ViewModels;

namespace SongTile.Views;

public sealed partial class SettingsPage : Page
{
    private readonly Action _saved;

    public SettingsPage(SettingsViewModel viewModel, Action saved)
    {
        ViewModel = viewModel;
        _saved = saved;
        InitializeComponent();
    }

    public SettingsViewModel ViewModel { get; }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.TrySave()) _saved();
    }
}
