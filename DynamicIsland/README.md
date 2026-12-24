# Dynamic Island for Windows

A native (C# / WPF, .NET 10) Dynamic Island that lives at the top of your screen.
Built from a study of WinFloat, the "Notch for Windows" site (a Windows take on
boring.notch), and the open-source islands on GitHub (boring.notch, Fuwni/dynamic-island-windows,
NotchPeninsula, WindowslandOverlay).

## Use it

| Action | How |
| --- | --- |
| Open | Hover the island, click it, press **Ctrl+Alt+I**, or left-click the tray icon |
| Close | Move the pointer away (or Ctrl+Alt+I again) |
| Search | **Ctrl+Alt+F**, or the tray menu (see [Quick search](#quick-search)) |
| Pick a tab | After **Ctrl+Alt+I**, press **Ctrl+Alt+1** to **9**, or **0** for the tenth. These keys are only taken while the island is open, so other apps keep them |
| Share or convert a shelved file | Right-click it, or the … button on it |
| Send files to or from your phone | The phone button on the shelf, then scan the code (see [Your phone](#files-to-and-from-your-phone)) |
| Shelve a file | Drag it onto the island; drag it back out to use it, double-click to open |
| Change the volume | Mouse wheel over the island (or brightness, or songs: your choice) |
| Play or pause | Middle-click the island |
| Settings | Right-click the island, the gear in it, or the tray menu |
| Quit | Tray menu, or Settings > About |

The shortcut, the wheel and both clicks can be changed in **Settings > Keys and mouse**, and about 30 actions can get a
shortcut of their own.

## What's on the island

**Compact (always visible)**
- Idle notch (MacBook style with concave "ears") or a floating iPhone-style pill (Settings).
- Music: cover art on the left and live audio bars on the right, tinted with the cover's colour.
  The bars are a real spectrum from WASAPI loopback capture, which only runs while they're on screen.
- Track change: the island widens for 3 s with title and artist.
- Timers: a ring for each one (up to three, then "+1"), with the name and time of the next to end. The stopwatch has
  its own ring.
- Volume and brightness HUD: the island widens with a live bar when you change either one.
- Charger connected: a "Charging" sneak peek with battery level.
- Alerts: which timer is done (with repeat), alarm, low battery at 20 / 10 / 5 %.
- Focus session: the same ring, orange while you work and green on a break.
- Downloads: a turning ring with the file name and size while it runs, then buttons to keep it on the shelf or show it in its folder.
- A Bluetooth device connecting or disconnecting.
- The keyboard's language when you switch it, Caps Lock, and the internet going away (for 5 seconds or more) or coming back.
- Windows notifications: the app's icon, who it is from and what it says. Click to open the app (see below).
- The current lyric (off by default, because it makes the island wider).
- Claude Code asking for permission, with **Allow once** and **Deny** (off until you switch it on, see below).
- Claude Code asking you to choose something, with its choices to click (also off until you switch it on). Codex can ask for
  permission here too.
- The next prayer, a while before it and when it begins (once you choose a city).
- A meeting about to start, with a button that joins the call.
- A to-do you asked to be reminded of, with **Done** and **In 10 min**.
- A second bubble beside the island: a timer next to your music, a running agent, a download, or an orange or green sign
  while an app uses your microphone or camera, with the app's name. A download's ring says that it is running, not how far it
  is, because the unfinished file does not tell its full size. It closes into a tick when the file is there. Click it for the folder.
  Right-click the bubble to trade places: your music comes to the front and the coding agent goes to the bubble, or the other
  way round. It stays so until what you put in front has been over for two minutes. An agent that needs you still comes to the front.
  Pointing at a bubble you can swap does not open the island; a click does. Over a window the closed island lets clicks through,
  so there choose what is **In front** in Settings > Closed island, or give the swap a shortcut in Settings > Keys and mouse.
- If you like, a clock, the battery, the next prayer or what's next (a meeting or a reminder) while nothing is going on.
- Coding agent at work: a spinning spark, the project, what it's doing and a timer. When it needs
  your permission or an answer, an orange dot and "Needs you". When a task of 4 s or longer
  finishes, a green check and the total time.

**Expanded tabs**
1. **Now playing**: large art, a soft glow over the page in the colours of the cover, title, artist, **live synced lyrics** (LRCLIB),
   a seekable progress bar, previous / play / next, plus a calendar strip and clock.
   The pencil at the top swaps the calendar for a big clock, the weather, your deadlines or the next prayer.
   Works with any app that publishes to Windows media controls: Spotify, browsers/YouTube, Apple Music, VLC and more.
2. **Shelf + clipboard**: the file drop zone with drag-out. A file can be opened, sent with Windows Share, or
   converted: pictures to PNG, JPG or a small JPG; sound to MP3, M4A or WAV; video to MP4 or MP3. The result is
   saved next to the original, which is never changed. Clipboard history has search and filters for text, links,
   images and files. Click an entry to copy it again.
3. **Notes**: a notepad that saves by itself, and a to-do list with reminders (see below). **Teleprompter** rolls the note by under the camera; it
   can be left out of screen sharing.
4. **Timer / Focus / Stopwatch / Alarm**: up to six timers at once (see below), presets and ± adjust. Focus runs Pomodoro rounds with a long break
   after the fourth, and counts what you finished today.
5. **Sound**: master volume, laptop brightness and a per-app volume mixer with mute. Click the device name to send the
   sound to other speakers or headphones.
6. **Widgets**: weather with the next five days (Open-Meteo, for where you are to about 1 km, or a city you type),
   processor, memory and network use, and a camera mirror that can fill the whole island. You can add your next
   meetings, your Claude Code tokens for the week (counted from its logs on this PC) the prayer times and the battery. The page widens to
   fit any four of them; with more, the edge fades and the mouse wheel or the arrows scroll.
   The pencil at the top lets you drag them into place, add others and take them off, right on the page.
7. **Controls**: up to twelve tiles out of twenty, in your order. Wi-Fi, Bluetooth, microphone, dark mode, live
   captions, screenshot, keep awake, sound, switch output, mirror, teleprompter, translate what you copied, focus and more.
   **Copy text** reads text out of anything on screen, Arabic included. **Pick a colour** copies a colour as hex.
   Airplane mode, energy saver and night light open their settings page, because Windows does not let other apps switch
   them. Below them, your own shortcuts to apps, files, folders and links.
8. **Coding agents**: every running Claude Code or Codex session with its project, the current step
   ("Editing MainWindow.cs", "Running tests"), elapsed time, and the prompt you gave it. Sessions
   that need you sit at the top in orange.
9. **Translate**: type or paste text and read it in another language. The source language is
   detected automatically, and Arabic, Hebrew, Persian and Urdu display right to left. The default
   target is your second keyboard language. If you type in the target language, it translates into
   English instead. Uses MyMemory (free, about 5,000 characters a day, 480 per request); only the
   text you type is sent.
10. **Notifications**: what is in Windows' own list, newest first. Click one to open its app. Point at one to copy its
   code, stop hearing from that app, or remove it.

**Settings** (the gear) has eleven pages:

| Page | What you can change |
| --- | --- |
| General | Start with Windows, how it opens and closes, staying out of the way, screen sharing, quick search, which display |
| Look | Black, Suit (red and navy fabric with a raised web; messages hang on a thread) or Ink (living black liquid that drips, holds the cover and holds on to the pointer when it leaves: the island closes when the last rope breaks), notch or floating pill, three sizes, what an empty island shows, movement, colour, the glow on the music page |
| Closed island | Every notice on its own switch, the second bubble and what is in front of it, the to-do reminders' chime and how long "later" is, a reminder to rest your eyes |
| Notifications | Whether Windows' own pop-ups stay away, what a notice shows and for how long, when to keep quiet, and which apps |
| Tabs, Widgets, Controls | What to show, dragged into your order. Also what sits beside the music |
| Keys and mouse | Wheel, middle and right click, and your own shortcuts |
| Calendar | Your private calendar link and how early to be told about a meeting, your Moodle link and when to be reminded |
| Prayer times | Your city, how they are calculated, when to be told, and minutes to match your mosque |
| About | What leaves the PC and what stays |

### Several timers

Tap a length to add a timer, or type one with a name. Up to six run at once. A single timer has the big clock; two or
more get a tile each, where the ring pauses it and the cross removes it.

The − and + beside the big clock change the bright part of it. Click the seconds and they go in steps of 5 seconds;
click the minutes to go back to whole minutes.

| You type | You get |
| --- | --- |
| Tea 5 min | Tea, 5:00 |
| Laundry 1h 20m | Laundry, 1:20:00 |
| Eggs 4:30 | Eggs, 4:30 |
| Plank 45 sec | Plank, 0:45 |
| 90 | 90 minutes, without a name |
| الشاي 5 دقائق | الشاي, 5:00 |

- A name without a length takes the length on the big clock. While timers are running there is no big clock, so it asks.
- Timers that end together share one notice. While an alarm is ringing, they wait until you stop it.
- The "Start or pause your timers" action pauses or starts all of them.

### To-do reminders

Type the time with the to-do and the island shows what it understood before you add it; the cross beside it keeps the
words as they are. Or click the bell on a to-do to pick a day and time, once, daily, on weekdays or weekly.

| You type | You get |
| --- | --- |
| Call Sam tomorrow at 5 | Call Sam, tomorrow 17:00 |
| Check the oven in 20 min | Check the oven, in 20 minutes |
| Water the plants every Friday | Water the plants, Fridays 9:00 |
| Exam on May 24th at 10am | Exam, 24 May 10:00 |
| اتصل بأحمد بكرا الساعة 5 | اتصل بأحمد, tomorrow 17:00 |

- A day without a time means 9:00. An hour without am or pm is the next time today's clock says it, never
  before 7 in the morning. On another day, 1 to 6 are in the afternoon and 7 to 11 in the morning.
- Weekdays are Sunday to Thursday or Monday to Friday, going by this PC's time zone.
- The notice waits for you while you are away from the PC, typing in the island or reading from the teleprompter. If you
  leave it unanswered for 45 seconds at the PC, an orange bell stays beside the island until you open the list.
- Reminders are saved at once. Ones that came up while the island was closed or the PC asleep are told when you are back,
  several of them in one notice. They need the island running, and they don't reach your phone.

### Quick search

Press **Ctrl+Alt+F** anywhere, type a few letters, and press Enter. It finds:

- **Apps**, as in Start. Initials work too: `vsc` finds Visual Studio Code.
- **Windows settings** pages, also by other words for them: `wallpaper` finds Background.
- **Files and folders** by name, in Desktop, Downloads, Documents, Pictures, Music, Videos and OneDrive. Ones you changed
  lately come first. It doesn't look inside files, in hidden folders, or in `node_modules`, `bin`, `obj` and the like.
- **What you copied** since the island started. Enter copies it again.
- **What the island can do**: its pages, timers, dark mode, the colour picker and so on.
- **Sums**: `12*4.5`, `15% of 80`, `(3+4)^2`. Enter copies the answer.
- **The web**: an address opens, and the last line searches Google.

Up, Down and Tab move, Esc closes. Accents and Arabic letter forms don't matter: `cafe` finds Café, `احمد` finds أحمد.
Before you type, it offers what you open most from here.

Nothing you type leaves the PC unless you pick the web line. The list of file names is read when you open search, kept in
memory only, and dropped three minutes after you close it. The island reads the folders itself because Windows' own index
only answers while the Windows Search service runs. It does remember how often you opened an app, a settings page or an
island action from search, never a file or what you typed.

The shortcut and the switches for files, copied things and the web are in Settings > General.

### Windows notifications

- They must be on in Windows Settings > System > Notifications. While they are off there, no app's messages exist.
- Windows shows its own pop-up too. **Only on the island** in Settings > Notifications keeps it away: it turns on Windows'
  Do not disturb while the island runs, and puts it back as it was when the island quits. If you turn it off in Windows, the
  island takes that as your answer. It uses the strict level, "alarms only", because the usual one still lets calls, priority
  apps and the Snipping Tool through. So a call shows on the island like any message, and a click opens the app to answer it.
  Alarms still pop up. Windows' notification sounds are quiet.
- A one-time code in a message gets a **Copy** button. The code is kept out of the clipboard history.
- Missed ones leave a small bubble until you open the list or read them in the app.
- The text is hidden while an app uses your camera or microphone, and they wait while a focus round runs. Both can be
  switched off. You can also show only who it is from, or only the app.
- Clicking opens the app, not the exact chat, and you can't reply from the island: Windows lets other apps read
  notifications, not answer them.
- Nothing a notification says is saved. Only the names of the apps are, for their switches in Settings.
- Windows doesn't tell apps like this one when a notification comes in, so the island watches for a change to the file
  Windows keeps them in and then asks Windows for the list. It never opens that file.

### Files to and from your phone

Press the phone button on the shelf and scan the code with your phone's camera. A page opens on the phone: save what is on
the shelf, or choose photos and files to send. They land in Downloads and on the shelf. Nothing has to be installed on the
phone, and both must be on the same Wi-Fi. One file alone: right-click it, **To phone**.

- **The first time, Windows asks whether the island may be reached from the network. Choose Allow.** It asks for an
  administrator. After Cancel, Windows blocks it without a word; the island then says so and opens the right settings page.
- The island listens only while the link is open. **Done** ends it at once. It also ends by itself after five minutes without
  a phone, ten quiet minutes, or two hours.
- Only the first phone that scans the code is served. For another one, or another browser, press **New code**.
- Files go straight over your Wi-Fi, not through a server. A page inside a home network can't have the usual https lock, so
  the island encrypts by itself (ChaCha20-Poly1305). The key is in the code, after the #, a part that browsers never send.
  Someone who listens in on the Wi-Fi sees neither names nor contents. Someone who can also change traffic on your Wi-Fi
  could replace the page itself, so don't use it on a network you don't trust.
- A file that arrives is marked as downloaded, so Windows warns before it runs a program. Names can't point outside
  Downloads, and hidden characters are taken out of them.
- The phone's browser holds a file in memory until it is complete, so very large videos may not work. Folders aren't sent.
- It needs Windows 11.

### Prayer times

Choose your city in Settings > Prayer times. The next prayer and today's five are then a widget, a short notice comes up
before each one and when it begins, and the closed island can count down to the next.

- The times are worked out on this PC from the position of the sun, without internet. Only a city name you type is looked
  up, with Open-Meteo. **Use my location** asks Windows instead.
- The method follows the country of your city, such as the Ministry of Awqaf for Jordan. You can pick another one of
  sixteen, and the Hanafi time for Asr.
- Compared with the published times of AlAdhan for 15 cities on 5 days, 99% agree within a minute and all within three.
  Your mosque may still differ by a few minutes: set the difference for each prayer on the same page.
- A notice never covers an alarm or a question. If the PC slept through the moment, there is no late notice.

### University deadlines

Paste your Moodle calendar link in Settings > Calendar. What you have to hand in is then a widget, with the course and the
day, and a notice comes up a day before and again three hours before. Both times can be changed or switched off.

- The link is made on Moodle's website: Calendar, Import or export calendars, Export calendar. Choose All events and Recent
  and next 60 days, because Moodle asks for both, then press **Get calendar URL**. With a shorter time in the link the island
  still asks for 60 days.
- Something due "Friday 0:00" is shown as Thursday 23:59, because that is what it means.
- Moodle's link doesn't say what you have handed in. Tick it in the widget, in the notice or in Settings. A slip can be
  taken back for a few seconds in the widget, and any time in Settings.
- Quizzes that open are left out, quizzes that close are in. If you got more time than the others, your own date counts.
- The notice waits until you are at the PC. A missed deadline stays in the widget for a day.
- Click one to open that day in Moodle's own calendar. Only Moodle's address and the day are in that link, not the secret.
- Moodle is asked every half hour. Without internet the last list stays. After you change your Moodle password the link stops
  working: the island says so, and a new one keeps your ticks.

### Connect a calendar

Paste the private iCal link of a Google, Outlook or iCloud calendar in Settings > Calendar; the page says where to find
it. The island only reads it, every ten minutes. The link is stored encrypted for your Windows account.

## Connecting coding agents

**Claude Code:** open the island's Coding agents tab and press **Connect** under Claude Code (later it is behind **Connections**), or run
`DynamicIsland.exe --connect-claude`. This adds `http` hooks to `~/.claude/settings.json` for
SessionStart, UserPromptSubmit, PreToolUse, PostToolUse, Notification, Stop and SessionEnd. It
keeps everything else in the file (comments are dropped) and saves a backup first to
`settings.json.dynamicisland.bak`. The hooks have a 2 s timeout, and the island replies in a few
milliseconds. If the island isn't running, Claude Code treats the failed hook as a non-blocking
error and carries on. **Disconnect** (or `--disconnect-claude`) removes only the island's entries.
New sessions pick the hooks up; sessions that were already running don't.

### Answer Claude's questions from the island

**Answer its questions here** adds a `PermissionRequest` hook for `AskUserQuestion` only. When Claude Code asks you to
choose, the island shows the question with its choices. Click one, tick several where Claude allows it, or type your own.

- The island sends back the question with your answer added, the way Claude Code's documentation asks for it.
- **Answer in Claude** leaves it to Claude's own window. So does doing nothing for 50 seconds; moving the pointer over it
  or typing keeps it there longer, up to 170 seconds.
- In the Claude desktop app its own question stays open too, and whichever you answer first counts.

### Allow or deny from the island

In the Coding agents tab, **Allow or deny here** adds one more hook (`PermissionRequest`). When Claude Code asks for
permission, the island shows the whole command or file change with **Deny**, **Allow once** and **Answer in Claude**.

- It only ever allows that one request. It never adds a lasting rule.
- The buttons wake up after 0.7 s, so a click you were already making does not count.
- Invisible characters, such as ones that reverse text, are spelled out. A request too long to show in full
  cannot be allowed from the island.
- In the Claude desktop app its own question stays open too, and whichever you answer first counts. In a terminal,
  Claude Code may wait for the island first. Press **Answer in Claude**, or it lets go by itself after 50 seconds.
- If the island is closed, or a full-screen app is showing, Claude Code asks by itself as usual.

**Codex:** press **Connect** under Codex. This adds hooks to `~/.codex/hooks.json` (your own are kept, with a backup in
`hooks.json.dynamicisland.bak`). Codex runs new hooks only after you trust them: type `/hooks` in Codex and review them
once, and again after switching **Allow or deny here** on. They pass Codex's events to the island with the `curl.exe`
that comes with Windows. Codex has no hook for its multiple-choice questions, so those stay in Codex.

**Any other tool** (Cursor, Gemini CLI, your own scripts) can POST JSON to
`http://127.0.0.1:47823/agent/<name>`:

```json
{ "session": "id", "project": "C:\\code\\my-app", "state": "working", "activity": "Running tests" }
```

`state` is `working`, `waiting`, `done` or `end`. The server listens on loopback only and ignores requests from web pages.

## Browser tabs under the island

Apps draw their own tabs, so no other program can move them around the island. There are two ways
to keep the island out of the way, both in Settings:

- **Over your windows** (Settings > General) decides what the closed island does when a window is under it:
  - **Thin line** (the default): it shrinks to a line 6 px high at the very top, so browser tabs stay in view. The line
    fills with the song's or timer's progress, turns orange for a coding agent, and has a small coloured dot beside it
    for a missed message, the camera or a second activity. It grows for anything new, and when you drag something to it.
  - **See-through**: it keeps its size, and fades while the pointer is over it.
  - **Stay**: it keeps its size and stays solid.

  With the first two, clicks go to the window underneath. To open the island, rest the pointer on the line (or on the top
  edge of the screen, above the island) for a moment, or press Ctrl+Alt+I. On the desktop it always has its full size.
- **Keep windows below the island** (off by default): reserves a strip at the top of the screen,
  the way the taskbar does at the bottom, so maximized windows start below the island. Every
  maximized window loses about 33 px of height (48 px with the floating style). The space is given
  back when you turn it off or quit.

## Motion

The shape morphs with interruptible damped springs, using Apple's response / damping-ratio parameters:
a slight bounce when growing (0.46 s, ζ 0.74) and no overshoot when shrinking (0.42 s, ζ 0.92).
Hovering in and out mid-animation retargets from the current value and velocity, so there's no jump.
Content blurs, scales and fades in from the top centre. Windows' "Show animations" off switches to
quick, non-bouncy cross-fades.

## Build / run

```powershell
dotnet publish -c Release -o ..\publish
..\publish\DynamicIsland.exe
```

Publishing precompiles the app (ReadyToRun), so it starts faster and uses less memory than a plain
`dotnet build`. It needs the .NET 10 Desktop Runtime. The [installer](../README.md#make-the-installer) brings its own.

Starting it a second time opens the island that is already running. `DynamicIsland.exe --disconnect-all` takes its hooks out
of Claude Code's and Codex' settings.

## Memory

About 55 MB private memory right after starting and about 85 MB in use, down from 216 MB in the first version:

| Change | Effect |
| --- | --- |
| Software rendering instead of Direct3D | −140 MB. Creating a GPU device loads ~140 MB of graphics-driver memory; the island is small enough that the CPU draws it just as smoothly. Set `"GpuRendering": true` in `%APPDATA%\DynamicIsland\settings.json` to turn the GPU back on. |
| No WinForms / System.Drawing | Native tray icon and power APIs instead of loading two UI frameworks |
| Window shrinks to 880×126 when compact | Each bar frame repaints ~2.5× fewer pixels |
| Bars and audio capture stop while hidden for full-screen apps | No work nobody can see |
| ReadyToRun, no concurrent GC, no tiered PGO | Less JIT memory, fewer background threads |

Troubleshooting: errors go to `%APPDATA%\DynamicIsland\error.log`. Set `DI_TRACE=1` before
launching to log events to `trace.log`.

## Notes

- Exclusive-fullscreen games can't be overlaid, so the island hides in full-screen apps by default.
  Ctrl+Alt+I still peeks it.
- Brightness control only works on panels that expose WMI brightness (most laptops; not external monitors).
- Weather and the mirror use Windows location and camera, which must be allowed for desktop apps in
  Settings > Privacy & security.
- Clipboard history stays in memory and is gone when you quit. Copies that password managers mark as
  private are skipped.
- Timers, focus and the stopwatch run independently. Timers and a set alarm are remembered when you quit
  or restart, but they can only ring while the island is running. If their time passed more than ten minutes
  before the next start, you get a quiet note instead of a ring. Focus and the stopwatch start over.
- The island shows on one display at a time. With more than one, choose it in Settings > General.
- Repeating events are worked out for daily, weekly, monthly and yearly rules, including days off and moved days.
- "Keep awake" lasts until you switch it off or quit.
- Copy text uses the languages that have text recognition installed in Windows.
- A coding agent at work redraws its small icon ten times a second, which costs about 1 % of one processor core.
- Notes, to-dos and shortcuts are in `%APPDATA%\DynamicIsland\settings.json`, on your PC only. If that file is ever
  damaged, a copy is kept as `settings.json.broken`.
- Downloads are noticed by file name in your Downloads folder (Chrome, Edge, Firefox, Opera). No file is opened.
- Conversion uses the codecs in Windows. HEIC, AVIF and some MKV files need an extra codec from the Microsoft Store.
- The native Windows volume flyout still appears alongside the island's HUD.
- The island never takes keyboard focus, except while you type in one of its text boxes. Click the box
  (or open the island with Ctrl+Alt+I while Translate or Notes is the current tab); Esc or clicking
  elsewhere gives focus back.
