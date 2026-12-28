# Workarounds, hacks and shortcuts

Audit of `ace9272` (main, 2026-12-28). Line numbers refer to that commit.

**Baseline** (CI, windows-latest, .NET SDK 11): 0 build warnings, 0 errors, 39 of 39 tests passed, none skipped.

**Secrets:** none found. All history of every branch on the remote was searched for API keys, tokens, private
keys, certificate fingerprints and credential files. Branches already deleted from the remote were not searched.

There are no TODO, FIXME or HACK comments, no disabled tests and no `#pragma warning disable`. Most items
below were found by reading the code. The whole repository was written on 2026-12-27 and 28, so "why" comes
from a short history.

## Findings, most severe first

| # | Severity | Where | What | Status |
|---|----------|-------|------|--------|
| H1 | High | `ArtworkCache.cs:37-41`, `RecognitionController.cs:127-128` | Cover download has no time limit, and the size limit is applied after downloading | **fixed** |
| H2 | Medium | `RecognitionController.cs:120-122` | A search that finishes saving resets the state of a newer search | **fixed** |
| H3 | Medium | `RecognitionController.cs:101` | Exceptions raised after the save are swallowed without a log line | **fixed** |
| H4 | Medium | `App.xaml.cs:51-55` | Every unhandled UI exception is marked handled and the app carries on | **fixed** |
| H5 | Medium | `Autostart.cs:42-43` | Windows' answer to "enable at startup" is ignored, so the switch can show On while it is off | **fixed** |
| H6 | Low | `RecognitionController.cs:82-83` | An exception is thrown to jump to the handler for a normal state, and logged as an error | **fixed** |
| H7 | Low | `PackageInfo.cs:10-19` | An exception is used to detect an unpackaged run | **fixed** |
| H8 | Low | `Fakes.cs:50-56` | Empty `catch` hides a temp folder that can't be deleted | **fixed** |
| H9 | Low | `ControllerTests.cs:120,122` | `null!` to get past nullable checks | **fixed** |
| H10 | Low | `SongTile.Core.Tests.csproj:4-5` | `NoWarn` for CA1861 | **fixed** |
| H11 | Low | `App.xaml.cs:184-185`, `SettingsViewModel.cs:141` | `Replace("{0}", ...)` instead of formatting the resource string | **fixed** |
| H12 | Low | `ci.yml:49` | A 20 s sleep stands in for "the app has started" | **fixed** |
| H13 | Low | `ArtworkCache.cs:53` | Core class writes to the global logger instead of an injected one | **fixed** |
| H14 | Low | `AppSettings.cs:20-28` | A setting is stored inverted to avoid a database migration | **fixed** |
| H15 | Low | `Directory.Packages.props` | Floating package versions: a build can change with no commit | **fixed** |

### H1. Cover download is unbounded
The controller passes `CancellationToken.None` because "a cover gets its own limit from HttpClient". With
`HttpCompletionOption.ResponseHeadersRead` neither `HttpClient.Timeout` nor the resilience handler's timeouts
cover reading the body, so a stalled body never ends: no notification, and the search task never completes.
A response without `Content-Length` is also read in full before the 10 MB check. **Added** in `f0b8d4e`.
**Fix:** a deadline in `ArtworkCache` covering headers and body, and a buffer limit enforced while reading.

### H2. A finished search resets a newer one
`SaveAsync` sets `_current = null` and `Idle` after awaiting the database, without checking that its search is
still the current one. Cancel and Listen during that await, and the new search shows Idle, can't be cancelled
and has its result thrown away. **Added** in `f0b8d4e`. **Fix:** only reset the state the search still owns.

### H3. Exceptions after the save vanish
The catch-all returns silently when `_current != session`, meant for "cancelled by the user". `SaveAsync` also
clears `_current`, so a failure in a `LibraryChanged` or `Matched` handler is dropped with no log. **Added** in
`f0b8d4e`. **Fix:** stay silent only for cancellation; log anything else.

### H4. Unhandled UI exceptions are swallowed
`e.Handled = true` keeps the app running in an unknown state. `Copy` and `Delete` rely on it: their failures
are only logged, and the user sees nothing. **Added** in `f0b8d4e`, probably so that a tray app doesn't vanish.
**Fix:** handle the expected failures where they happen and let the rest crash. This changes what users see.

### H5. Autostart state is ignored
`RequestEnableAsync` returns the resulting state, which is `DisabledByUser` when the task was turned off in Task
Manager. It is discarded, so the Settings switch stays On. **Added** in `7bdce61`. **Fix:** read the state back and
show it. This needs new text and behaviour in Settings.

### H6. Exception as control flow for missing settings
`throw new RecognitionException(MissingCredentials)` two lines inside the `try` that catches it, so a first run
logs an error with a stack trace. **Added** in `f0b8d4e`. **Fix:** set the state directly.

### H7. Exception as control flow for package identity
`Package.Current` throws when unpackaged. **Added** in `7bdce61`. **Fix:** `GetCurrentPackageFullName`, which
reports "no package" as a return code.

### H8. Empty catch in test cleanup
**Added** in `f0b8d4e`, probably for SQLite files still open on Windows. **Fix:** remove it, so that a leaked
handle fails the test that leaked it.

### H9. `null!` in tests
An async factory assigns two properties after construction. **Added** in `f0b8d4e`. **Fix:** pass them to the
constructor.

### H10. CA1861 suppressed
Project-wide, for a few constant arrays. **Added** in `b5ebe81` to get a build through. **Fix:** hold the arrays in
`static readonly` fields and remove the suppression.

### H11. String replacement instead of formatting
The same code twice, beside `MainViewModel`, which formats its template properly. **Added** in `bdcce4e`,
probably to avoid analyzer CA1863. **Fix:** format all templates through one cached `CompositeFormat`.

### H12. CI sleeps until the app has started
It never checks that startup finished: an app stuck in startup passes. **Added** in `f0b8d4e`. **Fix:** the app logs
that it has started, CI waits for that line, and the 20 s "stays running" check stays after it.

### H13. Global logger in Core
`RecognitionController` takes an `ILogger`; `ArtworkCache` calls `Serilog.Log`. **Added** in `f0b8d4e`.
**Fix:** take `ILogger` in the constructor. That changes a public constructor.

### H14. Inverted setting
`KeepMinimizedOnTaskbar` is stored so that older databases get "minimize to tray". **Added** in `f9ffb06`.
**Fix:** store `MinimizeToTray` and migrate at schema version 3. That changes the database schema.

### H15. Floating versions
`8.*`, `2.*` and so on. **Added** in `f0b8d4e`. **Fix:** pin versions and let Dependabot, already configured, raise
them. That changes how dependencies are updated.

## Since the audit

- H1's test didn't compile (CA2027), so CI failed on the first three fix commits. Fixed; CI runs from there on.
- H5: the Settings page now shows what Windows will do, with a warning when it refuses. The stored setting keeps
  what the user asked for. For an unpackaged run, only a failed registry write counts as a refusal.
- H14: the database is now schema 3. An older build refuses to open it.
- H15: versions are the ones CI resolved on 2026-12-28.
- Not tried by hand: the autostart warning, the messages for a failed copy, delete or open, and the app ending on
  an unexpected UI exception.

## Workarounds that look justified

| # | Where | What | Status |
|---|-------|------|--------|
| K1 | `NativeWindow.cs:40-50,71-80`, `TransparentBackdrop.cs` | Blur-behind over an empty region and painting black, to make the overlay transparent | open |
| K2 | `SearchingOverlay.xaml.cs:39-41` | `Place()` called twice, for per-monitor DPI | open |
| K3 | `MainWindow.xaml.cs:14,63-68` | Fixed 300 ms wait for the minimize animation | open |
| K4 | `SettingsPage.xaml:6-8` | `IsTabStop` on the `ScrollViewer` to stop it jumping | open |
| K5 | `SongTile.App.csproj:41-59` | MSBuild targets that filter `.mui` files, one hooking a private target | open |
| K6 | `App.xaml.cs:21` | `SuppressMessage` for CA1001 | open |
| K7 | `ArtworkCache.cs:30-33` | Re-fetches covers that an older build saved as `.img` | open |

## Checked and not counted

- `_ = Task.Run(...)` in `OggOpusPipeline`: failures travel through the pipe to the reader.
- `_ = TrySaveAsync(...)`, `_ = ApplyStartupTaskAsync(...)`: both catch and report their own failures.
- Empty `catch (OperationCanceledException)` in `S3Recognizer.UploadAsync`: filtered to our own cancellation.
- `TryWriteAsync` returning false: the read side reports why the call ended.
- `catch { ...; throw; }` in `WasapiLoopbackSource` and `SqliteLibraryStore`: cleanup, then rethrow.
- Catch-and-log around notifications, the overlay, autostart and covers: optional features, each logged.
- `_ =` on Win32 calls in `NativeWindow`: cosmetic calls with nothing to do on failure.
- `_host!` and `Path.GetDirectoryName(...)!`: the value can't be null there.
- `CancellationToken.None` when saving a match or settings: a save must not be cut off half way.
- Fixed `en-US`/`US` locale, unnamed protocol numbers: recorded decisions and the reverse-engineered protocol.
- Registry read in `ThemeIcons`: WinUI reports the app mode only, not the Windows mode.
