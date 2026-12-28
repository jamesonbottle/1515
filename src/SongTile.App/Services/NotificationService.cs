using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Serilog;
using SongTile.Core;
using SongTile.Core.Library;

namespace SongTile.Services;

/// <summary>
/// Windows notifications: one when a search starts and one for every match. A failure is logged and never
/// stops a search.
/// </summary>
public sealed class NotificationService : ISearchCue, IDisposable
{
    private const string SearchingTag = "searching";

    // Room for Windows' notification sound, which starts a moment after the notification is shown.
    private static readonly TimeSpan SoundTime = TimeSpan.FromSeconds(2);

    private bool _registered;
    private Task _removal = Task.CompletedTask;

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

    public async Task PlayAsync(CancellationToken cancellationToken)
    {
        if (!_registered) return;   // no notification, so no sound to wait for
        await _removal;             // or it could take away the new notification
        cancellationToken.ThrowIfCancellationRequested();
        Show(Strings.Get("State_Searching"), null, null, SearchingTag);
        await Task.Delay(SoundTime, cancellationToken);
    }

    /// <summary>Takes the "Searching" notification away once the search has ended.</summary>
    public Task ClearSearchingAsync() => _registered ? _removal = RemoveSearchingAsync() : _removal;

    public void ShowMatch(Song song)
    {
        ArgumentNullException.ThrowIfNull(song);
        var cover = song.ArtworkFile is { } file && File.Exists(file)
            ? new Uri(file)
            : ThemeIcons.ArtworkPlaceholder;
        Show(song.Title, song.Artist, cover);
    }

    public void ShowText(string title, string? detail = null) => Show(title, detail, null);

    private static async Task RemoveSearchingAsync()
    {
        try
        {
            await AppNotificationManager.Default.RemoveByTagAsync(SearchingTag);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't remove the searching notification");
        }
    }

    private void Show(string title, string? detail, Uri? image, string? tag = null)
    {
        if (!_registered) return;
        try
        {
            var builder = new AppNotificationBuilder().AddText(title);
            if (!string.IsNullOrEmpty(detail)) builder.AddText(detail);
            if (image is not null) builder.SetAppLogoOverride(image);
            if (tag is not null) builder.SetTag(tag);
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
