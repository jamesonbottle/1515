# SongTile

A portable Windows song recognizer in WinUI 3. It listens to what this PC is playing and names the
song, using the streaming service behind the Google app's song search.

> The service is undocumented. SongTile is not affiliated with or endorsed by Google, it may
> breach Google's terms to use it this way, and it can stop working at any time.

**Privacy:** the audio your PC plays while SongTile is listening is sent to Google. It is never
saved or logged. The microphone is not used.

## Get it

Take the ZIP for your PC from **Releases**, unzip it anywhere you can write to, and start
`SongTile.exe`. It needs Windows 10 1809 or later; nothing else has to be installed. To update,
replace the files and keep the `data` folder. The build is unsigned, so SmartScreen or Smart App
Control may warn about it or block it.

### Or install the MSIX (Windows 11)

The `.msix` is unsigned and meant for testing. In PowerShell **run as administrator**:

```
Add-AppxPackage -Path .\SongTile-<version>-win-x64.msix -AllowUnsigned
```

It keeps its own data, separate from the ZIP's `data` folder, and uninstalling it deletes that data.

## First run

The app opens on its Settings page and asks for:

| Field                     | What it is                                              |
|---------------------------|---------------------------------------------------------|
| API key                   | the Google app's API key                                |
| Android package           | the Google app's ID (pre-filled)                        |
| Signing certificate SHA-1 | fingerprint of the certificate that signs the app       |

The key and certificate are **not** included in this repository. Entering them makes SongTile
present itself to Google as the Google app; that is your decision to make.

## Using it

- **Listen** (Ctrl+L), the tray menu or a global shortcut (**Alt+X** unless changed) from anywhere starts a search; the same cancels it.
- While it searches, a **Searching** label with animated dots sits at the top right of the primary
  screen. Clicks pass through it. It can't show over exclusive fullscreen.
- Matches are kept as a list, newest first. Each has links to open it on YouTube (Ctrl+Y on the
  selected one), copy `artist - title` (Ctrl+C) or delete it (Delete). Settings is in the menu.
- Each match also raises a Windows notification with its cover.
- Settings: the shortcut (up to 3 keys), close to tray (on), minimize to tray (on), start hidden, start with Windows, overlay background opacity.

Everything is kept in the `data` folder next to the exe: the database, covers and logs. The values
you enter are stored there **as plain text**, so don't share that folder.

The icon follows the theme: black on light, white on dark. The tray and taskbar follow the Windows mode,
the title bar follows the app mode. The exe file's own icon is the same in both.

## Build

Needs the .NET 11 SDK on Windows.

```
dotnet build SongTile.slnx -c Release -p:Platform=x64
dotnet test tests/SongTile.Core.Tests
dotnet run --project src/SongTile.App
```

Every push to `main` that passes CI publishes x64 and ARM64 ZIPs to a GitHub Release, numbered
`v1.0.<run>`. A `v*` tag pushed by hand releases that version.

## Credits

The protocol comes from the reverse-engineering notes at
[autowert66/gle-soundsearch](https://github.com/autowert66/gle-soundsearch), copied to
[docs/protocol.md](docs/protocol.md).
