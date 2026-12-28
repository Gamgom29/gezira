![Gezira: the sun behind an island on the horizon](docs/brand/cover-en.png)

# Gezira · جزيرة

**[اقرأها بالعربي](README.ar.md)** · **[Gezira for Windows](windows/README.md)**

An Arabic-first dynamic island for the Mac. Hover the notch and it opens into the sky over your city, with your day laid out on the horizon: prayer times, tasks, habits, calendar, music, Quran radio, focus timer, files and small tools. Written in Swift and SwiftUI with no third-party libraries.

https://github.com/user-attachments/assets/4825c6d8-744c-48c2-a398-204814b711db

The story takes 51 seconds, in Egyptian Arabic. If it does not play here, [open it on its own](https://cdn.jsdelivr.net/gh/Gamgom29/gezira@4265a17/docs/video/gezira.mp4).

![Today: the sun, the prayers and the tasks on one horizon](docs/screenshots/home.png)

## The sky

Open, the island is the real sky of the moment. Its colours follow the prayer times of your city, from dawn to stars. The day runs along the horizon from right to left: prayers are marked on it, tasks hang below at their hours, and the sun is where it is now.

![Dawn, morning, late afternoon and night](docs/screenshots/day.png)

The same horizon does other work too. In the music tab the sun is your place in the song, and in the focus tab it is the time left.

## A verse, a hadith and the adhkar

A quiet line in the sky shows the verse of the day, and its hadith from Asr on. Press it for the meaning and the explanation. When it is time for the morning, evening or after-prayer adhkar, the line offers them, with a counter. They are part of the app and work offline.

![The verse and the hadith of the day](docs/screenshots/reading.png)

## Ramadan

In Ramadan the island counts down to iftar by day and to the end of suhoor by night, marks the fast on the horizon, and announces both. The last hour before each shows beside the closed notch. The hadith of the day turns to fasting, then to the last ten nights. It starts and ends by itself with the Umm al-Qura calendar, and one setting moves it a day when your local sighting differs.

![A day of Ramadan](docs/screenshots/ramadan.png)

## Your reminders, and your AI

Reminders from Apple's Reminders app can sit on the horizon beside your tasks. Tick one here and it is ticked on your iPhone too, when its list is on iCloud.

![Reminders on the horizon](docs/screenshots/reminders.png)

AI apps on your Mac, such as Claude Code and Claude Desktop, can use the island through [MCP](https://modelcontextprotocol.io): "plan my day around the prayers", "start 25 minutes of focus", "tell me at the notch when you finish". It is off until you turn it on in **Settings → الربط**, and it cannot delete anything.

## The line under the closed notch

A thin line of sky sits under the notch, with the sun where it really is in your city. The line is your day, from Fajr on the right to Isha on the left. After Isha the sun becomes a crescent, and at every call to prayer the whole line glows for a minute.

![The line after noon, at Maghrib and at night](docs/screenshots/horizon.png)

## Install

### Windows

Download [`Gezira-Setup.exe`](https://github.com/Gamgom29/gezira/releases/download/windows-v0.1.0/Gezira-Setup.exe) and open it: it installs and opens the island by itself. If a blue window says **Windows protected your PC**, press **More info**, then **Run anyway**. [All the steps](windows/README.md#install)

### Mac

Needs macOS 14 or later. Macs without a notch get a notch-sized island at the top of the main display.

**Download**

1. Get `Gezira.zip` from the [latest release](https://github.com/Gamgom29/gezira/releases/latest), unzip it and move `Gezira.app` to Applications.
2. Open it. macOS will refuse the first time, because the app is not notarized by Apple.
3. Go to **System Settings → Privacy & Security**, scroll down and press **Open Anyway**.

If you would rather not run an app that Apple has not checked, build it yourself.

**Build it yourself**

Needs Xcode 26 (Swift 6.2 is the version it is built with).

```bash
git clone https://github.com/Gamgom29/gezira.git
cd gezira
./build.sh
open build/Gezira.app
```

## Use

- **Open:** rest the pointer on the notch. It closes when you leave; the pin keeps it open.
- **From the keyboard:** ⌃⌥G opens today in any app, with the cursor in the task field. Enter adds, Esc closes. Change it in Settings.
- **Drop files:** drag any file to the notch to keep it in the tray.
- **Add a task at a time:** press an hour on the horizon, or drag across a stretch of it.
- **Settings and quit:** use the gear in the open island. The Quit button is at the end of the General page.

See the [guide to every screen](docs/GUIDE.md).

| | |
|---|---|
| ![Prayer](docs/screenshots/prayer.png) **Prayer:** each prayer and its sunnah under its own time | ![Calendar](docs/screenshots/calendar.png) **Calendar:** Gregorian and Hijri, events and tasks |
| ![Music](docs/screenshots/music.png) **Music:** Apple Music and Spotify, with lyrics | ![Radio](docs/screenshots/radio.png) **Quran radio:** live from five countries |
| ![Focus](docs/screenshots/focus.png) **Focus:** pomodoro, timer and stopwatch | ![Games](docs/screenshots/game-2048.png) **Games:** snake, 2048, memory and XO |
| ![Monitor](docs/screenshots/monitor.png) **Monitor:** processor, memory, network, disk | ![Tools](docs/screenshots/tools.png) **Tools:** colour picker, text from screen and more |

## Permissions

Each is asked for only when you use the feature that needs it. The rest works without them.

| Permission | Used for |
|---|---|
| Automation (Music, Spotify) | Showing and controlling the current song |
| Automation (System Events) | The dark mode switch |
| Calendar | Showing your events. Read only |
| Reminders | Showing your reminders, ticking them, and adding to them if you choose a list. Off by default |
| Camera | The mirror tab. On only while that tab is open |
| Screen Recording | Text from screen and screenshots |
| Downloads folder | The AirDrop alert, off by default |

## Privacy

No account, no analytics and no server of ours. Your data stays in `~/Library/Application Support/Gezira`. Clipboard history is kept in memory only, and items that password managers mark as secret are skipped.

The app reaches the internet for: radio streams, YouTube (the videos and channel feeds), and song lyrics, for which the song's title and artist are sent to [lrclib.net](https://lrclib.net). Prayer times are calculated on your Mac.

The AI connection is off by default and opens no network port. When you turn it on, what an AI app reads (prayer times, tasks, shown reminders, and when your calendar is busy, without the titles) goes to the company behind that app.

## Good to know

- The interface is in Egyptian Arabic only.
- Prayer times cover 20 cities and are calculated astronomically, so they can differ by a minute or two from your local mosque.
- macOS may ask for permissions again after an update, because the app is not signed with an Apple certificate.
- It is tested on a MacBook Air M3 with macOS 26. The Intel build has not been run on an Intel Mac.

## Development

[How it works](docs/ARCHITECTURE.md) explains the code. To run the tests:

```bash
swift test
```

The logo files are in [docs/brand](docs/brand), drawn by [make-brand.swift](Resources/make-brand.swift): the island is the notch turned over.

## Licence

[MIT](LICENSE) for the code. The verses and their meanings (التفسير الميسر) come from [QuranEnc.com](https://quranenc.com), and the hadiths, their explanations and the adhkar from [HadeethEnc.com](https://hadeethenc.com). They are shown unchanged, under [those sites' terms](https://quranenc.com/en/home), which also apply to you if you reuse them. Radio streams, YouTube videos, lyrics and product names belong to their owners. The typeface is [IBM Plex Sans Arabic](https://github.com/IBM/plex), under the [SIL Open Font License](Resources/Fonts/LICENSE.txt). This project is not affiliated with Apple, Spotify or YouTube.
