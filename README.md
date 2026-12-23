<h1 align="center">
  <img src="docs/images/logo.png" alt="" width="112"><br>
  G-Notch
</h1>

<p align="center">G-Notch puts a small island at the top of your Windows 11 screen, with your music, timers, messages and quick tools.<br>If you like, it adds a dock in place of the taskbar and a desktop that moves with your music. Free and open source.</p>

<p align="center">
  <img src="https://img.shields.io/badge/version-1.98-FFD60A" alt="Version 1.98">
  <img src="https://img.shields.io/badge/Windows-11-0A84FF" alt="Windows 11">
  <img src="https://img.shields.io/badge/channel-beta-FF9F0A" alt="Beta">
  <a href="LICENSE"><img src="https://img.shields.io/badge/licence-GPL--3.0-34C759" alt="Licence: GPL-3.0"></a>
</p>

<p align="center">
  <a href="https://github.com/xJoyal/G-Notch/releases/latest">Download</a> &nbsp;|&nbsp;
  <a href="https://xjoyal.github.io/G-Notch/demo/">Try it in your browser</a> &nbsp;|&nbsp;
  <a href="docs/setup.md">Setup</a> &nbsp;|&nbsp;
  <a href="docs/README.md">Documentation</a> &nbsp;|&nbsp;
  <a href="CHANGELOG.md">Changelog</a>
</p>

<p align="center">
  <a href="https://xjoyal.github.io/G-Notch/demo/"><img src="docs/images/preview.webp" alt="G-Notch in motion: the notch opens and changes page, photos arrive from a phone, and the settings" width="820"></a><br>
  <sub>The real app. Click it to try the notch, music scenes and phone effects in your browser.</sub>
</p>

---

## Features

**Notch**
- Six styles: Classic, Minimal, Horizon, Droplet, Nook and Pulse, each with its own dock.
- Shows your song, timer, battery, weather, notifications, downloads, meetings and calls. You choose what.
- Drag a window up to it to arrange or park it. Alt+Tab shows live pictures of your windows.
- Germu, a pup made of light, lives in it. She follows your cursor, sleeps at night, and can remind you to rest your eyes and stand up.
- Light runs around it when something happens. Screenshots hang on a cord at the edge of the screen until you use them.

<p align="center"><img src="docs/images/germu.png" alt="Germu in eight moods: idle, peek, happy, love, alert, sleepy, charging and stargazing" width="820"></p>

**Dock**
- Takes the place of the taskbar, at the bottom, left or right.
- Window previews, groups, folders, the Recycle Bin, volume for each app and unread numbers.
- Pin any app with a right click in its Start menu, or open your favourites in a ring around the cursor.

**Music**
- Eight scenes on the desktop that move with the sound. **Stage** can show the video you play in Chrome.
- Lyrics word by word in nine styles, which you can shift when they are early or late.
- Your month in music, a sleep timer, and the like button of the song that plays.

**Wallpaper**
- Photos and moving wallpapers by kind or by your own words, to choose over the whole screen in eleven arrangements.
- Any photo or live video as moving text art, and a new video every day if you like.

**Study**
- Focus timer with subjects and sounds, and a shield for apps that distract you.
- Timetable, countdowns to big days, a plan for each exam, and quiz cards.
- Tasks, notes, reminders and a water goal.
- A garden where every finished focus round grows a tree, and a mood diary.
- Graphs you can drag and zoom, a periodic table with moving atoms, and what you need in the last exam.
- Calendar with your own events, alarms, several timers, habits with streaks, attendance, spending and bills.
- A reading list, the news, and a word of the day.
- World clocks for any city, with the hours that suit everyone.

**Tools**
- Command bar (**Ctrl+Alt+F**): type `tea 5 min`, `20% of 850`, `split 1200 by 4`, `:fire`, `time in tokyo` or `translate good morning to hindi`.
- Draw on the screen, record it as MP4 or GIF, with sound if you like, record voice notes, read text from the screen or aloud.
- Clipboard history, colour picker, converter, workspaces, screen time.
- A shelf for files that also renames many at once, makes a PDF from pictures and takes hidden info out of photos.
- Mini windows that stay on top, screenshots you can pin or frame, a ruler, a magnifier, a speed test, a map of your disk and battery health.
- A warmer screen in the evening, duplicate files, tidy downloads, and a warning when a website goes down.
- Your keyboard can sound like a mechanical one.
- Typing test, metronome, breathing guide, and small games: trivia, sudoku, a daily word, 2048 and one with Germu.
- **Discover** shows what there is, with a button to try each.
- Photos and files from an iPhone or Android over your Wi-Fi, arriving in one of 17 effects, or the phone as a remote.
- Hold a thing up to the camera and get its colour, or see yourself in ASCII.
- Record the notch as a phone-shaped reel, or let the demo film itself.

**Privacy**
- No account, no ads, no tracking. [What goes online and when](docs/privacy.md) is one table.
- Phone sharing, lyrics and screen time are off until you turn them on.
- Your data is in plain files in G-Notch's own folder.

<p align="center"><img src="docs/images/study.png" alt="A plan for an exam, big days, a quiz card and the week with Germu" width="820"></p>

## Installation

You need Windows 11, 64-bit. Nothing else has to be installed.

1. Download the zip from the [latest release](https://github.com/xJoyal/G-Notch/releases/latest) and unpack it to a folder of your own, not Program Files.
2. Run `GermuNotch.exe`.

New versions come through **General > Check for updates**.

### First start

A welcome window asks for a notch style and what G-Notch may change: the taskbar, the wallpaper, messages and volume, and the start at sign-in. All four are off until you say yes, and [each can be undone](docs/getting-started.md#what-it-changes-in-windows).

<p align="center"><picture><source media="(prefers-color-scheme: light)" srcset="docs/images/welcome-light.png"><img src="docs/images/welcome-dark.png" alt="The welcome window: four questions, all off" width="480"></picture></p>

These parts need a step from you, all in [Setup](docs/setup.md):

| Part | What to do |
|---|---|
| [Liked songs and video on the desktop](docs/setup.md#3-chrome-helper) | Add the Chrome helper |
| [Photos from your phone](docs/setup.md#4-phone) | Turn it on, let phones in, scan the code |
| [Frame rate in games](docs/setup.md#5-frame-rate-in-games) | Allow it once, then sign in again |
| [Meetings](docs/setup.md#6-calendar) | Paste your calendar's address |

> [!IMPORTANT]
> `test` is where new features land first; they can have rough edges. `main` gets them once they are tried.

## Usage

| Do this | To |
|---|---|
| Rest the cursor on the notch | Open it |
| Press **Alt+Space** | Open Control Center |
| Press **Ctrl+Alt+F** | Search, or say what to do |
| Press **Alt+Tab** | Switch windows, with live pictures |
| Right-click the notch | Hide it, or make it thin over full apps |
| Click the G-Notch icon on the dock, or right-click the one beside the clock | Open the settings |
| Drag the clock, music, lyrics or a widget on the desktop | Move it; **Ctrl + scroll** resizes |
| **Ctrl + scroll** on the lyrics in the notch | Shift them earlier or later |

## Questions

**Why is there no installer?**
G-Notch runs from its own folder and keeps its settings there. It needs no administrator rights; only phone sharing, the frame rate in games and the network use of apps ask for them, once each.

**Windows says it protected my PC. Is the file safe?**
The program is not signed with a paid certificate, so SmartScreen does not know who made it. To check your download, compare the zip with the **sha256** on the release page ([how](docs/setup.md#check-the-file)). Then click **More info** and **Run anyway**. Or [build it yourself](docs/building.md) with one script.

**How much memory and processor does it use?**
On our 16-thread laptop, v1.23 took 42 MB in Task Manager and under 1% of one processor core, with no desktop scene showing. A moving desktop costs more: with an earlier version up to 170 MB, and 40% to 60% of one core while music played. [All numbers](docs/how-it-works.md#staying-light).

**How do I remove it?**
**Settings > General > Terminate**. It gives Windows back its taskbar, wallpaper and colours, then deletes the app and your G-Notch data. Files from your phone, recordings and voice notes stay. The Chrome helper you remove in Chrome. [More](docs/getting-started.md#remove).

## Documentation

| Page | About |
|---|---|
| [Getting started](docs/getting-started.md) | From download to a running notch in a minute. |
| [Setup](docs/setup.md) | Chrome helper, phone, frame rate and calendar, step by step. |
| [The notch](docs/notch.md) | One island at the top of the screen, in six styles. |
| [The dock](docs/dock.md) | An app bar of liquid glass, at the bottom, left or right. |
| [Wallpaper and clock](docs/desktop.md) | What is behind your icons: a photo, a video or text art, with a clock on top. |
| [Music and lyrics](docs/music-and-lyrics.md) | Scenes on the desktop that move with the real sound, and words as they are sung. |
| [Phone sharing](docs/phone-sharing.md) | Throw photos and files from an iPhone or Android to your PC, or use the phone as a remote. |
| [Control Center and panels](docs/control-center.md) | Quick switches, tasks, timers, clipboard, shelf and tools. |
| [Focus, water and reminders](docs/focus-and-reminders.md) | Your own reminders and daily tasks, a focus timer and a water goal. |
| [Settings](docs/settings.md) | One window that follows Windows' light or dark mode and your colour. |
| [Privacy](docs/privacy.md) | What leaves your PC, what stays, and who can reach it. |
| [How it works](docs/how-it-works.md) | The parts of the program and how they stay light. |
| [Building from source](docs/building.md) | One script, no SDK. |
| [Troubleshooting](docs/troubleshooting.md) | Common problems and what to do. |

## Building from source

```powershell
.\build.ps1
```

It uses the C# compiler that ships with Windows. More in [Building from source](docs/building.md).

## Contributing

Bug reports, ideas and code are welcome. Start with [Contributing](CONTRIBUTING.md) and the [code of conduct](CODE_OF_CONDUCT.md). Report security problems [privately](SECURITY.md).

## Acknowledgments

- [Microsoft Edge WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2), © Microsoft Corporation. Its two DLLs are included under [its own licence](THIRD-PARTY-NOTICES.md).
- [LRCLIB](https://lrclib.net) for lyrics, [Open-Meteo](https://open-meteo.com) for weather, [Wikimedia Commons](https://commons.wikimedia.org) for videos.

## Licence

G-Notch is free for everybody. You may use, study, share and change it under the [GNU General Public License v3.0](LICENSE); if you share a changed version, share its source under the same licence. It comes without a warranty.

Copyright © 2026 xJoyal and contributors
