using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using SongTile.Interop;
using Windows.Graphics;

namespace SongTile.Views;

/// <summary>
/// The "Searching" label in the top-right corner of the primary screen. It stays above other
/// windows, lets clicks through, never takes focus and is not listed in Alt+Tab.
/// </summary>
public sealed partial class SearchingOverlay : Window
{
    // All in DIPs.
    private const int TopMargin = 16;
    private const int RightMargin = 24;
    private const int AreaWidth = 360;    // roomier than the label, so large text sizes still fit
    private const int AreaHeight = 96;

    public SearchingOverlay()
    {
        InitializeComponent();
        Title = Services.Strings.Get("AppName");
        SystemBackdrop = new TransparentBackdrop();

        var presenter = OverlappedPresenter.CreateForContextMenu();
        presenter.IsAlwaysOnTop = true;
        presenter.SetBorderAndTitleBar(false, false);   // a context menu has an outline by default
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;

        NativeWindow.MakeOverlay(WinRT.Interop.WindowNative.GetWindowHandle(this));
    }

    public void Show(double backgroundOpacity)
    {
        Tint.Opacity = backgroundOpacity;

        // Twice: arriving on a screen with another scale makes Windows resize the window.
        Place();
        Place();

        AppWindow.Show(activateWindow: false);
        SearchingDots.IsRunning = true;
    }

    public void Hide()
    {
        SearchingDots.IsRunning = false;
        AppWindow.Hide();
    }

    // AppWindow works in physical pixels, so apply the primary screen's scale.
    private void Place()
    {
        var screen = DisplayArea.Primary.OuterBounds;
        var scale = NativeWindow.PrimaryScreenScale();
        int Pixels(int dips) => (int)Math.Round(dips * scale);

        AppWindow.MoveAndResize(new RectInt32(
            screen.X + screen.Width - Pixels(RightMargin) - Pixels(AreaWidth),
            screen.Y + Pixels(TopMargin),
            Pixels(AreaWidth),
            Pixels(AreaHeight)));
    }
}
