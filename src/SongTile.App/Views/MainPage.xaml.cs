using Microsoft.UI.Xaml.Controls;
using SongTile.ViewModels;

namespace SongTile.Views;

public sealed partial class MainPage : Page
{
    public MainPage()
    {
        ViewModel = App.Get<MainViewModel>();
        InitializeComponent();
    }

    public MainViewModel ViewModel { get; }
}
