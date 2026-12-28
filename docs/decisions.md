# Decisions

| Question | Decision |
|---|---|
| When are notifications shown? | On every match. |
| What makes two matches the same song? | `track_id`. When either side has none, artist and title, ignoring case. |
| What does Alt+X do while already listening? | Cancels the search. |
| Custom shortcut | One combination of at most 3 keys: a letter or digit with Ctrl, Alt or Win (Shift may be added), or an F key. |
| Window size | Fixed at 460 x 738 (close to the golden ratio); no resizing or maximizing. |
| Song card | One line each for title and details, so the title sits just under the top of the artwork and the links end on its bottom edge. No selection bar. |
| "Open on YouTube" without a `youtube_id`? | Says which song was recognized and that it has no YouTube page. |
| Languages | Only the en-US resources are shipped. |
| Release files | CI and releases build only the x64 MSIX, unsigned, for installing with `-AllowUnsigned`. |
| Product name | SongTile, kept from the first version. |
| API key, Android package, certificate | Entered by the user in Settings, not kept in source. |
| Searching overlay | The implementation from the first version (`claude/searching-overlay`), not the plan's overlay section. |
| Locale | Fixed to `en-US` / `US`, the only one tested upstream. |
| Window design | The first version's: narrow Mica window, Task Manager style title bar and icon rail (Home under the hamburger, Settings at the bottom), status and Listen button on top, matches as list rows with links, not a grid of tiles. |
