using Serilog;
using SongTile.Core;
using SongTile.Views;

namespace SongTile.Services;

/// <summary>Keeps the "Searching" overlay up for as long as a search runs.</summary>
public sealed class OverlayService(SettingsService settings)
{
    private SearchingOverlay? _window;
    private bool _shown;

    public void Attach(RecognitionController controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        controller.StateChanged += (_, _) => Update(controller.IsBusy);
    }

    public void Close()
    {
        _window?.Close();   // a hidden window would otherwise be left behind
        _window = null;
        _shown = false;
    }

    private void Update(bool show)
    {
        if (show == _shown) return;
        _shown = show;
        try
        {
            if (show) (_window ??= new SearchingOverlay()).Show(settings.Current.OverlayOpacity);
            else _window?.Hide();
        }
        catch (Exception ex)   // the overlay is a nicety: never lose a search over it
        {
            Log.Warning(ex, "Couldn't update the overlay");
        }
    }
}
