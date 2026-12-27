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
    private const string ListenIcon = "\uE8D6";   // music note
    private const string CancelIcon = "\uE71A";   // stop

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

    public string ListenGlyph => IsBusy ? CancelIcon : ListenIcon;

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
        var selected = SelectedSong?.Id;
        Songs.Clear();
        foreach (var song in songs) Songs.Add(new SongViewModel(song, this));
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

    // A row passes itself; the keyboard shortcuts pass nothing and mean the selected row.
    [RelayCommand]
    private async Task OpenOnYouTubeAsync(SongViewModel? song)
    {
        if ((song ?? SelectedSong) is not { } target) return;
        if (YouTubeLink.For(target.YoutubeId) is { } link) await _shell.OpenAsync(link);
        else Show(string.Format(CultureInfo.CurrentCulture, NoYouTubePage, target.Title));
    }

    [RelayCommand]
    private void Copy(SongViewModel? song)
    {
        if ((song ?? SelectedSong) is { } target) _shell.Copy($"{target.Artist} - {target.Title}");
    }

    [RelayCommand]
    private async Task DeleteAsync(SongViewModel? song, CancellationToken cancellationToken)
    {
        if ((song ?? SelectedSong) is not { } target) return;
        await _store.DeleteSongAsync(target.Id, cancellationToken);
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
        OnPropertyChanged(nameof(ListenGlyph));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(ErrorMessage));
        if (_controller.Error == RecognitionError.MissingCredentials)
            SettingsRequested?.Invoke(this, EventArgs.Empty);
    }
}
