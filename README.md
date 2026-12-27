# SongTile

A small WinUI 3 song recognizer for Windows. It uses the streaming service behind the Google
app's song search (the screen the Android Quick Settings tile opens), so it can also handle
singing and humming.

> The service is undocumented. SongTile is not affiliated with or endorsed by Google, it may
> breach Google's terms to use it this way, and it can stop working at any time.

## Get it

Download `SongTile-win-x64` from the latest successful run on the **Actions** tab, unzip it and
start `SongTile.exe`. It needs Windows 10 1809 or later; you don't need to install .NET.

## First run

The app opens on its Settings page and asks for:

| Field                     | What it is                                              |
|---------------------------|---------------------------------------------------------|
| API key                   | the Google app's API key                                |
| Android package           | the Google app's ID (pre-filled)                        |
| Signing certificate SHA-1 | fingerprint of the certificate that signs the app       |
| Language, Country         | `en-US` and `US` unless you change them                 |

The key and certificate are **not** included in this repository. Entering them makes SongTile
present itself to Google as the Google app; that is your decision to make.

## Using it

**Home** lists the songs from your last search; press **Listen** to search. The menu button opens
**Settings**, where you can also choose between the microphone and this PC's audio.

While it listens, a **Searching** label with a blinking dot sits in the top-right corner of the
primary screen. Clicks pass through it. Settings has a slider for its background opacity.

Values are saved in `%LOCALAPPDATA%\SongTile\settings.json` as plain text. Errors are logged to
`log.txt` in the same folder. Audio recorded while listening is sent to Google.

## Build

Needs the .NET 10 SDK on Windows (or Visual Studio with the WinUI workload).

```
dotnet test tests/SongTile.Core.Tests
dotnet run --project src/SongTile -p:Platform=x64
dotnet publish src/SongTile -c Release -p:Platform=x64 -o publish
```

Use `ARM64` instead of `x64` on an Arm PC.

## Layout

```
src/SongTile/            Windows app: XAML views and microphone / PC audio capture
  Views/                 menu, home and settings pages, searching overlay
  Interop/               Win32 calls that make the overlay see-through
  Audio/                 WASAPI capture (NAudio)
src/SongTile.Core/       everything that doesn't need Windows
  Audio/                 Ogg/Opus encoding (Concentus)
  Recognition/Google/    gRPC streaming client and protobuf messages
  Settings/              validation and storage
  ViewModels/            screen logic
  Diagnostics/           error log
tests/SongTile.Core.Tests/   unit tests, plus client tests against a fake server
```

`App.xaml.cs` is where the parts are wired together.

## Troubleshooting

- **The microphone picks up nothing:** in Windows Settings > Privacy & security > Microphone, turn
  on "Let desktop apps access your microphone".
- **"Google rejected the values":** check the key and certificate in Settings.
- **PC audio finds nothing:** something has to be playing on the default output device.

## Credits

The protocol comes from the reverse-engineering notes at
[autowert66/gle-soundsearch](https://github.com/autowert66/gle-soundsearch/blob/main/PROTOCOL.md).
