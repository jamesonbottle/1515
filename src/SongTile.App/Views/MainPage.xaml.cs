using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SongTile.ViewModels;

namespace SongTile.Views;

public sealed partial class MainPage : Page
{
    private object? _selectedAtPress;

    public MainPage()
    {
        ViewModel = App.Get<MainViewModel>();
        InitializeComponent();
        // The list marks these as handled, so ask for handled ones too.
        Root.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => _selectedAtPress = SongList.SelectedItem), true);
        Root.AddHandler(TappedEvent, new TappedEventHandler(OnTapped), true);
    }

    public MainViewModel ViewModel { get; }

    // A click on the selected row or on empty space clears the selection.
    private void OnTapped(object sender, TappedRoutedEventArgs e)
    {
        var element = e.OriginalSource as DependencyObject;
        while (element is not (null or ListViewItem))
        {
            // Links, buttons and the scroll bar leave the selection alone.
            if (element is ButtonBase or ScrollBar) return;
            element = VisualTreeHelper.GetParent(element);
        }

        if (element is ListViewItem row && !ReferenceEquals(row.Content, _selectedAtPress)) return;
        // Queued, so that the list's own handling of this click can't select the row again.
        DispatcherQueue.TryEnqueue(() => SongList.SelectedItem = null);
    }

    private void OnClearShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        SongList.SelectedItem = null;
        args.Handled = true;
    }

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
