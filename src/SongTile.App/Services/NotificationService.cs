using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Serilog;
using SongTile.Core.Library;

namespace SongTile.Services;

/// <summary>Windows notifications, shown for every match. A failure is logged and never stops a search.</summary>
public sealed class NotificationService : IDisposable
{
    private bool _registered;

    public event EventHandler? Clicked;

    public void Register()
    {
        try
        {
            if (!AppNotificationManager.IsSupported())
            {
                Log.Warning("Notifications aren't available, for example in an elevated process");
                return;
            }

            // Subscribe first: registering delivers a click that started the app.
            AppNotificationManager.Default.NotificationInvoked += OnInvoked;
            AppNotificationManager.Default.Register();
            _registered = true;
            Log.Information("Notifications registered");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't register for notifications");
        }
    }

    public void ShowMatch(Song song)
    {
        ArgumentNullException.ThrowIfNull(song);
        var cover = song.ArtworkFile is { } file && File.Exists(file)
            ? new Uri(file)
            : ThemeIcons.ArtworkPlaceholder;
        Show(song.Title, song.Artist, cover);
    }

    public void ShowText(string title, string? detail = null) => Show(title, detail, null);

    private void Show(string title, string? detail, Uri? image)
    {
        if (!_registered) return;
        try
        {
            var builder = new AppNotificationBuilder().AddText(title);
            if (!string.IsNullOrEmpty(detail)) builder.AddText(detail);
            if (image is not null) builder.SetAppLogoOverride(image);
            AppNotificationManager.Default.Show(builder.BuildNotification());
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't show a notification");
        }
    }

    public void Dispose()
    {
        if (!_registered) return;
        _registered = false;
        try
        {
            AppNotificationManager.Default.NotificationInvoked -= OnInvoked;
            AppNotificationManager.Default.Unregister();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't unregister notifications");
        }
    }

    private void OnInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args) =>
        Clicked?.Invoke(this, EventArgs.Empty);
}
