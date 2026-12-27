using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace SongTile;

public sealed partial class MainWindow : Window
{
    private const int Width = 440;
    private const int Height = 760;

    public MainWindow(Page page)
    {
        InitializeComponent();
        Title = "SongTile";
        Content = page;

        // AppWindow sizes are in physical pixels, so apply the display scale.
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(Width * scale), (int)(Height * scale)));
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);
}
