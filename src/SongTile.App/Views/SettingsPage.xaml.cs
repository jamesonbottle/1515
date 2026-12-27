using Microsoft.UI.Xaml.Controls;
using SongTile.ViewModels;

namespace SongTile.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsPage()
    {
        ViewModel = App.Get<SettingsViewModel>();
        InitializeComponent();
    }

    public SettingsViewModel ViewModel { get; }
}
