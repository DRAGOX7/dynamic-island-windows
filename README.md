# Dynamic Island for Windows

A Dynamic Island at the top of the Windows screen, and the website that shows it.

| Folder | What it is |
| --- | --- |
| [DynamicIsland](DynamicIsland) | The app: C#, WPF, .NET 10. Its [README](DynamicIsland/README.md) has every feature, how to build it and how it works |
| [website](website) | The site: plain HTML, CSS and JavaScript, nothing to build |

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
