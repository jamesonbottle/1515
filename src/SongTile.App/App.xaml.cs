using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Grpc.Net.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Serilog;
using SongTile.Core;
using SongTile.Core.Audio;
using SongTile.Core.Library;
using SongTile.Core.Protocol;
using SongTile.Services;
using SongTile.ViewModels;
using SongTile.Views;
using WinUIEx;
using Proto = Speech.S3;

namespace SongTile;

[SuppressMessage("Design", "CA1001", Justification = "The host is disposed in QuitAsync.")]
public partial class App : Application
{
    // The portable ZIP writes next to the exe. An installed package's folder is read-only, so it uses its
    // own app data, which uninstalling removes.
    private static readonly string DataFolder = Path.Combine(
        PackageInfo.IsPackaged ? Windows.Storage.ApplicationData.Current.LocalFolder.Path : AppContext.BaseDirectory,
        "data");

    private const string DatabaseFile = "songtile.db";
    private const string ArtworkFolder = "art";
    private const string LogFile = "logs/songtile-.log";
    private const int LogFilesKept = 7;
    private const string ArtworkClient = "artwork";

    private DispatcherQueue? _dispatcher;
    private IHost? _host;
    private MainWindow? _window;
    private bool _quitting;

    public App()
    {
        Log.Logger = new LoggerConfiguration()
            .WriteTo.File(
                Path.Combine(DataFolder, LogFile),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: LogFilesKept,
                formatProvider: CultureInfo.InvariantCulture)
            .CreateLogger();

        // Logged, not handled: after an unexpected failure the app's state is unknown, so it ends.
        UnhandledException += (_, e) =>
        {
            Log.Fatal(e.Exception, "Unhandled UI exception");
            Log.CloseAndFlush();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Log.Fatal(e.ExceptionObject as Exception, "Unhandled exception");
            Log.CloseAndFlush();
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error(e.Exception, "Unobserved task exception");
            e.SetObserved();
        };

        InitializeComponent();

        // The app lives in the tray, so hiding the last window must not end it.
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
    }

    public static T Get<T>() where T : notnull => ((App)Current)._host!.Services.GetRequiredService<T>();

    public void ShowFromAnotherThread() => _dispatcher?.TryEnqueue(() => _window?.ShowToUser());

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        _dispatcher = DispatcherQueue.GetForCurrentThread();
        try
        {
            await StartAsync();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Couldn't start");
            await Log.CloseAndFlushAsync();
            Exit();
        }
    }

    private static IHost BuildHost()
    {
        var builder = Host.CreateApplicationBuilder(
            new HostApplicationBuilderSettings { ContentRootPath = AppContext.BaseDirectory, DisableDefaults = true });
        var services = builder.Services;

        services.AddHttpClient(ArtworkClient).AddStandardResilienceHandler();
        services.AddSingleton(Log.Logger);
        services.AddSingleton(_ => GrpcChannel.ForAddress(ProtocolConstants.Endpoint));
        services.AddSingleton(p =>
            new Proto.S3StubbyClientConnectorService.S3StubbyClientConnectorServiceClient(
                p.GetRequiredService<GrpcChannel>()));
        services.AddSingleton<IMusicRecognizer, S3Recognizer>();
        services.AddSingleton<IPcmSource, WasapiLoopbackSource>();
        services.AddSingleton<ILibraryStore>(_ => new SqliteLibraryStore(Path.Combine(DataFolder, DatabaseFile)));
        services.AddSingleton<IArtworkCache>(p => new ArtworkCache(
            p.GetRequiredService<IHttpClientFactory>().CreateClient(ArtworkClient),
            Path.Combine(DataFolder, ArtworkFolder),
            p.GetRequiredService<ILogger>()));
        services.AddSingleton(RecognitionTiming.Default);
        services.AddSingleton<RecognitionController>();
        services.AddSingleton<SettingsService>();
        services.AddSingleton<IShell, Shell>();
        services.AddSingleton<MainViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddSingleton<NotificationService>();
        services.AddSingleton<ISearchCue>(p => p.GetRequiredService<NotificationService>());
        services.AddSingleton<TrayService>();
        services.AddSingleton<HotkeyService>();
        services.AddSingleton<IHotkeyService>(p => p.GetRequiredService<HotkeyService>());
        return builder.Build();
    }

    private async Task StartAsync()
    {
        _host = BuildHost();
        var settings = Get<SettingsService>();
        var viewModel = Get<MainViewModel>();
        var controller = Get<RecognitionController>();

        await settings.LoadAsync(CancellationToken.None);
        await viewModel.LoadAsync(CancellationToken.None);
        _ = Autostart.ApplyAsync(settings.Current.Autostart);

        var window = _window = new MainWindow();
        viewModel.SettingsRequested += (_, _) =>
        {
            window.ShowSettings();
            window.ShowToUser();
        };
        window.AppWindow.Closing += async (_, e) =>
        {
            if (_quitting) return;
            e.Cancel = true;
            if (settings.Current.CloseToTray) window.HideToTray();
            else await QuitAsync();
        };

        // As in KeePassXC: a minimized window leaves the taskbar and waits in the tray.
        window.WindowStateChanged += (_, state) =>
        {
            if (state == WindowState.Minimized && settings.Current.MinimizeToTray) _ = window.HideOnceMinimizedAsync();
        };

        var notifications = Get<NotificationService>();
        notifications.Clicked += (_, _) => ShowFromAnotherThread();
        notifications.Register();
        controller.StateChanged += (_, _) =>
        {
            if (!controller.IsBusy) _ = notifications.ClearSearchingAsync();
        };
        controller.Matched += (_, song) => notifications.ShowMatch(song);

        var tray = Get<TrayService>();
        tray.ListenRequested += (_, _) => viewModel.ListenCommand.Execute(null);
        tray.OpenRequested += (_, _) => window.ShowToUser();
        tray.QuitRequested += async (_, _) => await QuitAsync();
        tray.Show();
        window.TaskbarThemeMayHaveChanged += (_, _) => tray.RefreshIcon();

        var hotkey = Get<HotkeyService>();
        hotkey.Pressed += (_, _) => viewModel.ListenCommand.Execute(null);
        var shortcutTaken = !hotkey.Register(window, settings.Current.Hotkey);
        if (shortcutTaken)
        {
            Log.Warning("The global shortcut is already taken");
            viewModel.ShowShortcutTaken(ShortcutTakenText(settings.Current.Hotkey));
        }

        var needsSetup = CredentialValidator.Validate(settings.Current.Credentials).Count > 0;
        if (needsSetup) window.ShowSettings();
        // Start hidden only counts while Start with Windows is on; Settings greys it out otherwise.
        var startHidden = settings.Current is { Autostart: true, StartHidden: true };
        if (needsSetup || !startHidden) window.ShowToUser();
        else if (shortcutTaken) notifications.ShowText(ShortcutTakenText(settings.Current.Hotkey));
        Log.Information("Started");   // CI waits for this line
    }

    private static string ShortcutTakenText(Hotkey hotkey) =>
        Strings.Format("ShortcutTaken", HotkeyNames.For(hotkey));

    private async Task QuitAsync()
    {
        if (_quitting) return;
        _quitting = true;
        try
        {
            Get<RecognitionController>().Cancel();
            Get<HotkeyService>().Dispose();
            Get<TrayService>().Dispose();
            await Get<NotificationService>().ClearSearchingAsync();
            Get<NotificationService>().Dispose();
            _window?.Close();
            await ((IAsyncDisposable)_host!).DisposeAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't shut down cleanly");
        }
        finally
        {
            await Log.CloseAndFlushAsync();
            Exit();
        }
    }
}
