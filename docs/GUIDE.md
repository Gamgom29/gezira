# Guide to every screen

All pictures use sample data. Switches look grey in them because macOS greys out controls in a window that is not active.

## The closed notch

![Closed states](screenshots/closed.png)

From top to bottom: a song playing, the radio, a running timer, headphones and their battery, a prayer alert, a task that starts now, and the companion.

## Finding your way

The pages are the words on both sides of the notch. On the right: today, prayer, calendar, music and focus. On the left: files, camera, games and tools, then the battery, the pin and the settings gear.

## Today (يومي)

![Today](screenshots/home.png)

The next prayer and the clock are in the sky, and today's prayers are marked on the horizon. Tasks with a time sit under the line where they belong; click one when it is done, or right-click to delete it.

To add a task, type it in the field at the bottom right and press Enter. To give it a time, press an hour on the line, drag across a stretch of it, or use the small clock in the field.

The rings at the bottom left are your habits. The chart button beside them opens the week:

![The week](screenshots/week.png)

![The verse and the hadith of the day](screenshots/reading.png)
![The morning adhkar](screenshots/adhkar.png)

The line in the sky holds the verse of the day, and the hadith of the day from Asr on. In their time it offers the adhkar instead: after each prayer, in the morning until Dhuhr, and from Asr to Isha. Tap the words or the ring to count. **الحديث وشرحه** shows the hadith each one comes from. Finishing the morning's or evening's also ticks it on the prayer page, where **اقرا الأذكار** opens them at any time.

In Ramadan the big words count down to iftar, then to the end of suhoor, and the fasting hours are coloured on the line. Suhoor is announced 45 minutes before Fajr; both alerts follow the prayer time alert. For half an hour from Maghrib the line in the sky holds what is said when breaking the fast. **Settings → General** turns this off, and moves the start of the Hijri month by a day.

![Ramadan](screenshots/ramadan.png)

Choose what this page shows in **Settings → General**.

The colours follow the day. The island also comes in black, white and glass:

![White](screenshots/look-white.png)
![Glass](screenshots/look-glass.png)

## Reminders and AI

**Settings → الربط** connects the island to other apps.

![The connections page](screenshots/settings-connections.png)

**Reminders.** Turn them on, allow the access, and choose the lists. A reminder with a time stands on the line for half an hour, because reminders have no end; the others wait under it. Late ones show for a week. New tasks can go to one of your lists instead of the island. Reminders are deleted in their own app only, they are announced by the Mac and not by the island, and the history and charts count the island's own tasks.

**AI.** Turn it on, then:

- *Claude Code:* press **انسخ** and run the copied command in Terminal.
- *Claude Desktop:* press **اربط**, then quit Claude and open it again. Your other settings stay, and the old file is kept beside the new one.
- *Other apps:* press **انسخ** and put the copied settings in the app's MCP file. If the file already has `mcpServers`, add only the `gezira` part inside it.

| Tool | What it does |
|---|---|
| `get_day` | Prayer times, tasks, busy times without their titles, and the focus session of a day |
| `add_tasks` | Adds up to 30 tasks, with or without a time |
| `set_task_done` | Ticks a task, or clears it |
| `start_focus`, `stop_focus` | A focus session of 1 to 120 minutes |
| `show_alert` | One short line beside the notch |

Gezira has to be open. Keep it in Applications: the copied settings hold its place.

## Prayer

![Prayer](screenshots/prayer.png)

Each prayer has its tick under its own time, with its sunnah below it. Extra worship is in the row at the bottom. The dotted arc is the sun's path from sunrise to Maghrib.

At the call to prayer the horizon glows for a minute:

![The call to prayer](screenshots/adhan-open.png)

## Calendar

![Calendar](screenshots/calendar.png)

Press **اسمح بالوصول** to show events from the Mac's Calendar app. Pick a day to see its events and tasks, or add a task to it. Events with a Zoom, Meet, Teams, Webex or FaceTime link get a button to join. You are reminded 10 minutes before each event.

## Music, radio and YouTube

![Music](screenshots/music.png)
![Radio](screenshots/radio.png)
![YouTube](screenshots/youtube.png)

Music follows Apple Music or Spotify. The sun is where the song has got to; drag it to move through the song. On the radio it waits at the end of the line, because the radio is live. YouTube shows the newest videos of the channels you choose in settings, and can be resized from its bottom corners. Playing the radio pauses the music, and the other way round.

## Focus

![Pomodoro](screenshots/focus.png)
![Timer](screenshots/timer.png)

The line is an hour. Drag the sun to set the time, and it goes back as the time passes. The countdown stays beside the closed notch.

## Files and clipboard

![Files](screenshots/files.png)
![Clipboard](screenshots/clipboard.png)

Both are behind the word ملفات. Drag files to the notch to keep them, drag them out where you need them, or send them with AirDrop. The clipboard keeps what you copied until the app quits.

## Camera

![Camera](screenshots/camera.png)

A mirror that is on only while this tab is open. Photos go to `~/Pictures/Gezira` and to the file tray. The picture shows the tab before permission is given.

## Games

![Snake](screenshots/game-snake.png)
![2048](screenshots/game-2048.png)
![Memory](screenshots/game-memory.png)
![XO](screenshots/game-xo.png)

Snake and 2048 use the arrow keys or WASD after you click the board. 2048 can also be dragged. Snake pauses when the island closes.

## Monitor and tools

![Monitor](screenshots/monitor.png)
![Tools](screenshots/tools.png)

Both are behind the word أدوات. Tools: keep the Mac awake, start focusing, dark mode, mute the microphone, pick a colour, copy text from the screen, hide desktop icons, screenshot, screen recording, lock the screen, and a tasbeeh counter.

## Settings

| | |
|---|---|
| ![General](screenshots/settings-general.png) | ![Clock](screenshots/settings-clock.png) |
| ![Worship](screenshots/settings-worship.png) | ![Habits](screenshots/settings-habits.png) |
| ![History](screenshots/settings-history.png) | ![Companion](screenshots/settings-companion.png) |
| ![YouTube](screenshots/settings-youtube.png) | |
