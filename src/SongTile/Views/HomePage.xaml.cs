using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SongTile.Core.ViewModels;

namespace SongTile.Views;

public sealed partial class HomePage : Page
{
    public HomePage(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public MainViewModel ViewModel { get; }

    private async void OnListenClick(object sender, RoutedEventArgs e) => await ViewModel.ToggleListeningAsync();
}
