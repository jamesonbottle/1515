using Serilog;
using Serilog.Events;
using SongTile.Core.Library;
using SongTile.Core.Protocol;

namespace SongTile.Core.Tests;

[TestClass]
public sealed class ControllerTests
{
    private static readonly RecognitionTiming Quick = new(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(2));
    private static readonly RecognitionState[] MatchStates =
        [
            RecognitionState.Waiting, RecognitionState.Listening, RecognitionState.Searching, RecognitionState.Idle,
        ];

    [TestMethod]
    public async Task MatchIsSavedAndReported()
    {
        await using var app = await App.CreateAsync((sent, _) =>
        {
            sent();
            return Task.FromResult<RecognizedSong?>(Samples.Song("Found"));
        });
        var states = new List<RecognitionState>();
        app.Controller.StateChanged += (_, _) => states.Add(app.Controller.State);
        Song? matched = null;
        app.Controller.Matched += (_, song) => matched = song;

        await app.Controller.ListenAsync();

        Assert.AreEqual("Found", matched!.Title);
        CollectionAssert.AreEqual(MatchStates, states);
        Assert.HasCount(1, await app.Store.GetSongsAsync(CancellationToken.None));
    }

    [TestMethod]
    public async Task MatchIsReportedOnceItsArtworkIsReady()
    {
        var cover = new SlowArtwork();
        await using var app = await App.CreateAsync(
            (_, _) => Task.FromResult<RecognizedSong?>(Samples.Song("Found")), artwork: cover);
        var saved = new TaskCompletionSource();
        app.Controller.LibraryChanged += (_, _) => saved.TrySetResult();
        Song? matched = null;
        app.Controller.Matched += (_, song) => matched = song;

        var search = app.Controller.ListenAsync();
        await saved.Task;
        Assert.IsNull(matched);

        cover.File.SetResult("cover.jpg");
        await search;

        Assert.AreEqual("cover.jpg", matched!.ArtworkFile);
    }

    [TestMethod]
    public async Task NoMatchIsAState()
    {
        await using var app = await App.CreateAsync((_, _) => Task.FromResult<RecognizedSong?>(null));

        await app.Controller.ListenAsync();

        Assert.AreEqual(RecognitionState.NoMatch, app.Controller.State);
    }

    [TestMethod]
    public async Task ToggleWhileListeningCancels()
    {
        await using var app = await App.CreateAsync(Never);

        var search = app.Controller.ToggleAsync();
        Assert.IsTrue(app.Controller.IsBusy);
        await app.Controller.ToggleAsync();
        await search;

        Assert.AreEqual(RecognitionState.Idle, app.Controller.State);
        Assert.IsNull(app.Controller.Error);
    }

    [TestMethod]
    public async Task GivesUpAfterTheTotalTime()
    {
        await using var app = await App.CreateAsync(Never);

        await app.Controller.ListenAsync();

        Assert.AreEqual(RecognitionError.Timeout, app.Controller.Error);
    }

    [TestMethod]
    public async Task MissingOutputDeviceIsReported()
    {
        await using var app = await App.CreateAsync(
            Never, new FakePcmSource(new RecognitionException(RecognitionError.NoOutputDevice, "none")));

        await app.Controller.ListenAsync();

        Assert.AreEqual(RecognitionError.NoOutputDevice, app.Controller.Error);
    }

    [TestMethod]
    public async Task IncompleteSettingsNeverStartACapture()
    {
        var log = new LogRecorder();
        await using var app = await App.CreateAsync(Never, configured: false, sink: log);

        await app.Controller.ListenAsync();

        Assert.AreEqual(RecognitionError.MissingCredentials, app.Controller.Error);
        Assert.IsFalse(log.Events.Any(e => e.Level >= LogEventLevel.Warning));
    }

    [TestMethod]
    public async Task CaptureWaitsForTheCue()
    {
        var cue = new SlowCue();
        var source = new FakePcmSource();
        await using var app = await App.CreateAsync(
            (_, _) => Task.FromResult<RecognizedSong?>(null), source, cue: cue);

        var search = app.Controller.ListenAsync();
        await cue.Playing.Task;
        Assert.AreEqual(RecognitionState.Waiting, app.Controller.State);
        Assert.AreEqual(0, source.Opens);

        cue.Done.SetResult();
        await search;

        Assert.AreEqual(1, source.Opens);
    }

    [TestMethod]
    public async Task CancellingDuringTheCueNeverStartsACapture()
    {
        var cue = new SlowCue();
        var source = new FakePcmSource();
        await using var app = await App.CreateAsync(Never, source, cue: cue);

        var search = app.Controller.ListenAsync();
        await cue.Playing.Task;
        app.Controller.Cancel();
        await search;

        Assert.AreEqual(0, source.Opens);
        Assert.AreEqual(RecognitionState.Idle, app.Controller.State);
    }

    [TestMethod]
    public async Task CancellingJustAsTheCueEndsStaysCancelled()
    {
        var cue = new SlowCue { IgnoresCancellation = true };
        var source = new FakePcmSource();
        await using var app = await App.CreateAsync(Never, source, cue: cue);

        var search = app.Controller.ListenAsync();
        await cue.Playing.Task;
        app.Controller.Cancel();
        cue.Done.SetResult();
        await search;

        Assert.AreEqual(RecognitionState.Idle, app.Controller.State);
        Assert.AreEqual(0, source.Opens);
    }

    [TestMethod]
    public async Task SavingAnOldSearchLeavesANewOneAlone()
    {
        var calls = 0;
        SlowStore? store = null;
        await using var app = await App.CreateAsync(
            async (sent, cancellationToken) => calls++ == 0
                ? Samples.Song("First")
                : await Never(sent, cancellationToken),
            wrapStore: inner => store = new SlowStore(inner));

        var first = app.Controller.ListenAsync();
        await store!.Saving.Task;   // the match is on its way into the database
        app.Controller.Cancel();
        var second = app.Controller.ListenAsync();

        store.Release.SetResult();
        await first;

        Assert.IsTrue(app.Controller.IsBusy);
        app.Controller.Cancel();
        await second;
    }

    [TestMethod]
    public async Task FailureAfterSavingIsLogged()
    {
        var log = new LogRecorder();
        await using var app = await App.CreateAsync(
            (_, _) => Task.FromResult<RecognizedSong?>(Samples.Song("Found")), sink: log);
        app.Controller.Matched += (_, _) => throw new InvalidOperationException("The handler failed");

        await app.Controller.ListenAsync();

        Assert.IsTrue(log.Events.Any(e => e.Level >= LogEventLevel.Warning && e.Exception is InvalidOperationException));
    }

    private static async Task<RecognizedSong?> Never(Action sent, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return null;
    }

    private sealed class App : IAsyncDisposable
    {
        private readonly TempFolder _folder;
        private readonly Serilog.Core.Logger _log;

        private App(
            TempFolder folder, SqliteLibraryStore store, Serilog.Core.Logger log, RecognitionController controller)
        {
            _folder = folder;
            _log = log;
            Store = store;
            Controller = controller;
        }

        public SqliteLibraryStore Store { get; }

        public RecognitionController Controller { get; }

        public static async Task<App> CreateAsync(
            Func<Action, CancellationToken, Task<RecognizedSong?>> answer,
            FakePcmSource? source = null,
            bool configured = true,
            IArtworkCache? artwork = null,
            Func<ILibraryStore, ILibraryStore>? wrapStore = null,
            LogRecorder? sink = null,
            ISearchCue? cue = null)
        {
            var folder = new TempFolder();
            var configuration = new LoggerConfiguration();
            if (sink is not null) configuration.WriteTo.Sink(sink);
            var log = configuration.CreateLogger();
            var store = new SqliteLibraryStore(folder.File("library.db"));
            if (configured)
            {
                await store.SaveSettingsAsync(
                    new AppSettings
                    {
                        ApiKey = Samples.Credentials.ApiKey,
                        AndroidCert = Samples.Credentials.AndroidCert,
                    },
                    CancellationToken.None);
            }

            var controller = new RecognitionController(
                source ?? new FakePcmSource(),
                new FakeRecognizer(answer),
                wrapStore?.Invoke(store) ?? store,
                artwork ?? new NoArtwork(),
                log,
                Quick,
                cue ?? new NoCue());
            return new App(folder, store, log, controller);
        }

        public async ValueTask DisposeAsync()
        {
            await Store.DisposeAsync();
            _log.Dispose();
            _folder.Dispose();
        }
    }
}
