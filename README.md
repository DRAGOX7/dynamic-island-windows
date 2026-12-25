<p align="center">
  <img src="docs/logo.svg" width="88" height="88" alt="The Skerry logo: a black island at the top of a white screen, above a small rock">
</p>

<h1 align="center">Skerry</h1>

<p align="center">
  A Dynamic Island for Windows. Music, timers, files, coding agents and your PC's notices,<br>
  in one small shape at the top of the screen.
</p>

<p align="center">
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0b0b0b?style=flat-square">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-0b0b0b?style=flat-square">
  <img alt="Version 1.15.0" src="https://img.shields.io/badge/version-1.15.0-0b0b0b?style=flat-square">
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-0b0b0b?style=flat-square"></a>
  <img alt="No account, no tracking" src="https://img.shields.io/badge/account-none-0b0b0b?style=flat-square">
</p>

<p align="center">
  <img src="website/img/music.webp" width="820" alt="The open island playing a song called Low tide, with the cover, a lyric line, the controls, a calendar and the clock">
</p>

> A skerry is a small rocky island. The app installs as **Dynamic Island**: that's the name you'll see in Windows' list of apps.

## Contents

- [What it does](#what-it-does)
- [Thirteen looks](#thirteen-looks)
- [Install](#install)
- [Use it](#use-it)
- [Privacy](#privacy)
- [Build from source](#build-from-source)
- [Project layout](#project-layout)
- [Contributing](#contributing)
- [Acknowledgements](#acknowledgements)
- [License](#license)

## What it does

| | |
| --- | --- |
| **Music** | Cover, controls and live lyrics for whatever plays in Windows. A small visualizer moves to the beat, and lyrics can run on the closed island. |
| **Coding agents** | Claude Code and Codex sessions show what they're doing. Answer their questions, and allow or deny a step, from the island. |
| **Timers** | A timer, focus rounds, a stopwatch and alarms. Several at once; type one, like "Tea 5 min". |
| **Files** | Drag files onto the island to keep them for later, convert them, or send them to your phone over your own Wi‑Fi. |
| **Copies and installs** | Long file copies and installs show their progress and time left. |
| **Your PC** | Volume and brightness, the charger, a low battery alert, Bluetooth devices with their battery, keyboard language, Caps Lock, the internet dropping, and which app uses the camera or microphone. |
| **Widgets** | Weather, This PC, a camera mirror, Up next, university deadlines from Moodle, prayer times, Claude Code use and battery. |
| **Tools** | Quick search for apps, files and things you copied; translation; copy text from the screen; pick a colour; a teleprompter; to-dos with reminders. |
| **Gets out of the way** | Hides in full screen, fades over windows if you like, and stays out of screen sharing and screenshots. |

<p align="center">
  <img src="website/img/agents.png" width="49%" alt="Two coding agent sessions on the island, each with what it's doing and how long it has run">
  <img src="website/img/timers.png" width="49%" alt="Four timers running at once: tea, pasta, laundry and bread">
</p>
<p align="center">
  <img src="website/img/widgets.png" width="49%" alt="Widgets for the weather, university deadlines and a camera mirror">
  <img src="website/img/controls.png" width="49%" alt="Quick controls for Wi‑Fi, Bluetooth, the microphone, dark mode and more">
</p>

Every feature, with the details, is in the [app's README](DynamicIsland/README.md).

## Thirteen looks

Plain black, or something to wear. Pick one in **Settings > Look**, then a colour, or let the colour follow the album cover.

| | |
| --- | --- |
| **Black**<br><img src="website/img/looks/black.webp" alt="The Black look"> | **Glass**: frosted glass made from your desktop picture<br><img src="website/img/looks/glass.webp" alt="The Glass look"> |
| **Ink**: living ink that drips and reaches for your pointer<br><img src="website/img/looks/ink.webp" alt="The Ink look"> | **Sketch**: drawn in pencil; the strokes fan out on the beat<br><img src="website/img/looks/sketch.webp" alt="The Sketch look"> |
| **Spark**: a black suit with a red web and sparks on the beat<br><img src="website/img/looks/spark.webp" alt="The Spark look"> | **Suit**: red and navy fabric with a raised web<br><img src="website/img/looks/suit.webp" alt="The Suit look"> |
| **Colony**: dark armour; a thrown blade brings each message<br><img src="website/img/looks/colony.webp" alt="The Colony look"> | **Pixel**: a pixel city that follows the time of day; its windows light up with the music<br><img src="website/img/looks/pixel.webp" alt="The Pixel look"> |
| **Neon**: a sign of glass tubes on a brick wall; it flickers on when the island opens<br><img src="website/img/looks/neon.webp" alt="The Neon look"> | **Doodle**: ink on white paper, drawn again and again while music plays<br><img src="website/img/looks/doodle.webp" alt="The Doodle look"> |
| **Retro**: a cream window from an old desktop, with covers drawn in dots<br><img src="website/img/looks/retro.webp" alt="The Retro look"> | **Window**: a grey desktop window with a blue title bar and a level meter<br><img src="website/img/looks/window.webp" alt="The Window look"> |
| **Sticker**: pastel paper, with a cat that nods with the music<br><img src="website/img/looks/sticker.webp" alt="The Sticker look"> |  |

There's more to change: a notch or a floating pill, three sizes, seven clock faces, three visualizers, and which tabs and widgets you see, in what order.

## Install

Download **[DynamicIslandSetup-1.15.0.exe](https://github.com/DRAGOX7/dynamic-island-windows/releases/download/v1.15.0/DynamicIslandSetup-1.15.0.exe)** from the [latest release](https://github.com/DRAGOX7/dynamic-island-windows/releases/latest) and run it. You can also build one yourself (below).

- Windows 10 version 2004 or later, or Windows 11, 64‑bit. It brings its own .NET, so nothing else is needed.
- It installs for you alone, in `%LOCALAPPDATA%\Programs\Dynamic Island`, without asking for an administrator.
- A newer installer updates it and keeps your notes, to-dos and settings (`%APPDATA%\DynamicIsland`).
- Remove it in **Windows Settings > Apps**.
- The installer isn't signed, so Windows warns about an unknown publisher.

## Use it

| To | Do |
| --- | --- |
| Open | Hover the island, click it, or press **Ctrl+Alt+I** |
| Search | **Ctrl+Alt+F** |
| Keep a file | Drag it onto the island |
| Change the volume | Mouse wheel over the island |
| Play or pause | Middle-click the island |
| Settings | Right-click the island |

Every key, click and wheel action can be changed in **Settings > Keys and mouse**.

## Privacy

- No account, no sign-in, no analytics.
- Notes, to-dos and settings stay on your PC.
- Only a few features go online, each to one service, and only when you use them:

| Feature | Service | What it sends |
| --- | --- | --- |
| Weather, and finding a city by name | [Open-Meteo](https://open-meteo.com) | The place |
| Lyrics | [LRCLIB](https://lrclib.net) | The song's title, artist and length |
| Translation | [MyMemory](https://mymemory.translated.net) | The text you translate |
| Web search | Your browser | What you typed, when you choose to search the web |

Prayer times are worked out on your PC. Coding agents talk to the island only on your own PC (`127.0.0.1`). Moodle deadlines and calendars come straight from the links you add.

## Build from source

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/DRAGOX7/dynamic-island-windows.git
cd dynamic-island-windows
dotnet publish DynamicIsland -c Release -o publish
.\publish\DynamicIsland.exe
```

Make the installer (about 65 MB) in `dist\`:

```powershell
pwsh setup\build.ps1
```

The version comes from `DynamicIsland/DynamicIsland.csproj`. Errors go to `%APPDATA%\DynamicIsland\error.log`.

See the website on your PC:

```powershell
python -m http.server 4178 --directory website
```

Then open http://localhost:4178.

## Project layout

| Folder | What it is |
| --- | --- |
| [DynamicIsland](DynamicIsland) | The app: C#, WPF, .NET 10 |
| [setup](setup) | The installer and uninstaller: one C# file and a build script |
| [website](website) | The site: plain HTML, CSS and JavaScript, nothing to build |
| [docs](docs) | The logo |

## Contributing

Bug reports and ideas are welcome as issues. Please include:

- what you did, what you expected and what happened;
- your Windows version, display scaling and number of screens;
- `%APPDATA%\DynamicIsland\error.log`, if there is one. Look through it first: it can contain file and app names.

For a pull request, keep one change per request, and say how you checked it.

## Acknowledgements

- Ideas from [boring.notch](https://github.com/TheBoredTeam/boring.notch), NotchPeninsula, WindowslandOverlay, [Fuwni/dynamic-island-windows](https://github.com/Fuwni/dynamic-island-windows), WinFloat and "Notch for Windows".
- Lyrics from [LRCLIB](https://lrclib.net), weather from [Open-Meteo](https://open-meteo.com), translation from [MyMemory](https://mymemory.translated.net).
- App icons on the website from [selfh.st/icons](https://selfh.st/icons/).
- Not connected to Apple, Microsoft, Spotify or Anthropic. Their names and marks belong to them.

## License

[MIT](LICENSE). Use it, change it and share it, also in your own apps, as long as the copyright notice stays with the code.

The license covers this project's code, pictures and logo. Other names and marks shown here, such as app icons on the website, belong to their owners.
