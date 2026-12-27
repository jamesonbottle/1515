using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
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

    // KeyboardAccelerator has no Command property. With no parameter, the commands use the selection.
    private void OnOpenShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.OpenOnYouTubeCommand.Execute(null);
        args.Handled = true;
    }

    private void OnCopyShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.CopyCommand.Execute(null);
        args.Handled = true;
    }

    private void OnDeleteShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.DeleteCommand.Execute(null);
        args.Handled = true;
    }
}
