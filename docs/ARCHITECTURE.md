# How it works

macOS has no dynamic island, so the app draws one: a transparent window that covers the whole screen, sits above the menu bar and lets every click through except those on the island.

```
mouse ──▶ NotchController ──▶ AppModel ──▶ IslandRoot (SwiftUI)
                                 ▲
             one-second tick ────┤
             services ───────────┘   music, radio, battery, calendar, camera…
```

## The two targets

- **`GeziraCore`** has no interface and is covered by tests: prayer times, the sun's position on the line, timers, habits and tasks, games, lyrics and YouTube parsing.
- **`Gezira`** is the app.

## Main pieces

| File | Job |
|---|---|
| `NotchController.swift` | Owns the window, finds the notch, decides when to open and close |
| `AppModel.swift` | All state, the one-second tick, alerts, saving |
| `IslandRoot.swift` | The shape, the closed states, the tab bar |
| `HorizonLine.swift` | The line of sky, sun and moon |
| `HomeView`, `MediaViews`, `UtilityViews`, `CalendarService`, `CameraService`, `GamesView` | The tabs |
| `SettingsWindow.swift`, `Preferences.swift` | Settings and how they are stored |

## Opening and closing

The app watches mouse movement and compares the pointer with the visible shape. Resting on it for 130 ms opens it, and leaving it for 280 ms closes it. While the pointer is outside, the window ignores the mouse, so the apps below work normally. It stays open while pinned, while you type in it or while a button is held.

The size of the notch comes from `NSScreen`: the safe area gives its height, and the two areas beside it give its width.

## Prayer times and the line

`PrayerDay` computes the sun's position for the city and the date, then the moment it reaches the angle of each prayer, using the method of that country. `Horizon` turns the current time into a position between Fajr and Isha, or between Isha and Fajr at night. It moves in 1/500 steps, so the closed island is not redrawn every second.

## Data

`records.json` and `preferences.json` in `~/Library/Application Support/Gezira`. Fields missing from an older file take their defaults. A file that cannot be read is kept aside, never overwritten.

## Checking changes

```bash
swift test                               # the logic
./docs/make-screenshots.sh               # every screen, into docs/screenshots
./build.sh
GEZIRA_SELFTEST=/tmp/gezira build/Gezira.app/Contents/MacOS/Gezira
```

The self test runs the real island for about two minutes with sample data: it opens every tab, plays each radio station muted, plays a video, and saves pictures. It never turns on the camera or changes your saved data. Quit the installed app first.
