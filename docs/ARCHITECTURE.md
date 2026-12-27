# How it works

macOS has no dynamic island, so the app draws one: a transparent window that covers the whole screen, sits above the menu bar and lets every click through except those on the island.

```
mouse ──▶ NotchController ──▶ AppModel ──▶ IslandRoot (SwiftUI)
                                 ▲
             one-second tick ────┤
             services ───────────┘   music, radio, battery, calendar, camera…
```

## The two targets

- **`GeziraCore`** has no interface and is covered by tests: prayer times, the sun's position on the line, the colours of the sky, the day's axis, timers, habits and tasks, games, lyrics and YouTube parsing.
- **`Gezira`** is the app.

## Main pieces

| File | Job |
|---|---|
| `NotchController.swift` | Owns the window, finds the notch, decides when to open and close |
| `AppModel.swift` | All state, the one-second tick, alerts, saving |
| `IslandRoot.swift` | The shape, the closed states, the open page |
| `SkyScene.swift` | The open island's sky, horizon and sun, and the words beside the notch |
| `HorizonLine.swift` | The line under the closed notch |
| `HomeView`, `MediaViews`, `UtilityViews`, `CalendarService`, `CameraService`, `GamesView` | The pages |
| `SettingsWindow.swift`, `Preferences.swift` | Settings and how they are stored |

## Opening and closing

The app watches mouse movement and compares the pointer with the visible shape. Resting on it for 130 ms opens it, and leaving it for 280 ms closes it. While the pointer is outside, the window ignores the mouse, so the apps below work normally. It stays open while pinned, while you type in it or while a button is held.

The size of the notch comes from `NSScreen`: the safe area gives its height, and the two areas beside it give its width.

## Prayer times and the line

`PrayerDay` computes the sun's position for the city and the date, then the moment it reaches the angle of each prayer, using the method of that country. `Horizon` turns the current time into a position between Fajr and Isha, or between Isha and Fajr at night. It moves in 1/500 steps, so the closed island is not redrawn every second.

## The open scene

`HijriDay` is the Umm al-Qura date of the city, moved by the user's correction for the local sighting. `Fast` says what a moment of Ramadan is waiting for: Maghrib by day and Fajr by night, from the Maghrib before the first day to the Maghrib of the last.

`RemindersService` reads the Reminders app and hands its items over as `TaskItem`s that are never saved with the island's own; ticking one goes back to its source.

`MCP` holds the protocol and checks every call. An AI app starts the same program with `--mcp`: that copy has no interface, speaks JSON-RPC on standard input and output, and passes each call to the running app through `mcp.sock`, a socket file only the user can open. `BridgeServer` answers it, and exists only while the setting is on.

`SkyColors` blends between fixed sets of colours at the day's prayer times. A test checks every five minutes of a day that white text stays readable on them. `DayAxis` turns minutes into places on the horizon and back, right to left.

`AppModel.scene` says where the horizon and the sun are for the current page. Pages with a lot in them raise the horizon to a band under the notch. In music and focus the sun follows the song or the timer. The island keeps one width (except YouTube, which can be widened), so the words beside the notch never move.

## Verses, hadiths and adhkar

`tools/fetch-readings.py` holds the choice of texts and downloads them from QuranEnc.com and HadeethEnc.com into `ReadingsData.swift`. Never edit that file: the sources ask for their texts to stay unchanged. Each dhikr is cut from its hadith by its first and last words, and a test checks that it is an exact quotation. Run the script again to take newer versions.

## Data

`records.json` and `preferences.json` in `~/Library/Application Support/Gezira`. Fields missing from an older file take their defaults. A file that cannot be read is kept aside, never overwritten.

## Checking changes

```bash
swift test                               # the logic
./docs/make-screenshots.sh               # every screen, into docs/screenshots
./build.sh
GEZIRA_SELFTEST=/tmp/gezira build/Gezira.app/Contents/MacOS/Gezira
```

The self test runs the real island for about two minutes with sample data: it opens every page, plays each radio station muted, plays a video, and saves pictures. It never turns on the camera or changes your saved data. Quit the installed app first.
