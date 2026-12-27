using SongTile.Core.Recognition;
using SongTile.Core.Settings;
using SongTile.Core.ViewModels;

namespace SongTile.Core.Tests;

public class MainViewModelTests
{
    private static readonly IReadOnlyList<Song> OneSong = [new("Title", "Artist", null, null, null)];

    [Fact]
    public async Task Asks_for_setup_before_listening()
    {
        var screen = Screen(_ => Task.FromResult(OneSong), new AppSettings());
        var asked = false;
        screen.SetupRequested += (_, _) => asked = true;

        await screen.ToggleListeningAsync();

        Assert.True(asked);
        Assert.Empty(screen.Results);
    }

    [Fact]
    public async Task Shows_the_songs_that_were_found()
    {
        var screen = Screen(_ => Task.FromResult(OneSong));

        await screen.ToggleListeningAsync();

        Assert.Equal("Artist", Assert.Single(screen.Results).Subtitle);
        Assert.Equal("Found it", screen.Status);
        Assert.True(screen.IsIdle);
    }

    [Fact]
    public async Task Shows_errors_from_the_service()
    {
        var screen = Screen(_ => throw new RecognitionException("Nope."));

        await screen.ToggleListeningAsync();

        Assert.Equal("Nope.", screen.ErrorMessage);
        Assert.True(screen.IsIdle);
    }

    [Fact]
    public async Task A_second_tap_stops_listening()
    {
        var screen = Screen(async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return OneSong;
        });

        var listening = screen.ToggleListeningAsync();
        Assert.True(screen.IsListening);

        await screen.ToggleListeningAsync();
        await listening.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal("Stopped", screen.Status);
        Assert.True(screen.IsIdle);
    }

    private static MainViewModel Screen(
        Func<CancellationToken, Task<IReadOnlyList<Song>>> answer, AppSettings? settings = null) => new(
        new SilentAudioSource(),
        new FakeRecognizer(answer),
        new MemorySettingsStore(settings ?? Sample.Settings),
        new NullLog());
}
