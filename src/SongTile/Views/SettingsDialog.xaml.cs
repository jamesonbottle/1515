using Microsoft.UI.Xaml.Controls;
using SongTile.Core.ViewModels;

namespace SongTile.Views;

public sealed partial class SettingsDialog : ContentDialog
{
    public SettingsDialog(SettingsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public SettingsViewModel ViewModel { get; }

    // Keep the dialog open while there is something to fix.
    private void OnSaveClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) =>
        args.Cancel = !ViewModel.TrySave();
}
