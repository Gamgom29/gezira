# Gezira for Windows

**[اقرأها بالعربي](README.ar.md)** · [The Mac version](../README.md)

The same island for Windows 10 (2004 or later) and Windows 11, written in C# and WPF. It sits at the top middle of the main display. Rest the pointer on it and it opens.

![Today on Windows](docs/home.png)

Everything has its place in it: today with tasks and habits, prayer times, Ramadan, verses and adhkar, calendar, music with lyrics, Quran radio, YouTube, focus, files and clipboard, camera, games and small tools.

![Prayer, music, focus and tools](docs/pages.png)

## Install

1. Download [`Gezira-Setup.exe`](https://github.com/Gamgom29/gezira/releases/download/windows-v0.1.0/Gezira-Setup.exe).
2. Open it. It installs and opens the island by itself, in a few seconds. There is nothing to choose, and it does not ask for an administrator.
3. Look at the top middle of the screen and rest the pointer on the island.

**If Windows stops it:** the app is not signed with a paid certificate, so Windows does not know it yet.

- The browser says the file is not commonly downloaded: open the menu beside it and choose **Keep**.
- A blue window says **Windows protected your PC**: press **More info**, then **Run anyway**.
- With Smart App Control on, Windows 11 refuses unsigned apps and offers no way around it. Then the app cannot be used on that computer.

If you would rather not run an unsigned app, [build it yourself](#build-it-yourself).

**To start it with Windows:** the last switch in **Settings → عام**.

**To update:** download the new installer and open it. Your tasks and settings stay.

**To remove it:** Windows **Settings → Apps → Installed apps → Gezira → Uninstall**. It asks whether to delete your tasks and settings too.

Prefer not to install? Get `Gezira-Windows.zip` from [the same page](https://github.com/Gamgom29/gezira/releases/tag/windows-v0.1.0), unzip it all, and open `Gezira.exe` in the folder.

It needs 64-bit Windows 11, or Windows 10 version 2004 or later. YouTube also needs WebView2, which Windows 11 already has.

## Use

- Rest the pointer on the island to open it, and move away to close it. The pin keeps it open.
- Drop a file on it to keep it in the shelf. Press an hour on the horizon to put a task there.
- **Ctrl + Alt + G** opens today with the cursor in the task field. Esc closes. The shortcut can be changed in the settings.
- The icon beside the clock opens the island, the settings, or quits.
- While a window is under it, such as a browser, it draws back to a thin line, so tabs stay free and clicks reach them. Rest the pointer at the very top edge for a moment to open it. **Settings → عام** turns this off.

![Closed: the next prayer, music, an alert, and drawn back over a window](docs/closed.png)

## Your calendar and your AI

Both are in **Settings → الربط**.

- **Calendar:** paste an iCal link. In Google Calendar it is the "Secret address in iCal format" in the settings of a calendar. Anyone who has this link can read your events, so treat it as a password.
- **AI:** Claude Code, Claude Desktop and other apps can use the island through [MCP](https://modelcontextprotocol.io). It is off until you turn it on, and it cannot delete anything.

## What differs from the Mac

| Mac | Windows |
| --- | --- |
| Calendars from the Calendar app | Calendars by iCal (`.ics`) link: Google, Outlook, iCloud |
| Apple Reminders | Not available |
| Next songs | The list of players that are open |
| AirDrop | Windows sharing, and an alert when a download arrives |
| Blurred glass look | Translucent dark look |

## Your data

There is no account and no tracking.

- Tasks, habits and settings are in `%APPDATA%\Gezira`, on this computer only. Calendar links are encrypted there for your Windows user. YouTube keeps its cookies in `%LOCALAPPDATA%\Gezira`.
- What you copy stays in memory until you quit.
- The app goes online for radio, YouTube, your calendar links and lyrics. For lyrics it sends the name of the song and the artist to [lrclib.net](https://lrclib.net). Prayer times are calculated on your computer.
- With the AI connection on, what the AI app reads (prayer times, tasks, and when you are busy, without titles) goes to the company behind it.

## Good to know

- The interface is in Egyptian Arabic only.
- It shows on the main display only.
- This is the first version, tested on one Windows 11 laptop at 100% and 125% scaling. The camera, sharing, more than one display and Windows 10 have not been tried yet.

## Build it yourself

Install the .NET 10 SDK once:

```powershell
winget install Microsoft.DotNet.SDK.10
```

Then, from the folder of this repository:

```powershell
powershell -ExecutionPolicy Bypass -File windows\build.ps1
```

It makes `windows\build\Gezira\Gezira.exe`; keep the files of the folder together. With `-Release` at the end it makes the installer and the zip instead.

## Development

- `src/Gezira.Core`: prayer times, sky, records and the AI connection, without any interface. Verses and adhkar are read from the Mac source, so there is one copy.
- `src/Gezira`: the app. `IslandWindow.cs` is the window and when it opens, `AppModel.cs` the state, `Scene.cs` the sky, `Pages/` the pages and `Services/` what talks to Windows and the internet.
- The window does not use WPF's `AllowsTransparency`, which copies every frame back from the graphics card and made the motion slow. See `Native.MakeClear`.
- `src/Gezira.Setup`: the installer and the uninstaller. They use .NET Framework 4.8, which is part of Windows, so they need nothing themselves.
- `tests/Gezira.Core.Tests`: `dotnet test windows\tests\Gezira.Core.Tests`
- To publish a release, set the version in the two project files, write `windows/release-notes.md`, and push a tag such as `windows-v0.1.0`. GitHub tests, builds and publishes it.
- Set `GEZIRA_SNAPSHOT` to a folder and start the app to get a picture of every page with sample data. `GEZIRA_ONLY=home,prayer` limits it to some.
- Set `GEZIRA_NAME` to another name to try the app or the installer apart from the real one and its data.
- Set `GEZIRA_BENCH` to a file and start the app to measure how smoothly the island opens, turns its pages and closes.

## Licence

[The same as the whole project](../README.md#licence).
