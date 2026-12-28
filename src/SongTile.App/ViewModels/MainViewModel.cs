using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;
using SongTile.Core;
using SongTile.Core.Library;
using SongTile.Core.Protocol;
using SongTile.Services;
using SQLite;

namespace SongTile.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private static CompositeFormat? s_noYouTubePage;

    private readonly RecognitionController _controller;
    private readonly ILibraryStore _store;
    private readonly IShell _shell;
    private SongViewModel? _selectedSong;
    private string _notice = "";
    private bool _hasNotice;

    public MainViewModel(RecognitionController controller, ILibraryStore store, IShell shell)
    {
        _controller = controller;
        _store = store;
        _shell = shell;
        controller.StateChanged += (_, _) => OnStateChanged();
        controller.LibraryChanged += async (_, _) => await ReloadAsync();
    }

    public event EventHandler? SettingsRequested;

    public ObservableCollection<SongViewModel> Songs { get; } = [];

    public bool IsBusy => _controller.IsBusy;

    public bool IsEmpty => Songs.Count == 0;

    public string ListenLabel => Strings.Get(IsBusy ? "Cancel" : "Listen");

    public string Status => Strings.Get($"State_{_controller.State}");

    public bool HasError => _controller.Error is not null;

    public string ErrorMessage => _controller.Error is { } error ? Strings.Get($"Error_{error}") : "";

    public string Notice
    {
        get => _notice;
        private set => SetProperty(ref _notice, value);
    }

    public bool HasNotice
    {
        get => _hasNotice;
        set => SetProperty(ref _hasNotice, value);
    }

    public SongViewModel? SelectedSong
    {
        get => _selectedSong;
        set => SetProperty(ref _selectedSong, value);
    }

    private static CompositeFormat NoYouTubePage =>
        s_noYouTubePage ??= CompositeFormat.Parse(Strings.Get("NoYouTubePage"));

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var songs = await _store.GetSongsAsync(cancellationToken);
        var selected = SelectedSong;
        Sync(songs);
        // Moving or removing the selected row clears the list's selection.
        SelectedSong = selected is not null && Songs.Contains(selected) ? selected : null;
        OnPropertyChanged(nameof(IsEmpty));
    }

    public void ShowShortcutTaken(string message) => Show(message);

    // Concurrent, because the same button cancels.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ListenAsync()
    {
        HasNotice = false;
        await _controller.ToggleAsync();
    }

    // A row passes itself; the keyboard shortcuts pass nothing and mean the selected row.
    [RelayCommand]
    private async Task OpenOnYouTubeAsync(SongViewModel? song)
    {
        if ((song ?? SelectedSong) is not { } target) return;
        if (YouTubeLink.For(target.YoutubeId) is not { } link)
        {
            Show(string.Format(CultureInfo.CurrentCulture, NoYouTubePage, target.Title));
            return;
        }

        try
        {
            await _shell.OpenAsync(link);
        }
        catch (COMException ex)
        {
            Fail(ex, "OpenFailed");
        }
    }

    [RelayCommand]
    private void Copy(SongViewModel? song)
    {
        if ((song ?? SelectedSong) is not { } target) return;
        try
        {
            _shell.Copy($"{target.Artist} - {target.Title}");
        }
        catch (COMException ex)   // for example, another program is holding the clipboard
        {
            Fail(ex, "CopyFailed");
        }
    }

    [RelayCommand]
    private async Task DeleteAsync(SongViewModel? song, CancellationToken cancellationToken)
    {
        if ((song ?? SelectedSong) is not { } target) return;
        try
        {
            await _store.DeleteSongAsync(target.Id, cancellationToken);
            await LoadAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is SQLiteException or IOException or UnauthorizedAccessException)
        {
            Fail(ex, "DeleteFailed");
        }
    }

    private async Task ReloadAsync()
    {
        try
        {
            await LoadAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Couldn't reload the library");
        }
    }

    // Changes only the rows that differ. Rebuilding the list makes it flash and reload every cover.
    private void Sync(IReadOnlyList<Song> songs)
    {
        var kept = songs.Select(s => s.Id).ToHashSet();
        for (var i = Songs.Count - 1; i >= 0; i--)
            if (!kept.Contains(Songs[i].Id)) Songs.RemoveAt(i);

        for (var i = 0; i < songs.Count; i++)
        {
            var song = songs[i];
            var at = i;
            while (at < Songs.Count && Songs[at].Id != song.Id) at++;

            if (at == Songs.Count)
            {
                Songs.Insert(i, new SongViewModel(song, this));
                continue;
            }

            var row = Songs[at];
            if (at != i)
            {
                Songs.RemoveAt(at);
                Songs.Insert(i, row);
            }

            row.Update(song);
        }
    }

    private void Fail(Exception exception, string textName)
    {
        Log.Warning(exception, "A song action failed: {Action}", textName);
        Show(Strings.Get(textName));
    }

    private void Show(string notice)
    {
        Notice = notice;
        HasNotice = true;
    }

    private void OnStateChanged()
    {
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(ListenLabel));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(ErrorMessage));
        if (_controller.Error == RecognitionError.MissingCredentials)
            SettingsRequested?.Invoke(this, EventArgs.Empty);
    }
}
