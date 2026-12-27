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

        _window = new MainWindow(new MainPage(viewModel, () => new SettingsViewModel(settings)));
        _window.Closed += (_, _) => viewModel.Stop();
        _window.Activate();
    }
}
