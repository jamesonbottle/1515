using System.ComponentModel;
using Microsoft.UI.Xaml;
using SongTile.Audio;
using SongTile.Core.Diagnostics;
using SongTile.Core.Recognition.Google;
using SongTile.Core.Settings;
using SongTile.Core.ViewModels;
using SongTile.Views;

namespace SongTile;

public partial class App : Application
{
    private static readonly string DataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SongTile");

    private readonly FileLog _log = new(Path.Combine(DataFolder, "log.txt"));
    private Window? _window;
    private SearchingOverlay? _overlay;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) => _log.Error("Unhandled exception", e.Exception);
    }

    /// <summary>The one place where the app's parts are put together.</summary>
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var settings = new JsonSettingsStore(Path.Combine(DataFolder, "settings.json"));
        var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        var viewModel = new MainViewModel(
            new WasapiAudioSource(), new GoogleSoundSearchClient(http), settings, _log);

        // The overlay is up for exactly as long as the app is listening.
        void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.IsListening)) UpdateOverlay(viewModel.IsListening, settings);
        }

        viewModel.PropertyChanged += OnViewModelChanged;

        _window = new MainWindow(new ShellPage(viewModel, () => new SettingsViewModel(settings)));
        _window.Closed += (_, _) =>
        {
            viewModel.PropertyChanged -= OnViewModelChanged;
            viewModel.Stop();
            _overlay?.Close();   // a hidden window would otherwise keep the app running
        };
        _window.Activate();
    }

    private void UpdateOverlay(bool listening, ISettingsStore settings)
    {
        try
        {
            if (listening) (_overlay ??= new SearchingOverlay()).Show(settings.Load().OverlayOpacity);
            else _overlay?.Hide();
        }
        catch (Exception ex)   // the overlay is a nicety: never lose a search over it
        {
            _log.Error("Couldn't update the overlay", ex);
        }
    }
}
