# Dynamic Island for Windows

A Dynamic Island at the top of the Windows screen, and the website that shows it.

| Folder | What it is |
| --- | --- |
| [DynamicIsland](DynamicIsland) | The app: C#, WPF, .NET 10. Its [README](DynamicIsland/README.md) has every feature, how to build it and how it works |
| [setup](setup) | The installer and uninstaller: one C# file and a build script |
| [website](website) | The site: plain HTML, CSS and JavaScript, nothing to build |

## Make the installer

```powershell
pwsh setup\build.ps1
```

It writes `dist\DynamicIslandSetup-<version>.exe` (about 65 MB). The version comes from `DynamicIsland.csproj`: raise it
before you give a new one to somebody.

- It brings its own .NET, so the PC needs nothing else. Windows 10 version 2004 or later, 64-bit.
- It installs for one person, in `%LOCALAPPDATA%\Programs\Dynamic Island`, without asking for an administrator.
- Running a newer one updates. The running island is asked to quit, and the old version stays until the new one is
  complete on the disk. Notes, to-dos and settings are in `%APPDATA%\DynamicIsland` and are not touched.
- Remove it in Windows Settings > Apps. That also takes its connections out of Claude Code and Codex. Notes and settings
  stay, unless you say otherwise.
- It isn't signed, so on other PCs Windows warns about an unknown publisher. Removing that warning takes a paid certificate.
- `/quiet` installs without a window, with `/startup` or `/nostartup`. `Uninstall.exe /quiet` removes it, and `/data` with it
  also deletes the notes and settings.

## Build and run the app

Needs Windows 10 version 2004 or later and the .NET 10 SDK.

```powershell
dotnet publish DynamicIsland -c Release -o publish
.\publish\DynamicIsland.exe
```

## See the website

```powershell
python -m http.server 4178 --directory website
```

Then open http://localhost:4178.
