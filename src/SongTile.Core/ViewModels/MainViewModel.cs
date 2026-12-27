using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SongTile.Core.Audio;
using SongTile.Core.Diagnostics;
using SongTile.Core.Recognition;
using SongTile.Core.Settings;

namespace SongTile.Core.ViewModels;

public sealed class MainViewModel(
    IAudioSource audio, ISongRecognizer recognizer, ISettingsStore settingsStore, IAppLog log)
    : ObservableObject
{
    private const string Prompt = "Tap to identify a song";

    private CancellationTokenSource? _session;
    private string _status = Prompt;
    private string? _errorMessage;
    private double _level;
    private bool _usePcAudio;

    /// <summary>Raised when the user tries to listen before the settings are filled in.</summary>
    public event EventHandler? SetupRequested;

    public ObservableCollection<SongViewModel> Results { get; } = [];

    public bool IsListening => _session is not null;
    public bool IsIdle => _session is null;
    public string ButtonGlyph => IsListening ? "\uE71A" : "\uE8D6";   // stop : music note

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value)) OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => ErrorMessage is not null;

    public double Level
    {
        get => _level;
        private set => SetProperty(ref _level, value);
    }

    public bool UsePcAudio
    {
        get => _usePcAudio;
        set => SetProperty(ref _usePcAudio, value);
    }

    public bool NeedsSetup
    {
        get
        {
            try
            {
                return SettingsValidator.Validate(settingsStore.Load()).Count > 0;
            }
            catch (SettingsException)
            {
                return true;
            }
        }
    }

    /// <summary>Starts listening, or stops if already listening.</summary>
    public async Task ToggleListeningAsync()
    {
        if (_session is not null)
        {
            Stop();
            return;
        }

        ErrorMessage = null;
        if (NeedsSetup)
        {
            SetupRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        using var session = new CancellationTokenSource();
        SetSession(session);
        Results.Clear();
        Status = "Listening...";
        try
        {
            var settings = settingsStore.Load();
            var input = UsePcAudio ? AudioInput.PcPlayback : AudioInput.Microphone;
            var level = new Progress<double>(peak =>
            {
                if (_session == session) Level = Math.Sqrt(peak);
            });

            // Task.Run keeps capture and encoding off the UI thread.
            var songs = await Task.Run(() => recognizer.RecognizeAsync(
                token => OggOpusEncoder.EncodeStreamAsync(MeterAsync(input, level, token), token),
                settings,
                session.Token));

            foreach (var song in songs) Results.Add(new SongViewModel(song));
            Status = songs.Count == 0 ? "No match. Try again closer to the music." : "Found it";
        }
        catch (OperationCanceledException)
        {
            Status = "Stopped";
        }
        catch (Exception ex)
        {
            log.Error("Recognition failed", ex);
            Status = Prompt;
            ErrorMessage = Describe(ex);
        }
        finally
        {
            SetSession(null);
            Level = 0;
        }
    }

    public void Stop() => _session?.Cancel();

    public void ClearError() => ErrorMessage = null;

    private async IAsyncEnumerable<byte[]> MeterAsync(
        AudioInput input, IProgress<double> level, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var pcm in audio.CaptureAsync(input, cancellationToken))
        {
            level.Report(LevelMeter.Peak(pcm));
            yield return pcm;
        }
    }

    private void SetSession(CancellationTokenSource? session)
    {
        _session = session;
        OnPropertyChanged(nameof(IsListening));
        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(ButtonGlyph));
    }

    private static string Describe(Exception exception) => exception switch
    {
        RecognitionException or SettingsException => exception.Message,
        TimeoutException => "Google didn't answer in time. Try again.",
        HttpRequestException or IOException => "Couldn't reach Google. Check your internet connection.",
        UnauthorizedAccessException =>
            "Microphone access is blocked. In Windows privacy settings, let desktop apps use the microphone.",
        COMException => "Couldn't open the audio device. Check that one is connected and enabled.",
        _ => $"Something went wrong: {exception.Message}",
    };
}
