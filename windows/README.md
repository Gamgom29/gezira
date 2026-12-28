# Gezira for Windows

**[اقرأها بالعربي](README.ar.md)** · [The Mac version](../README.md)

The same island for Windows 10 (2004 or later) and Windows 11, written in C# and WPF. It sits at the top middle of the main display. Rest the pointer on it and it opens.

![Today on Windows](docs/home.png)

Everything has its place in it: today with tasks and habits, prayer times, Ramadan, verses and adhkar, calendar, music with lyrics, Quran radio, YouTube, focus, files and clipboard, camera, games and small tools.

![Prayer, music, focus and tools](docs/pages.png)

## Build it

There is no download yet. Install the .NET 10 SDK once:

```powershell
winget install Microsoft.DotNet.SDK.10
```

Then, from the folder of this repository:

```powershell
powershell -ExecutionPolicy Bypass -File windows\build.ps1
```

It makes the folder `windows\build\Gezira`. Open `Gezira.exe` in it; keep the files together. It runs without .NET. It is not signed, so Windows may warn before opening a copy that came from another computer.

The first start takes some seconds longer, while Windows checks the new files. YouTube needs the WebView2 runtime, which Windows 11 already has.

To start it with Windows, turn on the last switch in **Settings → عام**.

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

To remove the app, turn off starting with Windows, quit, and delete its folder and the two above.

## Good to know

- The interface is in Egyptian Arabic only.
- It shows on the main display only.
- This is the first version, tested on one Windows 11 laptop at 100% and 125% scaling. The camera, sharing, more than one display and Windows 10 have not been tried yet.

## Development

- `src/Gezira.Core`: prayer times, sky, records and the AI connection, without any interface. Verses and adhkar are read from the Mac source, so there is one copy.
- `src/Gezira`: the app. `IslandWindow.cs` is the window and when it opens, `AppModel.cs` the state, `Scene.cs` the sky, `Pages/` the pages and `Services/` what talks to Windows and the internet.
- The window does not use WPF's `AllowsTransparency`, which copies every frame back from the graphics card and made the motion slow. See `Native.MakeClear`.
- `tests/Gezira.Core.Tests`: `dotnet test windows\tests\Gezira.Core.Tests`
- Set `GEZIRA_SNAPSHOT` to a folder and start the app to get a picture of every page with sample data. `GEZIRA_ONLY=home,prayer` limits it to some.
- Set `GEZIRA_BENCH` to a file and start the app to measure how smoothly the island opens, turns its pages and closes.

## Licence

[The same as the whole project](../README.md#licence).
