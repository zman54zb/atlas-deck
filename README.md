# Atlas Deck

Turn the three digits on a GAMDIAS ATLAS M1 case into a timer, a network meter or a readout from your own script. Atlas Deck is an independent Windows tray app. Preview the digits without plugging in a case.

**1.1.1 RC1 · experimental** · Windows x64, targeting Windows 10 build 19041 or later. The maintainer tested the portable Windows build on one physical M1 and confirmed it displayed 42. Other readings and live services still need validation.

![Number mode showing 42.0 in a render of the Windows app](docs/preview.png)

### First run

1. [Download the Windows ZIP](https://github.com/zman54zb/atlas-deck/releases/download/v1.1.1-rc.1/AtlasDeck-1.1.1-rc.1-win-x64.zip). Extract the portable ZIP into a folder only you can edit. Leave the guide and licenses in place. The .NET runtime is included. The build is unsigned. Check its SHA-256 against the release manifest before opening it.
2. Exit older Atlas Deck instances. Open **AtlasDeck.exe**. A new profile starts at **Number → 42.0**. Select Countdown or Local clock to try another source.
3. For an M1 test, quit ZEUS CAST from the tray, select CPU or GPU on the case, then choose **Connect case**. The startup sequence sends 666, 444 and 222 before your value. Stop if the panel behaves unexpectedly.
4. The X hides the window. Right-click the tray icon and choose **Exit Atlas Deck** before restarting ZEUS CAST.

### Choose a source

- **Offline** — clocks, stopwatch, countdown, Pomodoro, fixed digits and digit sweep.
- **PC** — NVIDIA GPU readings, receive rate, volume, Spotify progress (local media build only) and Discord window badge where available.
- **Optional** — PresentMon for FPS, SimConnect for flight data, ping, Finnhub quotes, HenrikDev rank and OctoPrint or Moonraker progress. Enter your own settings in Setup. Auto can poll a configured printer.
- **File input** — open Setup → Profile folder, create value.txt containing just `25.7`, then choose File input. Update the file to change the display. Old values persist.

[Setup, troubleshooting and removal](Guide.txt) · [Privacy and reporting](SECURITY.md) · [Design and limits](docs/architecture.md)

The case retains its printed labels. A missing reading displays a dash in preview and 000 on hardware. A real zero looks identical. The heat alert is informational only.

### Build and contribute

Use Windows x64 and .NET SDK 10.0.405. From the repository root run

```powershell
dotnet restore AtlasDeck.csproj --locked-mode
dotnet run --project tests -c Release
dotnet publish AtlasDeck.csproj -c Release --no-restore
```

For Spotify on your own machine, use the optional Windows SDK build. Run **dotnet restore AtlasDeck.csproj -p:LocalMedia=true --locked-mode** and **dotnet publish AtlasDeck.csproj -c Release -p:LocalMedia=true --no-restore**. Keep that binary private. Restore the default configuration again before a portable build.

The portable folder is under bin/Release/net10.0-windows/win-x64/publish. See [contributing](CONTRIBUTING.md), [roadmap](docs/roadmap.md), [changes](CHANGELOG.md) and [licenses](NOTICE.md). Development and test preparation used AI assistance. Hardware reports are especially welcome.
