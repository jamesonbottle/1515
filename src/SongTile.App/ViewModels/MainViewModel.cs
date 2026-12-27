using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;
using SongTile.Core;
using SongTile.Core.Library;
using SongTile.Core.Protocol;
using SongTile.Services;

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
        set
        {
            if (!SetProperty(ref _selectedSong, value)) return;
            OpenOnYouTubeCommand.NotifyCanExecuteChanged();
            CopyCommand.NotifyCanExecuteChanged();
            DeleteCommand.NotifyCanExecuteChanged();
        }
    }

    private bool HasSelection => SelectedSong is not null;

    private static CompositeFormat NoYouTubePage =>
        s_noYouTubePage ??= CompositeFormat.Parse(Strings.Get("NoYouTubePage"));

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var songs = await _store.GetSongsAsync(cancellationToken);
        var selected = SelectedSong?.Id;
        Songs.Clear();
        foreach (var song in songs) Songs.Add(new SongViewModel(song));
        SelectedSong = Songs.FirstOrDefault(s => s.Id == selected);
        OnPropertyChanged(nameof(IsEmpty));
    }

    public void ShowShortcutTaken() => Show(Strings.Get("ShortcutTaken"));

    // Concurrent, because the same button cancels.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ListenAsync()
    {
        HasNotice = false;
        await _controller.ToggleAsync();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task OpenOnYouTubeAsync()
    {
        if (SelectedSong is not { } song) return;
        if (YouTubeLink.For(song.YoutubeId) is { } link) await _shell.OpenAsync(link);
        else Show(string.Format(CultureInfo.CurrentCulture, NoYouTubePage, song.Title));
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Copy()
    {
        if (SelectedSong is { } song) _shell.Copy($"{song.Artist} - {song.Title}");
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task DeleteAsync(CancellationToken cancellationToken)
    {
        if (SelectedSong is not { } song) return;
        await _store.DeleteSongAsync(song.Id, cancellationToken);
        await LoadAsync(cancellationToken);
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
