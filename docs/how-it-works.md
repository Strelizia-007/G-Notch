# How it works

> The parts of the program and how they stay light.

## At a glance

G-Notch is one C# program using WPF, plus one web page for the desktop. It is compiled with the C# compiler that ships with Windows, and has no packages beyond WebView2.

```mermaid
flowchart LR
  App --> Notch
  App --> Dock
  App --> Settings
  App --> Desk[Desktop host]
  Desk --> Page[lively/index.html<br>WebView2]
  Media[Windows media session] --> Notch
  Media --> Page
  Beat[Sound levels] --> Notch
  Beat --> Page
  Helper[Chrome helper] --> Liked --> Notch
  PhonePage[Phone web page] --> Phone --> Notch
```

## Source map

| File | Job |
|---|---|
| `App.cs` | Start-up order, tray icon, self-test |
| `Notch.cs`, `NotchMini.cs`, `NotchLooks.cs` | The Classic notch, the pages of the others, and what each style looks like |
| `DockLooks.cs`, `DockGlass.cs` | The dock of each style |
| `Glide.cs` | Smooth scrolling |
| `Dock.cs`, `Zoom.cs` | The dock, and minimizing into it |
| `Config.cs`, `ConfigKit.cs` | The settings window and its parts |
| `Desk.cs`, `Scene.cs`, `ClockDrag.cs`, `LayoutEditor.cs` | The desktop page, what it shows, and moving its pieces |
| `Media.cs`, `Beat.cs`, `Liked.cs` | The song, the beat, and the Chrome helper |
| `Stage.cs` | The Stage scene: video, recent songs, clicks |
| `Fps.cs` | Frame rate, from Windows' own event log |
| `Remove.cs` | The Danger zone |
| `Phone.cs`, `PhoneFx.cs`, `Qr.cs`, `Http.cs` | Phone sharing, effects, the code, the small web server |
| `PhoneShow.cs`, `effects/` | The effects drawn by the graphics card (WebGL) in a see-through WebView2 window |
| `Routines.cs`, `Features.cs` | Reminders; timer, tasks, shelf |
| `Lyrics.cs`, `LyricsTape.cs` | Finding, keeping and shifting the lyrics; the tape in the notch |
| `Panels.cs`, `Panels2.cs`, `Apps.cs`, `Extras.cs`, `BgApps.cs` | Control Center, panels, Start menu, background apps |
| `Orders.cs`, `Search.cs`, `Snippets.cs` | The command bar, search and saved texts |
| `Switcher.cs`, `Tiler.cs`, `Park.cs`, `Desktops.cs` | Alt+Tab, window layouts, parked windows, virtual desktops |
| `BigDays.cs`, `Planner.cs`, `Timetable.cs`, `Cards.cs`, `Subjects.cs`, `Shield.cs` | Study: big days, plans, classes, quiz cards, focus subjects and shield |
| `Care.cs`, `Treats.cs`, `Mascot.cs` | Breaks, bond and Germu |
| `Sketch.cs`, `Record.cs`, `VoiceNote.cs`, `ReadAloud.cs`, `Notes.cs` | Drawing, screen and voice recording, reading aloud, notes |
| `MyKeys.cs`, `Corners.cs`, `AltDrag.cs` | Your shortcuts, hot corners, moving windows with Alt |
| `Welcome.cs`, `Update.cs` | The first start, and new versions |
| `Theme.cs`, `Wallpaper.cs`, `Settings.cs`, `UI.cs` | Colours, wallpaper, saved choices, shared controls |
| `lively/` | The desktop page |
| `phone/` | The page your phone opens |
| `extension/` | The Chrome helper |

## Staying light

- **Animations run only while something moves.** The dock's glass and the notch's spring stop when they settle.
- **The desktop page rests** the moment windows cover it, and closes after a minute.
- **Memory is watched** every ten seconds, and unused memory goes back to Windows.
- **The notch is drawn first** at start, and the rest loads after it.

Measured on one 16-thread laptop, plugged in, on 21 December 2026:

These are from an earlier version, the first row aside. Memory is the **Memory** column of Task Manager, which leaves out parts shared with other programs; with those, v1.23 takes 146 MB.

| State | Memory | Processor, of one core |
|---|---|---|
| v1.23 in use, desktop page closed, on 23 December | 42 MB | 0.3% to 0.8% |
| Desktop covered by windows | 25 MB | 0.6% |
| Desktop visible, text art and a paused song | 125 MB | about 10% |
| Desktop visible, Vinyl, a song playing | about 50 to 125 MB | about 40% |
| Desktop visible, Stage with a YouTube video | about 170 MB | about 60%, plus Chrome |

## Design choices

- The names `GermuNotch.exe`, the `germu` settings and the `lively` folder keep the project's first name, so updates don't break your start-up entry or settings.
- Comments starting with `shortcut:` mark a known limit and when to improve it.

---

[← Privacy](privacy.md) &nbsp;|&nbsp; [All pages](README.md) &nbsp;|&nbsp; [Building from source →](building.md)
