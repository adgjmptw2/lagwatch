# LagWatch

A lightweight Windows tray app that shows what is using your CPU, RAM and committed memory, and finds out why your game stutters.

[한국어](README.ko.md)

![Now](docs/now-en.png)

| Summary | One match |
|---|---|
| ![Summary](docs/summary-en.png) | ![One match](docs/match-en.png) |

## What it does

| Tab | Contents |
|---|---|
| Now | CPU, RAM, commit, GPU and disk with the last 2 minutes, and a table of the apps that use the most. Click a cell to sort by it. CPU can be shown per core |
| Summary | Issues and things to check, each with a button to fix it, and the changes you made |
| History | Last 3, 12 or 24 hours |
| Apps | Everything running, with search, sorting and the 3-hour change. Restart, close, limit cores, lower priority, efficiency mode |
| Games | Settings for Eternal Return and League of Legends, frame rate and stutters per match, and when and why each stutter happened |
| Stream | While OBS streams or records: dropped frames and PC state every second, the likely cause and what to do when frames drop, and a summary when the stream ends |
| Clean | RAM and old temp files |

- Usage turns orange above 70% and red above 90%.
- Rows stay in place while the mouse is over a table; only the numbers change.
- Shortcuts: `1`–`7` or `Ctrl+Tab` for tabs, `Ctrl+F` to search, `Esc` to close. In the search box, use `Ctrl+1`–`Ctrl+7`.
- Apps that stop responding show up in Summary.
- Summary tells you when RAM runs below its rated speed or the monitor is set below its maximum refresh rate. LagWatch doesn't change either setting, and says nothing when it can't be sure.
- Stutter causes: low RAM, disk, CPU, driver, the game itself, other. For each stutter LagWatch checks whether the game's two busiest threads were running, waiting for the CPU (and which app had it), or waiting for memory to be read from disk during that frame. Stutters it couldn't measure are guessed and marked `estimated`.
- Finds apps whose commit keeps growing and can restart them after the game.
- Hover over the tray icon for a quick look, click it for the compact window.
- The Stream tab needs the OBS WebSocket server turned on (OBS → Tools → WebSocket Server Settings). The password is read from the OBS settings file.
- Stream drop causes: GPU maxed out, heavy OBS scene, CPU encoder overloaded, GPU encoder maxed out, upload too slow, another app took the CPU, low RAM. Dropped frame counts come from OBS; causes are `estimated`.

![Stream tab (sample data)](docs/stream-en.png)

## Requirements

64-bit Windows 10 (.NET Framework 4.8 comes with Windows). 1.8 was tested on Windows 11, versions up to 1.7 on 10 22H2. Per-app disk use counts only the disk on Windows 11 24H2 and later. Older versions show `I/O`, which includes network and other traffic.

| | Standard user | Administrator |
|---|---|---|
| CPU, RAM, commit, GPU, disk, history | Yes | Yes |
| Frame rate, stutters | If in Performance Log Users | Yes |
| Stutter causes, apps per core, drivers | No | Yes |
| Close or limit your own apps | Yes | Yes |
| Limit processes of other accounts (SYSTEM) | No | Yes |
| Set game priority | No | Yes |
| Clean RAM | Your apps only, no cache | Yes |
| Windows temp and update files | No | Yes |

The app starts in Korean if Windows is in Korean, otherwise in English. You can switch from the tray menu.

## Safety

- Game and anti-cheat processes are never opened. Frames and thread activity are read from Windows event tracing (ETW), GPU and disk use from system-wide Windows counters.
- Game CPU priority is registered in Windows' `Image File Execution Options` and applies from the next launch. `Revert` puts the original value back.
- Databases, servers, game clients and Windows components are never closed or limited.
- Core, priority and efficiency mode limits are undone when the game ends, when you remove them, or when LagWatch exits. If LagWatch crashes, they are undone the next time it starts.
- Temp cleaning only removes old files inside known folders. It doesn't follow junctions or links, and it keeps folders with recent files, `.git` and `node_modules`, and files in use. Deleted files don't go to the Recycle Bin.
- The only network connection is to the OBS WebSocket on this PC (127.0.0.1). OBS settings are read, never changed. Records stay in `%LOCALAPPDATA%\LagWatch` for 35 days.
- Not affiliated with, or reviewed by, Riot Games or Nimble Neuron. Use it at your own risk.

## Resource use

Version 1.8 on 14 cores / 20 threads, 32 GB of RAM, Windows 11 and 400 processes. CPU is relative to one core.

| | CPU | Commit |
|---|---|---|
| Tray only | 0.13% | 13 MB (28 MB once the window has been opened) |
| Main window | 0.5–1.2% | 26 MB |
| Per-core view | 1.6% (more as administrator) | |
| In game, including stutter causes | 1.3–2.2% (1.6, 8-core PC) | 18 MB |
| Recording an OBS stream (no game) | 0.22% (1.7, 8-core PC, 30 min) | 28 MB |

The in-game row was measured with a dummy game process. Real games may differ.

## Build

You need the .NET SDK (10 or later) and PowerShell 7. The result is `dist\LagWatch.exe`.

```
pwsh -File build.ps1
build\Tests.exe                  # tests; run as administrator to include live ETW tests
pwsh -File desk.ps1              # drives the real windows on a hidden desktop
build\LagWatchCli.exe --bench 30 # measures its own CPU and memory
```

The app references only mscorlib. It draws its own UI and uses DirectWrite only for glyph shapes. Source comments are in Korean.

To treat another program as a game, add `game=ExeName` (without .exe) to `%LOCALAPPDATA%\LagWatch\settings.txt`.

## License

Code: [MIT](LICENSE). Font: [Pretendard](res/OFL-Pretendard.txt), SIL Open Font License 1.1, subset and renamed to LW Sans.
