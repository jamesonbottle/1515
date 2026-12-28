using Serilog;
using SongTile.Core.Audio;
using SongTile.Core.Library;
using SongTile.Core.Protocol;

namespace SongTile.Core;

public enum RecognitionState
{
    Idle,
    Waiting,   // for the start sound to end
    Listening,
    Searching,
    NoMatch,
    Error,
}

public sealed record RecognitionTiming(TimeSpan Listen, TimeSpan Total)
{
    /// <summary>The service closes at about 15-20 s; the client gives up at 20 s.</summary>
    public static RecognitionTiming Default { get; } = new(TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(20));
}

/// <summary>
/// Runs one search at a time, for the window, the tray and the shortcut alike.
/// Call it from one thread; its events are raised on that thread.
/// </summary>
public sealed class RecognitionController(
    IPcmSource source,
    IMusicRecognizer recognizer,
    ILibraryStore store,
    IArtworkCache artwork,
    ILogger log,
    RecognitionTiming timing,
    ISearchCue cue)
{
    private CancellationTokenSource? _current;

    public RecognitionState State { get; private set; }

    public RecognitionError? Error { get; private set; }

    public bool IsBusy =>
        State is RecognitionState.Waiting or RecognitionState.Listening or RecognitionState.Searching;

    public event EventHandler? StateChanged;

    public event EventHandler<Song>? Matched;

    public event EventHandler? LibraryChanged;

    /// <summary>Cancels a running search, otherwise starts one.</summary>
    public async Task ToggleAsync()
    {
        if (IsBusy) Cancel();
        else await ListenAsync();
    }

    public void Cancel()
    {
        if (!IsBusy) return;
        var running = _current;
        _current = null;
        Set(RecognitionState.Idle);
        running?.Cancel();
    }

    public async Task ListenAsync()
    {
        if (IsBusy) return;

        using var session = new CancellationTokenSource();
        _current = session;
        Set(RecognitionState.Waiting);

        using var listen = CancellationTokenSource.CreateLinkedTokenSource(session.Token);

        try
        {
            var settings = await store.GetSettingsAsync(session.Token);
            var credentials = CredentialValidator.Normalize(settings.Credentials);
            if (CredentialValidator.Validate(credentials).Count > 0)
            {
                // Normal on a first run, so not logged as a failure.
                log.Information("Settings are incomplete");
                if (_current == session) Set(RecognitionState.Error, RecognitionError.MissingCredentials);
                return;
            }

            await cue.PlayAsync(session.Token);
            if (_current != session) return;   // cancelled just as the sound ended
            Set(RecognitionState.Listening);

            // Wall clock: loopback delivers nothing during silence. Counted from here, after the cue.
            session.CancelAfter(timing.Total);
            listen.CancelAfter(timing.Listen);

            var stop = listen.Token;
            var audio = OggOpusPipeline.EncodeAsync(await Task.Run(() => source.Open(stop), stop));
            var match = await recognizer.RecognizeAsync(
                audio,
                credentials,
                () => { if (_current == session) Set(RecognitionState.Searching); },
                session.Token);
            await listen.CancelAsync();   // stop capture

            if (_current != session) return;
            if (match is null) Set(RecognitionState.NoMatch);
            else await SaveAsync(match, session);
        }
        catch (Exception ex)
        {
            await listen.CancelAsync();
            if (_current != session)
            {
                // Cancelled by the user, or already saved. Only the cancellation itself is expected.
                if (ex is not OperationCanceledException) log.Warning(ex, "A search failed after it had ended");
                return;
            }

            var error = ex switch
            {
                RecognitionException known => known.Error,
                OperationCanceledException => RecognitionError.Timeout,
                _ => RecognitionError.Failed,
            };
            log.Error(ex, "Search failed: {Error}", error);
            Set(RecognitionState.Error, error);
        }
        finally
        {
            if (_current == session) _current = null;
        }
    }

    private async Task SaveAsync(RecognizedSong match, CancellationTokenSource session)
    {
        var song = await store.SaveMatchAsync(match, DateTime.UtcNow, CancellationToken.None);

        // The user may have cancelled, or begun another search, while this one was being saved.
        if (_current == session)
        {
            _current = null;
            Set(RecognitionState.Idle);
        }
        LibraryChanged?.Invoke(this, EventArgs.Empty);

        try
        {
            // The session's 20 s is for the search; the artwork cache limits how long a cover may take.
            var file = await artwork.GetAsync(song.ArtworkUrl, CancellationToken.None);
            if (file is not null && file != song.ArtworkFile)
            {
                await store.SetArtworkAsync(song.Id, file, CancellationToken.None);
                song.ArtworkFile = file;
                LibraryChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Couldn't save artwork");
        }

        // Last, so the notification has the cover. A cover that can't be had doesn't stop it.
        Matched?.Invoke(this, song);
    }

    private void Set(RecognitionState state, RecognitionError? error = null)
    {
        State = state;
        Error = error;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
